using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkforceRoster.Api.Data;
using WorkforceRoster.Api.Domain.Entities;
using WorkforceRoster.Api.Domain.Enums;
using WorkforceRoster.Api.Domain.Models;
using WorkforceRoster.Api.DTOs;

namespace WorkforceRoster.Api.Services;

public interface IRosterService
{
    Task<List<RosterPeriodDto>> GetPeriodsAsync(CancellationToken ct = default);
    Task<RosterPeriodDto> CreatePeriodAsync(CreateRosterPeriodDto dto, CancellationToken ct = default);
    Task<RosterPeriodDto> EnsurePeriodAsync(int year, int month, CancellationToken ct = default);
    Task<int> ClearAssignmentsAsync(Guid periodId, bool includeLocked, CancellationToken ct = default);
    Task<RosterMatrixDto> GetMatrixAsync(Guid periodId, CancellationToken ct = default);
    Task<ShiftAssignmentDto?> UpsertAssignmentAsync(
        Guid periodId,
        UpsertAssignmentRequestDto request,
        Guid actingUserId,
        bool isAdmin,
        CancellationToken ct = default);
}

public sealed class RosterService : IRosterService
{
    private readonly NspDbContext _db;

    public RosterService(NspDbContext db)
    {
        _db = db;
    }

    public async Task<List<RosterPeriodDto>> GetPeriodsAsync(CancellationToken ct = default)
    {
        return await _db.RosterPeriods
            .AsNoTracking()
            .OrderByDescending(p => p.Year)
            .ThenByDescending(p => p.Month)
            .Select(p => new RosterPeriodDto(
                p.Id, p.Name, p.Year, p.Month, p.StartDate, p.EndDate, p.CreatedAt, p.ShiftAssignments.Count))
            .ToListAsync(ct);
    }

    public async Task<RosterPeriodDto> CreatePeriodAsync(CreateRosterPeriodDto dto, CancellationToken ct = default)
    {
        if (dto.Month is < 1 or > 12 || dto.Year is < 2024 or > 2100)
            throw new DomainValidationException("Invalid year or month.");

        var exists = await _db.RosterPeriods.AnyAsync(p => p.Year == dto.Year && p.Month == dto.Month, ct);
        if (exists)
            throw new DomainValidationException($"Roster period for {dto.Year}-{dto.Month:00} already exists.");

        var startDate = new DateOnly(dto.Year, dto.Month, 1);
        var endDate = startDate.AddMonths(1).AddDays(-1);
        var period = new RosterPeriod
        {
            Name = string.IsNullOrWhiteSpace(dto.Name) ? $"{startDate:MMMM yyyy} Ward Roster" : dto.Name.Trim(),
            Year = dto.Year,
            Month = dto.Month,
            StartDate = startDate,
            EndDate = endDate,
            RuleSetJson = JsonSerializer.Serialize(new SchedulingRuleSet())
        };

        _db.RosterPeriods.Add(period);
        await _db.SaveChangesAsync(ct);

        return new RosterPeriodDto(period.Id, period.Name, period.Year, period.Month, period.StartDate, period.EndDate, period.CreatedAt);
    }

    public async Task<RosterPeriodDto> EnsurePeriodAsync(int year, int month, CancellationToken ct = default)
    {
        if (month is < 1 or > 12 || year is < 2024 or > 2100)
            throw new DomainValidationException("Invalid year or month.");

        var existing = await _db.RosterPeriods
            .AsNoTracking()
            .Where(p => p.Year == year && p.Month == month)
            .Select(p => new RosterPeriodDto(
                p.Id, p.Name, p.Year, p.Month, p.StartDate, p.EndDate, p.CreatedAt, p.ShiftAssignments.Count))
            .FirstOrDefaultAsync(ct);

        if (existing is not null)
        {
            return existing;
        }

        return await CreatePeriodAsync(new CreateRosterPeriodDto(year, month, null), ct);
    }

