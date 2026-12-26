using Microsoft.EntityFrameworkCore;
using WorkforceRoster.Api.Data;
using WorkforceRoster.Api.Domain.Entities;
using WorkforceRoster.Api.Domain.Enums;
using WorkforceRoster.Api.DTOs;

namespace WorkforceRoster.Api.Services;

public interface ILeaveService
{
    Task<List<LeaveRequestDto>> GetLeavesAsync(CancellationToken ct = default);
    Task<LeaveRequestDto> SubmitLeaveAsync(CreateLeaveRequestDto dto, Guid actingNurseId, bool isAdmin, CancellationToken ct = default);
    Task<LeaveRequestDto> ReviewLeaveAsync(Guid leaveId, bool approve, Guid adminId, bool isAdmin, CancellationToken ct = default);
}

public sealed class LeaveService : ILeaveService
{
    private readonly NspDbContext _db;

    public LeaveService(NspDbContext db)
    {
        _db = db;
    }

    public async Task<List<LeaveRequestDto>> GetLeavesAsync(CancellationToken ct = default)
    {
        return await _db.LeaveRequests
            .AsNoTracking()
            .Include(l => l.Nurse)
            .OrderByDescending(l => l.CreatedAt)
            .Select(l => new LeaveRequestDto(
                l.Id,
                l.NurseId,
                l.Nurse.FullName,
                l.Nurse.EmployeeCode,
                l.Nurse.Role.ToString(),
                l.LeaveType.ToString(),
                l.StartDate,
                l.EndDate,
                l.Reason,
                l.Status.ToString(),
                l.ReviewedByAdminId,
                l.ReviewedAt,
                l.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<LeaveRequestDto> SubmitLeaveAsync(
        CreateLeaveRequestDto dto,
        Guid actingNurseId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        if (dto.EndDate < dto.StartDate)
            throw new DomainValidationException("EndDate cannot be earlier than StartDate.");

        if (string.IsNullOrWhiteSpace(dto.Reason))
            throw new DomainValidationException("Leave reason is required.");

        var targetNurseId = isAdmin && dto.NurseId.HasValue ? dto.NurseId.Value : actingNurseId;

        var nurse = await _db.Nurses.FirstOrDefaultAsync(n => n.Id == targetNurseId && n.IsActive, ct)
            ?? throw new DomainNotFoundException("Nurse not found.");

        var entity = new LeaveRequest
        {
            NurseId = nurse.Id,
            LeaveType = dto.LeaveType,
            StartDate = dto.StartDate,
            EndDate = dto.EndDate,
            Reason = dto.Reason.Trim(),
            Status = LeaveStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        _db.LeaveRequests.Add(entity);
        await _db.SaveChangesAsync(ct);

        return new LeaveRequestDto(
            entity.Id,
            nurse.Id,
            nurse.FullName,
            nurse.EmployeeCode,
            nurse.Role.ToString(),
            entity.LeaveType.ToString(),
            entity.StartDate,
            entity.EndDate,
            entity.Reason,
            entity.Status.ToString(),
            entity.ReviewedByAdminId,
            entity.ReviewedAt,
            entity.CreatedAt);
    }

    public async Task<LeaveRequestDto> ReviewLeaveAsync(
        Guid leaveId,
        bool approve,
        Guid adminId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        if (!isAdmin)
            throw new DomainForbiddenException("Only Head Nurse (Admin) can approve or reject leave requests.");

        var leave = await _db.LeaveRequests
            .Include(l => l.Nurse)
            .FirstOrDefaultAsync(l => l.Id == leaveId, ct)
            ?? throw new DomainNotFoundException("Leave request not found.");

        leave.Status = approve ? LeaveStatus.Approved : LeaveStatus.Rejected;
        leave.ReviewedByAdminId = adminId;
        leave.ReviewedAt = DateTime.UtcNow;

        // If approved, unassign conflicting unlocked shifts so roster stays consistent
        if (approve)
        {
            var conflictingUnlocked = await _db.ShiftAssignments
                .Where(a => a.NurseId == leave.NurseId &&
                            a.Date >= leave.StartDate &&
                            a.Date <= leave.EndDate &&
                            !a.IsLockedByAdmin)
                .ToListAsync(ct);

            if (conflictingUnlocked.Count > 0)
            {
                _db.ShiftAssignments.RemoveRange(conflictingUnlocked);
            }
        }

        await _db.SaveChangesAsync(ct);

        return new LeaveRequestDto(
            leave.Id,
            leave.NurseId,
            leave.Nurse.FullName,
            leave.Nurse.EmployeeCode,
            leave.Nurse.Role.ToString(),
            leave.LeaveType.ToString(),
            leave.StartDate,
            leave.EndDate,
            leave.Reason,
            leave.Status.ToString(),
            leave.ReviewedByAdminId,
            leave.ReviewedAt,
            leave.CreatedAt);
    }
}
