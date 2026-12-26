using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkforceRoster.Api.Data;
using WorkforceRoster.Api.Domain.Entities;
using WorkforceRoster.Api.Domain.Enums;
using WorkforceRoster.Api.Domain.Models;
using WorkforceRoster.Api.DTOs;

namespace WorkforceRoster.Api.Services;

public interface IShiftSwapService
{
    Task<List<ShiftSwapRequestDto>> GetSwapsAsync(Guid? periodId = null, CancellationToken ct = default);
    Task<ShiftSwapRequestDto> ExecuteSwapAsync(
        ExecuteSwapRequestDto request,
        Guid actingUserId,
        bool isAdmin,
        CancellationToken ct = default);
}

public sealed class ShiftSwapService : IShiftSwapService
{
    private readonly NspDbContext _db;

    public ShiftSwapService(NspDbContext db)
    {
        _db = db;
    }

    public async Task<List<ShiftSwapRequestDto>> GetSwapsAsync(Guid? periodId = null, CancellationToken ct = default)
    {
        var query = _db.ShiftSwapRequests
            .AsNoTracking()
            .Include(s => s.RequesterNurse)
            .Include(s => s.TargetNurse)
            .AsQueryable();

        if (periodId.HasValue)
            query = query.Where(s => s.RosterPeriodId == periodId.Value);

        return await query
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => new ShiftSwapRequestDto(
                s.Id,
                s.RosterPeriodId,
                s.RequesterNurseId,
                s.RequesterNurse.FullName,
                s.RequesterNurse.Role.ToString(),
                s.TargetNurseId,
                s.TargetNurse.FullName,
                s.TargetNurse.Role.ToString(),
                s.RequesterAssignmentId,
                s.TargetAssignmentId,
                s.Status.ToString(),
                s.IsOverruled,
                s.OverruleReason,
                s.OverruledByAdminId,
                s.OverruledAt,
                s.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<ShiftSwapRequestDto> ExecuteSwapAsync(
        ExecuteSwapRequestDto request,
        Guid actingUserId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        if (request.RequesterAssignmentId == request.TargetAssignmentId)
            throw new DomainValidationException("Cannot swap an assignment with itself.");

        var period = await _db.RosterPeriods.FirstOrDefaultAsync(p => p.Id == request.RosterPeriodId, ct)
            ?? throw new DomainNotFoundException("Roster period not found.");

        var assignmentA = await _db.ShiftAssignments
            .Include(a => a.Nurse)
            .Include(a => a.ShiftType)
            .FirstOrDefaultAsync(a => a.Id == request.RequesterAssignmentId && a.RosterPeriodId == request.RosterPeriodId, ct)
            ?? throw new DomainNotFoundException("Requester shift assignment not found.");

        var assignmentB = await _db.ShiftAssignments
            .Include(a => a.Nurse)
            .Include(a => a.ShiftType)
            .FirstOrDefaultAsync(a => a.Id == request.TargetAssignmentId && a.RosterPeriodId == request.RosterPeriodId, ct)
            ?? throw new DomainNotFoundException("Target shift assignment not found.");

        if (!isAdmin && assignmentA.NurseId != actingUserId)
            throw new DomainForbiddenException("Non-admin users can only initiate swaps for their own shift.");

        if (assignmentA.NurseId == assignmentB.NurseId)
            throw new DomainValidationException("Cannot swap shifts belonging to the same nurse.");

        // Non-negotiable: Same-role only (RN<->RN, NA<->NA), NEVER overridable; HeadNurse is management-only
        if (!assignmentA.Nurse.IsShiftEligible || !assignmentB.Nurse.IsShiftEligible)
        {
            throw new DomainValidationException("Management-only Head Nurse accounts cannot participate in shift swaps.");
        }

        if (assignmentA.Nurse.Role != assignmentB.Nurse.Role)
        {
            throw new DomainValidationException(
                $"Cross-role shift swaps are forbidden ({assignmentA.Nurse.Role} cannot swap with {assignmentB.Nurse.Role}).",
                [new ValidationWarningDto("CROSS_ROLE_FORBIDDEN", "Only nurses with the exact same role can swap shifts.", assignmentA.NurseId, assignmentA.Date)]);
        }

        var rules = JsonSerializer.Deserialize<SchedulingRuleSet>(period.RuleSetJson) ?? new SchedulingRuleSet();
        var warnings = new List<ValidationWarningDto>();

        // Validate Nurse A taking Assignment B (on Date B, Shift B) and Nurse B taking Assignment A (on Date A, Shift A)
        await ValidateSwapTargetAsync(period.Id, assignmentA.Nurse, assignmentB.Date, assignmentB.ShiftType, assignmentA.Id, rules, warnings, ct);
        await ValidateSwapTargetAsync(period.Id, assignmentB.Nurse, assignmentA.Date, assignmentA.ShiftType, assignmentB.Id, rules, warnings, ct);

        // Validate Shift Lead (10+ yrs RN) continuity if an RN_TenPlusYears swaps with a lower-tier RN
        if (assignmentA.Nurse.Role == NurseRole.RegisteredNurse &&
            assignmentA.Nurse.ExperienceTier != assignmentB.Nurse.ExperienceTier)
        {
            if (assignmentA.Nurse.ExperienceTier == ExperienceTier.TenPlusYears)
            {
                var otherLeadsOnA = await _db.ShiftAssignments.CountAsync(a =>
                    a.RosterPeriodId == period.Id &&
                    a.Date == assignmentA.Date &&
                    a.ShiftTypeId == assignmentA.ShiftTypeId &&
                    a.NurseId != assignmentA.NurseId &&
                    a.Nurse.ExperienceTier == ExperienceTier.TenPlusYears, ct);

                if (otherLeadsOnA < rules.MinShiftLeadRn10PlusPerShift)
                {
                    warnings.Add(new ValidationWarningDto(
                        "SHIFT_LEAD_MISSING",
                        $"Swapping {assignmentA.Nurse.FullName} (10+y Shift Lead) out of {assignmentA.Date:yyyy-MM-dd} {assignmentA.ShiftType.Code} leaves the shift without a 10+y Shift Lead.",
                        assignmentA.NurseId,
                        assignmentA.Date));
                }
            }

            if (assignmentB.Nurse.ExperienceTier == ExperienceTier.TenPlusYears)
            {
                var otherLeadsOnB = await _db.ShiftAssignments.CountAsync(a =>
                    a.RosterPeriodId == period.Id &&
                    a.Date == assignmentB.Date &&
                    a.ShiftTypeId == assignmentB.ShiftTypeId &&
                    a.NurseId != assignmentB.NurseId &&
                    a.Nurse.ExperienceTier == ExperienceTier.TenPlusYears, ct);

                if (otherLeadsOnB < rules.MinShiftLeadRn10PlusPerShift)
                {
                    warnings.Add(new ValidationWarningDto(
                        "SHIFT_LEAD_MISSING",
                        $"Swapping {assignmentB.Nurse.FullName} (10+y Shift Lead) out of {assignmentB.Date:yyyy-MM-dd} {assignmentB.ShiftType.Code} leaves the shift without a 10+y Shift Lead.",
                        assignmentB.NurseId,
                        assignmentB.Date));
                }
            }
        }

        if (warnings.Count > 0)
        {
            if (!request.ForceOverrule)
            {
                throw new DomainValidationException(
                    "Shift swap violates leave or turnaround rest constraints.",
                    warnings);
            }

            if (!isAdmin)
            {
                throw new DomainForbiddenException("Only Head Nurse (Admin) may force overrule a swap constraint.");
            }

            if (string.IsNullOrWhiteSpace(request.OverruleReason))
            {
                throw new DomainValidationException("OverruleReason is required when ForceOverrule is enabled.", warnings);
            }
        }

        // Perform swap atomically in a transaction (avoid unique index collision on (PeriodId, NurseId, Date) if different dates)
        var now = DateTime.UtcNow;
        var isOverruled = warnings.Count > 0 && request.ForceOverrule;

        var shiftTypeA = assignmentA.ShiftTypeId;
        var shiftTypeB = assignmentB.ShiftTypeId;
        var dateA = assignmentA.Date;
        var dateB = assignmentB.Date;

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        if (dateA == dateB)
        {
            // Same day: simply swap ShiftTypeId
            assignmentA.ShiftTypeId = shiftTypeB;
            assignmentB.ShiftTypeId = shiftTypeA;
        }
        else
        {
            // Different dates: check if either nurse already works on the swapped date
            var conflictA = await _db.ShiftAssignments.AnyAsync(a =>
                a.RosterPeriodId == period.Id && a.NurseId == assignmentA.NurseId && a.Date == dateB && a.Id != assignmentA.Id, ct);
            var conflictB = await _db.ShiftAssignments.AnyAsync(a =>
                a.RosterPeriodId == period.Id && a.NurseId == assignmentB.NurseId && a.Date == dateA && a.Id != assignmentB.Id, ct);

            if (conflictA || conflictB)
            {
                throw new DomainValidationException(
                    "One of the nurses already has a shift assigned on the target date.",
                    [new ValidationWarningDto("DOUBLE_BOOKING", "Nurse already has a shift on the target date.", null, conflictA ? dateB : dateA)]);
            }

            var nurseAId = assignmentA.NurseId;
            var nurseBId = assignmentB.NurseId;
            assignmentA.NurseId = nurseBId;
            assignmentB.NurseId = nurseAId;
        }

        assignmentA.UpdatedAt = now;
        assignmentB.UpdatedAt = now;
        if (isOverruled)
        {
            assignmentA.IsOverruled = true;
            assignmentA.OverruleReason = request.OverruleReason!.Trim();
            assignmentA.OverruledByAdminId = actingUserId;
            assignmentA.OverruledAt = now;

            assignmentB.IsOverruled = true;
            assignmentB.OverruleReason = request.OverruleReason!.Trim();
            assignmentB.OverruledByAdminId = actingUserId;
            assignmentB.OverruledAt = now;
        }

        var swapRecord = new ShiftSwapRequest
        {
            RosterPeriodId = period.Id,
            RequesterNurseId = assignmentA.Nurse.Id,
            TargetNurseId = assignmentB.Nurse.Id,
            RequesterAssignmentId = assignmentA.Id,
            TargetAssignmentId = assignmentB.Id,
            Status = SwapStatus.Approved,
            IsOverruled = isOverruled,
            OverruleReason = isOverruled ? request.OverruleReason!.Trim() : null,
            OverruledByAdminId = isOverruled ? actingUserId : null,
            OverruledAt = isOverruled ? now : null,
            CreatedAt = now
        };

        _db.ShiftSwapRequests.Add(swapRecord);
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new ShiftSwapRequestDto(
            swapRecord.Id,
            swapRecord.RosterPeriodId,
            assignmentA.Nurse.Id,
            assignmentA.Nurse.FullName,
            assignmentA.Nurse.Role.ToString(),
            assignmentB.Nurse.Id,
            assignmentB.Nurse.FullName,
            assignmentB.Nurse.Role.ToString(),
            swapRecord.RequesterAssignmentId,
            swapRecord.TargetAssignmentId,
            swapRecord.Status.ToString(),
            swapRecord.IsOverruled,
            swapRecord.OverruleReason,
            swapRecord.OverruledByAdminId,
            swapRecord.OverruledAt,
            swapRecord.CreatedAt);
    }

    private async Task ValidateSwapTargetAsync(
        Guid periodId,
        Nurse nurse,
        DateOnly targetDate,
        ShiftType targetShift,
        Guid ownCurrentAssignmentId,
        SchedulingRuleSet rules,
        List<ValidationWarningDto> warnings,
        CancellationToken ct)
    {
        var hasApprovedLeave = await _db.LeaveRequests.AnyAsync(l =>
            l.NurseId == nurse.Id &&
            l.Status == LeaveStatus.Approved &&
            l.StartDate <= targetDate &&
            l.EndDate >= targetDate, ct);

        if (hasApprovedLeave)
        {
            warnings.Add(new ValidationWarningDto(
                "LEAVE_CONFLICT",
                $"{nurse.FullName} has an approved leave on {targetDate:yyyy-MM-dd}.",
                nurse.Id,
                targetDate));
        }

        var adjacent = await _db.ShiftAssignments
            .AsNoTracking()
            .Include(a => a.ShiftType)
            .Where(a => a.NurseId == nurse.Id &&
                        a.Id != ownCurrentAssignmentId &&
                        (a.Date == targetDate.AddDays(-1) || a.Date == targetDate.AddDays(1)))
            .ToListAsync(ct);

        var prev = adjacent.FirstOrDefault(a => a.Date == targetDate.AddDays(-1));
        if (prev is not null && rules.ForbiddenTurnarounds.Any(r =>
                r.PreviousShiftCode == prev.ShiftType.Code && r.NextShiftCode == targetShift.Code))
        {
            warnings.Add(new ValidationWarningDto(
                "TURNAROUND_VIOLATION",
                $"{nurse.FullName}: forbidden transition {prev.ShiftType.Code} ({prev.Date:yyyy-MM-dd}) -> {targetShift.Code} ({targetDate:yyyy-MM-dd}).",
                nurse.Id,
                targetDate));
        }

        var next = adjacent.FirstOrDefault(a => a.Date == targetDate.AddDays(1));
        if (next is not null && rules.ForbiddenTurnarounds.Any(r =>
                r.PreviousShiftCode == targetShift.Code && r.NextShiftCode == next.ShiftType.Code))
        {
            warnings.Add(new ValidationWarningDto(
                "TURNAROUND_VIOLATION",
                $"{nurse.FullName}: forbidden transition {targetShift.Code} ({targetDate:yyyy-MM-dd}) -> {next.ShiftType.Code} ({next.Date:yyyy-MM-dd}).",
                nurse.Id,
                targetDate));
        }
    }
}
