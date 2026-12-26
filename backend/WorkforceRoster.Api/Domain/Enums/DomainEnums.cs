namespace WorkforceRoster.Api.Domain.Enums;

public enum NurseRole
{
    HeadNurse = 1,
    RegisteredNurse = 2,
    NursingAssistant = 3
}

public enum ExperienceTier
{
    None = 0,
    ZeroToTwoYears = 1,   // 0-2 ปี
    ThreeToFourYears = 2, // 3-4 ปี
    FiveToTenYears = 3,   // 5-10 ปี
    TenPlusYears = 4      // 10+ ปี (Shift Lead / หัวหน้าเวร)
}

public enum LeaveType
{
    Sick = 1,
    Personal = 2,
    Vacation = 3,
    Maternity = 4,
    Emergency = 5
}

public enum LeaveStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3
}

public enum SwapStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3
}

public enum SolverJobStatus
{
    Queued = 1,
    Running = 2,
    Optimal = 3,
    Feasible = 4,
    Infeasible = 5,
    Failed = 6
}

public enum PreferenceType
{
    Prefer = 1,
    Avoid = 2
}
