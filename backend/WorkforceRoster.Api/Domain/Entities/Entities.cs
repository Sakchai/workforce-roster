using WorkforceRoster.Api.Domain.Enums;

namespace WorkforceRoster.Api.Domain.Entities;

public class Nurse
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string EmployeeCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Department { get; set; } = "IPD Ward 4A";
    public string Position { get; set; } = "Registered Nurse";
    public DateOnly HireDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public NurseRole Role { get; set; }
    public ExperienceTier ExperienceTier { get; set; } = ExperienceTier.ZeroToTwoYears;
    public int YearsOfExperience { get; set; }
    public bool IsShiftEligible { get; set; } = true;
    public bool IsAdmin { get; set; }
    public int TargetMonthlyHours { get; set; } = 160;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ShiftAssignment> ShiftAssignments { get; set; } = [];
    public ICollection<LeaveRequest> LeaveRequests { get; set; } = [];
}

public class ShiftType
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty; // DAY, EVE, NGT, D12, N12
    public string Name { get; set; } = string.Empty;
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public int DurationHours { get; set; }
    public bool IsNightShift { get; set; }
    public bool IsActiveInDefaultSchedule { get; set; } = true;
    public string ColorHex { get; set; } = "#2563eb";
}

public class RosterPeriod
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public int Year { get; set; }
    public int Month { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string RuleSetJson { get; set; } = "{}";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ShiftAssignment> ShiftAssignments { get; set; } = [];
    public ICollection<SolverJob> SolverJobs { get; set; } = [];
}

public class ShiftAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RosterPeriodId { get; set; }
    public RosterPeriod RosterPeriod { get; set; } = null!;

    public Guid NurseId { get; set; }
    public Nurse Nurse { get; set; } = null!;

    public Guid ShiftTypeId { get; set; }
    public ShiftType ShiftType { get; set; } = null!;

    public DateOnly Date { get; set; }
    public bool IsShiftLead { get; set; }
    public bool IsLockedByAdmin { get; set; }

    public bool IsOverruled { get; set; }
    public string? OverruleReason { get; set; }
    public Guid? OverruledByAdminId { get; set; }
    public DateTime? OverruledAt { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Mapped to PostgreSQL xmin system column for optimistic concurrency
    public uint RowVersion { get; set; }
}

public class LeaveRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid NurseId { get; set; }
    public Nurse Nurse { get; set; } = null!;

    public LeaveType LeaveType { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public LeaveStatus Status { get; set; } = LeaveStatus.Pending;

    public Guid? ReviewedByAdminId { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class ShiftSwapRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RosterPeriodId { get; set; }
    public RosterPeriod RosterPeriod { get; set; } = null!;

    public Guid RequesterNurseId { get; set; }
    public Nurse RequesterNurse { get; set; } = null!;

    public Guid TargetNurseId { get; set; }
    public Nurse TargetNurse { get; set; } = null!;

    public Guid RequesterAssignmentId { get; set; }
    public Guid TargetAssignmentId { get; set; }

    public SwapStatus Status { get; set; } = SwapStatus.Approved;

    public bool IsOverruled { get; set; }
    public string? OverruleReason { get; set; }
    public Guid? OverruledByAdminId { get; set; }
    public DateTime? OverruledAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class NursePreference
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RosterPeriodId { get; set; }
    public Guid NurseId { get; set; }
    public DateOnly Date { get; set; }
    public Guid ShiftTypeId { get; set; }
    public PreferenceType PreferenceType { get; set; }
}

public class SolverJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RosterPeriodId { get; set; }
    public RosterPeriod RosterPeriod { get; set; } = null!;

    public Guid RequestedByAdminId { get; set; }
    public SolverJobStatus Status { get; set; } = SolverJobStatus.Queued;
    public string? DeficitReportJson { get; set; }
    public string? SummaryMessage { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