    public async Task<int> ClearAssignmentsAsync(Guid periodId, bool includeLocked, CancellationToken ct = default)
    {
        var periodExists = await _db.RosterPeriods.AnyAsync(p => p.Id == periodId, ct);
        if (!periodExists)
            throw new DomainNotFoundException("Roster period not found.");

        var query = _db.ShiftAssignments.Where(a => a.RosterPeriodId == periodId);
        if (!includeLocked)
            query = query.Where(a => !a.IsLockedByAdmin);

        var toDelete = await query.ToListAsync(ct);
        if (toDelete.Count == 0) return 0;

        _db.ShiftAssignments.RemoveRange(toDelete);
        await _db.SaveChangesAsync(ct);
        return toDelete.Count;
    }

    public async Task<RosterMatrixDto> GetMatrixAsync(Guid periodId, CancellationToken ct = default)
    {
        var period = await _db.RosterPeriods
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == periodId, ct)
            ?? throw new DomainNotFoundException("Roster period not found.");

        var rules = JsonSerializer.Deserialize<SchedulingRuleSet>(period.RuleSetJson) ?? new SchedulingRuleSet();

        var shiftTypes = await _db.ShiftTypes
            .AsNoTracking()
            .Where(s => rules.ActiveShiftCodes.Contains(s.Code))
            .OrderBy(s => s.StartTime)
            .ToListAsync(ct);

        var nurses = await _db.Nurses
            .AsNoTracking()
            .Where(n => n.IsActive)
            .OrderBy(n => n.Role)
            .ThenByDescending(n => n.ExperienceTier)
            .ThenBy(n => n.EmployeeCode)
            .ToListAsync(ct);

        var nurseLookup = nurses.ToDictionary(n => n.Id, n => n);

        var assignments = await _db.ShiftAssignments
            .AsNoTracking()
            .Include(a => a.ShiftType)
            .Where(a => a.RosterPeriodId == periodId)
            .ToListAsync(ct);

        var approvedLeaves = await _db.LeaveRequests
            .AsNoTracking()
            .Include(l => l.Nurse)
            .Where(l => l.Status == LeaveStatus.Approved &&
                        l.StartDate <= period.EndDate &&
                        l.EndDate >= period.StartDate)
            .ToListAsync(ct);

        var latestJob = await _db.SolverJobs
            .AsNoTracking()
            .Where(j => j.RosterPeriodId == periodId)
            .OrderByDescending(j => j.CreatedAt)
            .FirstOrDefaultAsync(ct);

        var assignmentDtos = assignments.Select(a => new ShiftAssignmentDto(
            a.Id,
            a.RosterPeriodId,
            a.NurseId,
            a.ShiftTypeId,
            a.ShiftType.Code,
            a.Date,
            a.IsShiftLead,
            a.IsLockedByAdmin,
            a.IsOverruled,
            a.OverruleReason,
            a.OverruledByAdminId,
            a.OverruledByAdminId.HasValue && nurseLookup.TryGetValue(a.OverruledByAdminId.Value, out var admin)
                ? admin.FullName
                : null,
            a.OverruledAt,
            a.RowVersion)).ToList();

        // Build per-(Date, ShiftType) coverage summary for Lead 1/1, RN 8/8, NA 2/2 footer
        var coverage = new List<DailyShiftCoverageDto>();
        for (var d = period.StartDate; d <= period.EndDate; d = d.AddDays(1))
        {
            foreach (var shift in shiftTypes)
            {
                var cellMatches = assignments.Where(a => a.Date == d && a.ShiftTypeId == shift.Id).ToList();
                var leadCount = cellMatches.Count(a =>
                    nurseLookup.TryGetValue(a.NurseId, out var n) &&
                    n.Role == NurseRole.RegisteredNurse &&
                    n.ExperienceTier == ExperienceTier.TenPlusYears);
                var rnCount = cellMatches.Count(a => nurseLookup.TryGetValue(a.NurseId, out var n) && n.Role == NurseRole.RegisteredNurse);
                var naCount = cellMatches.Count(a => nurseLookup.TryGetValue(a.NurseId, out var n) && n.Role == NurseRole.NursingAssistant);

                coverage.Add(new DailyShiftCoverageDto(
                    d,
                    shift.Code,
                    leadCount,
                    rules.MinShiftLeadRn10PlusPerShift,
                    rnCount,
                    rules.RegisteredNursePerShift,
                    naCount,
                    rules.NursingAssistantPerShift));
            }
        }

