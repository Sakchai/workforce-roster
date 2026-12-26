namespace WorkforceRoster.Api.Domain.Models;

public sealed class SchedulingRuleSet
{
    // Head Nurse 01 is management-only (Mon-Fri admin, Sat-Sun off, does not enter shift rotation)
    public int HeadNursePerShift { get; set; } = 0;
    public int RegisteredNursePerShift { get; set; } = 8;
    public int NursingAssistantPerShift { get; set; } = 2;

    // Option A: Exact 8 RN + 2 NA per shift with 27 RN + 8 NA pool (small leave buffer)
    public bool RequireDailyShift { get; set; } = false;
    public bool AllowAboveMinimumCoverage { get; set; } = false;

    // RN Experience-Tier Skill-Mix constraints per shift (within the 8 RNs)
    public int MinShiftLeadRn10PlusPerShift { get; set; } = 1;
    public int MinRn5To10PerShift { get; set; } = 1;
    public int MaxJuniorRn0To2PerShift { get; set; } = 3;

    // Disabled (0) so nurses can work ~27-28 days/month with rotating rest/leave days
    public int MaxConsecutiveWorkingDays { get; set; } = 0;
    public int MaxConsecutiveNightShifts { get; set; } = 3;
    public List<string> ActiveShiftCodes { get; set; } = ["DAY", "EVE", "NGT"];

    // Strict 4-pair allowlist (Option 2A):
    // Allowed: DAY->NGT, DAY->DAY, EVE->DAY, NGT->EVE
    // Forbidden (all other 5 pairs; Admin may still ForceOverrule with OverruleReason):
    public List<TurnaroundRule> ForbiddenTurnarounds { get; set; } =
    [
        new("NGT", "DAY"),
        new("DAY", "EVE"),
        new("EVE", "EVE"),
        new("EVE", "NGT"),
        new("NGT", "NGT"),
        new("D12", "N12"),
        new("N12", "D12")
    ];

    public int WeightTargetHoursDeviation { get; set; } = 0;
    public int WeightTotalShiftsFairness { get; set; } = 20;
    public int WeightPerNurseShiftBalance { get; set; } = 25;
    public int WeightDailyShiftSizeBalance { get; set; } = 0;
    public int WeightWeekendFairness { get; set; } = 10;
    public int WeightNightFairness { get; set; } = 15;
    public int WeightPreference { get; set; } = 5;
}

public sealed record TurnaroundRule(string PreviousShiftCode, string NextShiftCode);
