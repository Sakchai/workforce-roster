using WorkforceRoster.Api.Domain.Enums;

namespace WorkforceRoster.Api.DTOs;

// Auth
public sealed record LoginRequestDto(string Email, string Password);

public sealed record AuthUserDto(
    Guid Id,
    string EmployeeCode,
    string FullName,
    string Email,
    string Role,
    bool IsAdmin);

public sealed record LoginResponseDto(
    string Token,
    DateTime ExpiresAt,
    AuthUserDto User);

// Nurses
public sealed record NurseDto(
    Guid Id,
    string EmployeeCode,
    string FullName,
    string Email,
    string Department,
    string Position,
    DateOnly HireDate,
    string Role,
    string ExperienceTier,
    int YearsOfExperience,
    bool IsShiftEligible,
    bool IsAdmin,
    int TargetMonthlyHours,
    bool IsActive);

public sealed record PagedResultDto<T>(
    List<T> Items,
    int TotalItems,
    int Page,
    int PageSize,
    int TotalPages);

public sealed record CreateNurseRequestDto(
    string EmployeeCode,
    string FullName,
    string Email,
    string? Password,
    string Department,
    string Position,
    DateOnly HireDate,
    NurseRole Role,
    bool IsShiftEligible,
    bool IsAdmin,
    int TargetMonthlyHours);

public sealed record UpdateNurseRequestDto(
    string EmployeeCode,
    string FullName,
    string Email,
    string? Password,
    string Department,
    string Position,
    DateOnly HireDate,
    NurseRole Role,
    bool IsShiftEligible,
    bool IsAdmin,
    int TargetMonthlyHours,
    bool IsActive);

// Capacity
public sealed record RoleCapacityDto(
    string Role,
    int RequiredPerShift,
    int ShiftsPerDay,
    int DailySlotsRequired,
    int CurrentHeadcount,
    int MinimumHeadcount,
    int RecommendedHeadcount,
    int DeficitAgainstMinimum,
    int DeficitAgainstRecommended,
    bool IsSufficient);

public sealed record CapacityReportDto(
    int ShiftsPerDay,
    int WorkingDaysPerMonthPerNurse,
    int DaysInMonth,
    double LeaveBufferPercent,
    int TotalRequiredPerShift,
    List<RoleCapacityDto> Roles,
    bool IsOverallSufficient);

// Roster & Assignments
public sealed record ShiftTypeDto(
    Guid Id,
    string Code,
    string Name,
    string StartTime,
    string EndTime,
    int DurationHours,
    bool IsNightShift,
    string ColorHex);

public sealed record RosterPeriodDto(
    Guid Id,
    string Name,
    int Year,
    int Month,
    DateOnly StartDate,
    DateOnly EndDate,
    DateTime CreatedAt,
    int AssignmentCount = 0);

public sealed record CreateRosterPeriodDto(int Year, int Month, string? Name);

public sealed record ShiftAssignmentDto(
    Guid Id,
    Guid RosterPeriodId,
    Guid NurseId,
    Guid ShiftTypeId,
    string ShiftCode,
    DateOnly Date,
    bool IsShiftLead,
    bool IsLockedByAdmin,
    bool IsOverruled,
    string? OverruleReason,
    Guid? OverruledByAdminId,
    string? OverruledByAdminName,
    DateTime? OverruledAt,
    uint RowVersion);

public sealed record DailyShiftCoverageDto(
    DateOnly Date,
    string ShiftCode,
    int ShiftLeadAssigned,
    int ShiftLeadRequired,
    int RnAssigned,
    int RnRequired,
    int NaAssigned,
    int NaRequired);

public sealed record RosterMatrixDto(
    RosterPeriodDto Period,
    List<ShiftTypeDto> ShiftTypes,
    List<NurseDto> Nurses,
    List<ShiftAssignmentDto> Assignments,
    List<LeaveRequestDto> ApprovedLeaves,
    List<DailyShiftCoverageDto> Coverage,
    SolverJobDto? LatestSolverJob);

public sealed record UpsertAssignmentRequestDto(
    Guid NurseId,
    DateOnly Date,
    Guid? ShiftTypeId,
    bool IsLockedByAdmin,
    bool ForceOverrule,
    string? OverruleReason,
    uint? ExpectedRowVersion);

// Validation
public sealed record ValidationWarningDto(
    string Code,
    string Message,
    Guid? NurseId,
    DateOnly? Date);

// Leaves
public sealed record LeaveRequestDto(
    Guid Id,
    Guid NurseId,
    string NurseName,
    string NurseEmployeeCode,
    string NurseRole,
    string LeaveType,
    DateOnly StartDate,
    DateOnly EndDate,
    string Reason,
    string Status,
    Guid? ReviewedByAdminId,
    DateTime? ReviewedAt,
    DateTime CreatedAt);

public sealed record CreateLeaveRequestDto(
    Guid? NurseId,
    LeaveType LeaveType,
    DateOnly StartDate,
    DateOnly EndDate,
    string Reason);

public sealed record ReviewLeaveRequestDto(bool Approve);

// Swaps
public sealed record ShiftSwapRequestDto(
    Guid Id,
    Guid RosterPeriodId,
    Guid RequesterNurseId,
    string RequesterNurseName,
    string RequesterRole,
    Guid TargetNurseId,
    string TargetNurseName,
    string TargetRole,
    Guid RequesterAssignmentId,
    Guid TargetAssignmentId,
    string Status,
    bool IsOverruled,
    string? OverruleReason,
    Guid? OverruledByAdminId,
    DateTime? OverruledAt,
    DateTime CreatedAt);

public sealed record ExecuteSwapRequestDto(
    Guid RosterPeriodId,
    Guid RequesterAssignmentId,
    Guid TargetAssignmentId,
    bool ForceOverrule,
    string? OverruleReason);

// Solver
public sealed record DeficitItemDto(
    DateOnly Date,
    string ShiftCode,
    string Role,
    int RequiredCount,
    int AvailableCount,
    int MissingCount,
    string Reason);

public sealed record SolverJobDto(
    Guid Id,
    Guid RosterPeriodId,
    Guid RequestedByAdminId,
    string Status,
    string? SummaryMessage,
    List<DeficitItemDto> Deficits,
    DateTime CreatedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt);