        SolverJobDto? jobDto = null;
        if (latestJob is not null)
        {
            var deficits = string.IsNullOrWhiteSpace(latestJob.DeficitReportJson)
                ? []
                : JsonSerializer.Deserialize<List<DeficitItemDto>>(latestJob.DeficitReportJson) ?? [];

            jobDto = new SolverJobDto(
                latestJob.Id,
                latestJob.RosterPeriodId,
                latestJob.RequestedByAdminId,
                latestJob.Status.ToString(),
                latestJob.SummaryMessage,
                deficits,
                latestJob.CreatedAt,
                latestJob.StartedAt,
                latestJob.CompletedAt);
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return new RosterMatrixDto(
            Period: new RosterPeriodDto(
                period.Id, period.Name, period.Year, period.Month,
                period.StartDate, period.EndDate, period.CreatedAt, assignments.Count),
            ShiftTypes: shiftTypes.Select(s => new ShiftTypeDto(
                s.Id, s.Code, s.Name, s.StartTime.ToString("HH:mm"), s.EndTime.ToString("HH:mm"),
                s.DurationHours, s.IsNightShift, s.ColorHex)).ToList(),
            Nurses: nurses.Select(n => NurseService.MapDto(n, today)).ToList(),
            Assignments: assignmentDtos,
            ApprovedLeaves: approvedLeaves.Select(l => new LeaveRequestDto(
                l.Id, l.NurseId, l.Nurse.FullName, l.Nurse.EmployeeCode, l.Nurse.Role.ToString(),
                l.LeaveType.ToString(), l.StartDate, l.EndDate, l.Reason, l.Status.ToString(),
                l.ReviewedByAdminId, l.ReviewedAt, l.CreatedAt)).ToList(),
            Coverage: coverage,
            LatestSolverJob: jobDto);
    }

    public async Task<ShiftAssignmentDto?> UpsertAssignmentAsync(
        Guid periodId,
        UpsertAssignmentRequestDto request,
        Guid actingUserId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        if (!isAdmin)
            throw new DomainForbiddenException("Only Head Nurse (Admin) can edit or lock roster cells directly.");

        var period = await _db.RosterPeriods.FirstOrDefaultAsync(p => p.Id == periodId, ct)
            ?? throw new DomainNotFoundException("Roster period not found.");

        if (request.Date < period.StartDate || request.Date > period.EndDate)
            throw new DomainValidationException("Date is outside the selected roster period.");

        var targetNurse = await _db.Nurses.AsNoTracking().FirstOrDefaultAsync(n => n.Id == request.NurseId, ct)
            ?? throw new DomainNotFoundException("Nurse not found.");

        if (!targetNurse.IsShiftEligible && request.ShiftTypeId.HasValue)
            throw new DomainValidationException($"{targetNurse.FullName} ({targetNurse.Role}) is management-only and does not enter shift rotation.");

        var existing = await _db.ShiftAssignments
            .Include(a => a.ShiftType)
            .FirstOrDefaultAsync(a =>
                a.RosterPeriodId == periodId &&
                a.NurseId == request.NurseId &&
                a.Date == request.Date, ct);

        if (existing is not null && request.ExpectedRowVersion.HasValue)
        {
            _db.Entry(existing).Property(x => x.RowVersion).OriginalValue = request.ExpectedRowVersion.Value;
        }

        // Clearing shift (OFF)
        if (!request.ShiftTypeId.HasValue)
        {
            if (existing is not null)
            {
                _db.ShiftAssignments.Remove(existing);
                await _db.SaveChangesAsync(ct);
            }
            return null;
        }

        var shiftType = await _db.ShiftTypes.FirstOrDefaultAsync(s => s.Id == request.ShiftTypeId.Value, ct)
            ?? throw new DomainValidationException("Invalid shift type.");

        var warnings = new List<ValidationWarningDto>();

        // Check approved leave conflict
        var hasApprovedLeave = await _db.LeaveRequests.AnyAsync(l =>
            l.NurseId == request.NurseId &&
            l.Status == LeaveStatus.Approved &&
            l.StartDate <= request.Date &&
            l.EndDate >= request.Date, ct);

        if (hasApprovedLeave)
        {
            warnings.Add(new ValidationWarningDto(
                "LEAVE_CONFLICT",
                "Nurse has an approved leave on this date.",
                request.NurseId,
                request.Date));
        }

        // Check turnaround rest rules (including cross-month boundary days)
        var rules = JsonSerializer.Deserialize<SchedulingRuleSet>(period.RuleSetJson) ?? new SchedulingRuleSet();
        var adjacentAssignments = await _db.ShiftAssignments
            .AsNoTracking()
            .Include(a => a.ShiftType)
            .Where(a => a.NurseId == request.NurseId &&
                        (a.Date == request.Date.AddDays(-1) || a.Date == request.Date.AddDays(1)))
            .ToListAsync(ct);

        var prev = adjacentAssignments.FirstOrDefault(a => a.Date == request.Date.AddDays(-1));
        if (prev is not null && rules.ForbiddenTurnarounds.Any(r =>
                r.PreviousShiftCode == prev.ShiftType.Code && r.NextShiftCode == shiftType.Code))
        {
            warnings.Add(new ValidationWarningDto(
                "TURNAROUND_VIOLATION",
                $"Insufficient rest between {prev.ShiftType.Code} on {prev.Date:yyyy-MM-dd} and {shiftType.Code} on {request.Date:yyyy-MM-dd}.",
                request.NurseId,
                request.Date));
        }

        var next = adjacentAssignments.FirstOrDefault(a => a.Date == request.Date.AddDays(1));
        if (next is not null && rules.ForbiddenTurnarounds.Any(r =>
                r.PreviousShiftCode == shiftType.Code && r.NextShiftCode == next.ShiftType.Code))
        {
            warnings.Add(new ValidationWarningDto(
                "TURNAROUND_VIOLATION",
                $"Insufficient rest between {shiftType.Code} on {request.Date:yyyy-MM-dd} and {next.ShiftType.Code} on {next.Date:yyyy-MM-dd}.",
                request.NurseId,
                request.Date));
        }

        if (warnings.Count > 0)
        {
            if (!request.ForceOverrule)
            {
                throw new DomainValidationException(
                    "Assignment violates scheduling constraints. Enable Force Overrule with a reason to proceed.",
                    warnings);
            }

            if (string.IsNullOrWhiteSpace(request.OverruleReason))
            {
                throw new DomainValidationException("OverruleReason is required when ForceOverrule is enabled.", warnings);
            }
        }

        var now = DateTime.UtcNow;
        if (existing is null)
        {
            existing = new ShiftAssignment
            {
                RosterPeriodId = periodId,
                NurseId = request.NurseId,
                Date = request.Date,
                ShiftTypeId = shiftType.Id,
                IsLockedByAdmin = request.IsLockedByAdmin,
                IsOverruled = warnings.Count > 0 && request.ForceOverrule,
                OverruleReason = warnings.Count > 0 && request.ForceOverrule ? request.OverruleReason!.Trim() : null,
                OverruledByAdminId = warnings.Count > 0 && request.ForceOverrule ? actingUserId : null,
                OverruledAt = warnings.Count > 0 && request.ForceOverrule ? now : null,
                UpdatedAt = now
            };
            _db.ShiftAssignments.Add(existing);
        }
        else
        {
            existing.ShiftTypeId = shiftType.Id;
            existing.IsLockedByAdmin = request.IsLockedByAdmin;
            existing.UpdatedAt = now;
            if (warnings.Count > 0 && request.ForceOverrule)
            {
                existing.IsOverruled = true;
                existing.OverruleReason = request.OverruleReason!.Trim();
                existing.OverruledByAdminId = actingUserId;
                existing.OverruledAt = now;
            }
        }

        await _db.SaveChangesAsync(ct);

        var adminName = await _db.Nurses
            .AsNoTracking()
            .Where(n => n.Id == actingUserId)
            .Select(n => n.FullName)
            .FirstOrDefaultAsync(ct);

        return new ShiftAssignmentDto(
            existing.Id,
            existing.RosterPeriodId,
            existing.NurseId,
            shiftType.Id,
            shiftType.Code,
            existing.Date,
            existing.IsShiftLead,
            existing.IsLockedByAdmin,
            existing.IsOverruled,
            existing.OverruleReason,
            existing.OverruledByAdminId,
            existing.IsOverruled ? adminName : null,
            existing.OverruledAt,
            existing.RowVersion);
    }
}
