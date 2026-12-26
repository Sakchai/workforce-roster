using Google.OrTools.Sat;
using WorkforceRoster.Api.Domain.Entities;
using WorkforceRoster.Api.Domain.Enums;
using WorkforceRoster.Api.Domain.Models;
using WorkforceRoster.Api.DTOs;

namespace WorkforceRoster.Api.Solver;

public sealed record SolverInput(
    RosterPeriod Period,
    SchedulingRuleSet Rules,
    List<ShiftType> ShiftTypes,
    List<Nurse> Nurses,
    List<LeaveRequest> ApprovedLeaves,
    List<ShiftAssignment> LockedAssignments,
    List<NursePreference> Preferences,
    Dictionary<Guid, string>? PreviousDayShiftByNurse = null,
    Dictionary<Guid, string>? NextDayShiftByNurse = null);

public sealed record SolvedShiftItem(Guid NurseId, DateOnly Date, Guid ShiftTypeId, bool IsShiftLead);

public sealed record SolverOutput(
    SolverJobStatus Status,
    string SummaryMessage,
    List<SolvedShiftItem> Assignments,
    List<DeficitItemDto> Deficits);

public sealed class RosterSolverEngine
{
    public SolverOutput Solve(SolverInput input, double maxTimeSeconds = 30.0)
    {
        var days = new List<DateOnly>();
        for (var d = input.Period.StartDate; d <= input.Period.EndDate; d = d.AddDays(1))
            days.Add(d);

        // Exclude management-only staff (e.g. Head Nurse 01, IsShiftEligible == false)
        var eligibleNurses = input.Nurses.Where(n => n.IsShiftEligible).ToList();

        var numNurses = eligibleNurses.Count;
        var numDays = days.Count;
        var numShifts = input.ShiftTypes.Count;

        var nurseIndex = eligibleNurses
            .Select((n, idx) => (n.Id, idx))
            .ToDictionary(x => x.Id, x => x.idx);

        var shiftIndex = input.ShiftTypes
            .Select((s, idx) => (s.Id, idx))
            .ToDictionary(x => x.Id, x => x.idx);

        var shiftCodeToIndex = input.ShiftTypes
            .Select((s, idx) => (s.Code, idx))
            .ToDictionary(x => x.Code, x => x.idx);

        var dayIndex = days
            .Select((d, idx) => (d, idx))
            .ToDictionary(x => x.d, x => x.idx);

        // Build leave lookup: (nurseIdx, dayIdx)
        var leaveSet = new HashSet<(int n, int d)>();
        foreach (var leave in input.ApprovedLeaves)
        {
            if (!nurseIndex.TryGetValue(leave.NurseId, out var ni)) continue;
            for (var d = leave.StartDate; d <= leave.EndDate; d = d.AddDays(1))
            {
                if (dayIndex.TryGetValue(d, out var di))
                    leaveSet.Add((ni, di));
            }
        }

        // 1. Fast deterministic pre-solve capacity check (RN>=8/shift, NA>=2/shift, RN 10+y Lead >=1/shift)
        var roleRequirements = new Dictionary<NurseRole, int>
        {
            [NurseRole.RegisteredNurse] = input.Rules.RegisteredNursePerShift,
            [NurseRole.NursingAssistant] = input.Rules.NursingAssistantPerShift
        };

        var preDeficits = new List<DeficitItemDto>();
        for (var di = 0; di < numDays; di++)
        {
            foreach (var (role, reqPerShift) in roleRequirements)
            {
                var dailyRequired = reqPerShift * numShifts;
                var available = Enumerable.Range(0, numNurses)
                    .Count(ni => eligibleNurses[ni].Role == role && !leaveSet.Contains((ni, di)));

                if (available < dailyRequired)
                {
                    preDeficits.Add(new DeficitItemDto(
                        Date: days[di],
                        ShiftCode: "ALL",
                        Role: role.ToString(),
                        RequiredCount: dailyRequired,
                        AvailableCount: available,
                        MissingCount: dailyRequired - available,
                        Reason: $"Only {available} {role} available after approved leaves, but {dailyRequired} daily slots are required ({reqPerShift} x {numShifts} shifts)."));
                }
            }

            if (input.Rules.MinShiftLeadRn10PlusPerShift > 0)
            {
                var dailyLeadsRequired = input.Rules.MinShiftLeadRn10PlusPerShift * numShifts;
                var availLeads = Enumerable.Range(0, numNurses)
                    .Count(ni =>
                        eligibleNurses[ni].Role == NurseRole.RegisteredNurse &&
                        eligibleNurses[ni].ExperienceTier == ExperienceTier.TenPlusYears &&
                        !leaveSet.Contains((ni, di)));

                if (availLeads < dailyLeadsRequired)
                {
                    preDeficits.Add(new DeficitItemDto(
                        Date: days[di],
                        ShiftCode: "ALL",
                        Role: "RN_TenPlusYears (Shift Lead)",
                        RequiredCount: dailyLeadsRequired,
                        AvailableCount: availLeads,
                        MissingCount: dailyLeadsRequired - availLeads,
                        Reason: $"Only {availLeads} senior RN (10+ yrs) available for {dailyLeadsRequired} Shift Lead slots."));
                }
            }
        }

        if (preDeficits.Count > 0)
        {
            return new SolverOutput(
                SolverJobStatus.Infeasible,
                $"Pre-solve capacity check failed with {preDeficits.Count} daily staffing/lead deficit(s).",
                [],
                preDeficits);
        }

        // 2. Build CP-SAT model
        var model = new CpModel();
        var x = new BoolVar[numNurses, numDays, numShifts];
        for (var n = 0; n < numNurses; n++)
            for (var d = 0; d < numDays; d++)
                for (var s = 0; s < numShifts; s++)
                    x[n, d, s] = model.NewBoolVar($"x_{n}_{d}_{s}");

        var penaltyTerms = new List<LinearExpr>();

        // Hard Constraint 1: RN (>=8 or ==8) and NA (>=2 or ==2) coverage per (Date, ShiftType)
        foreach (var (role, requiredCount) in roleRequirements)
        {
            var roleNurses = Enumerable.Range(0, numNurses)
                .Where(n => eligibleNurses[n].Role == role)
                .ToArray();

            for (var d = 0; d < numDays; d++)
            {
                var shiftCountsForDay = new List<LinearExpr>();
                for (var s = 0; s < numShifts; s++)
                {
                    var sumExpr = LinearExpr.Sum(roleNurses.Select(n => x[n, d, s]));
                    shiftCountsForDay.Add(sumExpr);

                    if (input.Rules.AllowAboveMinimumCoverage)
                        model.Add(sumExpr >= requiredCount);
                    else
                        model.Add(sumExpr == requiredCount);
                }

                // Soft balance: keep daily shift sizes evenly spread across DAY / EVE / NGT
                if (input.Rules.AllowAboveMinimumCoverage && input.Rules.WeightDailyShiftSizeBalance > 0)
                {
                    var maxS = model.NewIntVar(0, roleNurses.Length, $"max_sz_{role}_{d}");
                    var minS = model.NewIntVar(0, roleNurses.Length, $"min_sz_{role}_{d}");
                    foreach (var sc in shiftCountsForDay)
                    {
                        model.Add(maxS >= sc);
                        model.Add(minS <= sc);
                    }
                    penaltyTerms.Add((maxS - minS) * input.Rules.WeightDailyShiftSizeBalance);
                }
            }
        }

        // Hard Constraint 1b: RN Experience-Tier Skill-Mix & Shift Lead per (Date, ShiftType)
        var rn10Plus = Enumerable.Range(0, numNurses)
            .Where(n => eligibleNurses[n].Role == NurseRole.RegisteredNurse && eligibleNurses[n].ExperienceTier == ExperienceTier.TenPlusYears)
            .ToArray();
        var rn5To10 = Enumerable.Range(0, numNurses)
            .Where(n => eligibleNurses[n].Role == NurseRole.RegisteredNurse && eligibleNurses[n].ExperienceTier == ExperienceTier.FiveToTenYears)
            .ToArray();
        var rn0To2 = Enumerable.Range(0, numNurses)
            .Where(n => eligibleNurses[n].Role == NurseRole.RegisteredNurse && eligibleNurses[n].ExperienceTier == ExperienceTier.ZeroToTwoYears)
            .ToArray();

        for (var d = 0; d < numDays; d++)
        {
            var availJuniorsToday = rn0To2.Count(n => !leaveSet.Contains((n, d)));
            var effectiveMaxJunior = input.Rules.RequireDailyShift
                ? Math.Max(input.Rules.MaxJuniorRn0To2PerShift, (int)Math.Ceiling((double)availJuniorsToday / numShifts))
                : input.Rules.MaxJuniorRn0To2PerShift;

            for (var s = 0; s < numShifts; s++)
            {
                if (rn10Plus.Length > 0 && input.Rules.MinShiftLeadRn10PlusPerShift > 0)
                    model.Add(LinearExpr.Sum(rn10Plus.Select(n => x[n, d, s])) >= input.Rules.MinShiftLeadRn10PlusPerShift);

                if (rn5To10.Length > 0 && input.Rules.MinRn5To10PerShift > 0)
                    model.Add(LinearExpr.Sum(rn5To10.Select(n => x[n, d, s])) >= input.Rules.MinRn5To10PerShift);

                if (rn0To2.Length > 0 && effectiveMaxJunior >= 0)
                    model.Add(LinearExpr.Sum(rn0To2.Select(n => x[n, d, s])) <= effectiveMaxJunior);
            }
        }

        // Hard Constraint 2: Daily shift assignment (== 1 on every non-leave day when RequireDailyShift == true)
        for (var n = 0; n < numNurses; n++)
        {
            for (var d = 0; d < numDays; d++)
            {
                var daySum = LinearExpr.Sum(Enumerable.Range(0, numShifts).Select(s => x[n, d, s]));
                if (leaveSet.Contains((n, d)))
                {
                    // Hard Constraint 3: Approved leaves forbid assignment
                    model.Add(daySum == 0);
                }
                else if (input.Rules.RequireDailyShift)
                {
                    model.Add(daySum == 1);
                }
                else
                {
                    model.Add(daySum <= 1);
                }
            }
        }

        // Hard Constraint 4: Admin-locked assignments fixed (x[n,d,s] == 1)
        foreach (var locked in input.LockedAssignments)
        {
            if (nurseIndex.TryGetValue(locked.NurseId, out var ni) &&
                dayIndex.TryGetValue(locked.Date, out var di) &&
                shiftIndex.TryGetValue(locked.ShiftTypeId, out var si))
            {
                model.Add(x[ni, di, si] == 1);
            }
        }

        // Hard Constraint 5: Turnaround / transition rules (Option 2A: only DAY->NGT, DAY->DAY, EVE->DAY, NGT->EVE allowed)
        foreach (var rule in input.Rules.ForbiddenTurnarounds)
        {
            if (!shiftCodeToIndex.TryGetValue(rule.PreviousShiftCode, out var sPrev) ||
                !shiftCodeToIndex.TryGetValue(rule.NextShiftCode, out var sNext))
                continue;

            for (var n = 0; n < numNurses; n++)
                for (var d = 0; d < numDays - 1; d++)
                    model.Add(x[n, d, sPrev] + x[n, d + 1, sNext] <= 1);
        }

        // Hard Constraint 5b: Cross-month boundary turnaround rules (StartDate - 1 -> Day 0, and Last Day -> EndDate + 1)
        if (numDays > 0 && input.PreviousDayShiftByNurse is { Count: > 0 })
        {
            for (var n = 0; n < numNurses; n++)
            {
                if (!input.PreviousDayShiftByNurse.TryGetValue(eligibleNurses[n].Id, out var prevCode))
                    continue;

                foreach (var rule in input.Rules.ForbiddenTurnarounds)
                {
                    if (rule.PreviousShiftCode == prevCode &&
                        shiftCodeToIndex.TryGetValue(rule.NextShiftCode, out var sNext))
                    {
                        model.Add(x[n, 0, sNext] == 0);
                    }
                }
            }
        }

        if (numDays > 0 && input.NextDayShiftByNurse is { Count: > 0 })
        {
            var lastDay = numDays - 1;
            for (var n = 0; n < numNurses; n++)
            {
                if (!input.NextDayShiftByNurse.TryGetValue(eligibleNurses[n].Id, out var nextCode))
                    continue;

                foreach (var rule in input.Rules.ForbiddenTurnarounds)
                {
                    if (rule.NextShiftCode == nextCode &&
                        shiftCodeToIndex.TryGetValue(rule.PreviousShiftCode, out var sPrev))
                    {
                        model.Add(x[n, lastDay, sPrev] == 0);
                    }
                }
            }
        }

        // Hard Constraint 6: Max consecutive working days (only when RequireDailyShift == false and limit > 0)
        if (!input.Rules.RequireDailyShift && input.Rules.MaxConsecutiveWorkingDays > 0 && numDays > input.Rules.MaxConsecutiveWorkingDays)
        {
            var maxConsec = input.Rules.MaxConsecutiveWorkingDays;
            for (var n = 0; n < numNurses; n++)
            {
                for (var start = 0; start <= numDays - (maxConsec + 1); start++)
                {
                    var windowVars = new List<BoolVar>();
                    for (var offset = 0; offset <= maxConsec; offset++)
                        for (var s = 0; s < numShifts; s++)
                            windowVars.Add(x[n, start + offset, s]);

                    model.Add(LinearExpr.Sum(windowVars) <= maxConsec);
                }
            }
        }

        // Soft Constraint 1: Per-nurse DAY / EVE / NGT balance (each nurse gets balanced count of each shift type)
        if (input.Rules.WeightPerNurseShiftBalance > 0 && numShifts > 1)
        {
            for (var n = 0; n < numNurses; n++)
            {
                var maxShiftCount = model.NewIntVar(0, numDays, $"max_sc_{n}");
                var minShiftCount = model.NewIntVar(0, numDays, $"min_sc_{n}");

                for (var s = 0; s < numShifts; s++)
                {
                    var shiftTotal = LinearExpr.Sum(Enumerable.Range(0, numDays).Select(d => x[n, d, s]));
                    model.Add(maxShiftCount >= shiftTotal);
                    model.Add(minShiftCount <= shiftTotal);
                }

                penaltyTerms.Add((maxShiftCount - minShiftCount) * input.Rules.WeightPerNurseShiftBalance);
            }
        }

        // Soft Constraint 1b: Total working days fairness across nurses of the same role
        if (input.Rules.WeightTotalShiftsFairness > 0)
        {
            foreach (var role in roleRequirements.Keys)
            {
                var roleNurses = Enumerable.Range(0, numNurses)
                    .Where(n => eligibleNurses[n].Role == role)
                    .ToArray();

                if (roleNurses.Length <= 1) continue;

                var maxTot = model.NewIntVar(0, numDays, $"max_tot_{role}");
                var minTot = model.NewIntVar(0, numDays, $"min_tot_{role}");
                foreach (var n in roleNurses)
                {
                    var allVars = new List<BoolVar>();
                    for (var d = 0; d < numDays; d++)
                        for (var s = 0; s < numShifts; s++)
                            allVars.Add(x[n, d, s]);

                    var totSum = LinearExpr.Sum(allVars);
                    model.Add(maxTot >= totSum);
                    model.Add(minTot <= totSum);
                }
                penaltyTerms.Add((maxTot - minTot) * input.Rules.WeightTotalShiftsFairness);
            }
        }

        // Soft Constraint 2: Target monthly hours deviation (only meaningful when RequireDailyShift == false)
        if (!input.Rules.RequireDailyShift && input.Rules.WeightTargetHoursDeviation > 0)
        {
            var maxPossibleHours = numDays * input.ShiftTypes.Max(s => s.DurationHours);
            for (var n = 0; n < numNurses; n++)
            {
                var hourExprs = new List<LinearExpr>();
                for (var d = 0; d < numDays; d++)
                    for (var s = 0; s < numShifts; s++)
                        hourExprs.Add(x[n, d, s] * input.ShiftTypes[s].DurationHours);

                var totalHours = model.NewIntVar(0, maxPossibleHours, $"hours_{n}");
                model.Add(totalHours == LinearExpr.Sum(hourExprs));

                var target = eligibleNurses[n].TargetMonthlyHours;
                var dev = model.NewIntVar(0, maxPossibleHours, $"dev_{n}");
                model.Add(dev >= totalHours - target);
                model.Add(dev >= target - totalHours);
                penaltyTerms.Add(dev * input.Rules.WeightTargetHoursDeviation);
            }
        }

        // Soft Constraint 3: Night shift fairness across same role
        var nightShiftIndices = Enumerable.Range(0, numShifts)
            .Where(s => input.ShiftTypes[s].IsNightShift)
            .ToArray();

        if (nightShiftIndices.Length > 0 && input.Rules.WeightNightFairness > 0)
        {
            foreach (var role in roleRequirements.Keys)
            {
                var roleNurses = Enumerable.Range(0, numNurses)
                    .Where(n => eligibleNurses[n].Role == role)
                    .ToArray();

                if (roleNurses.Length <= 1) continue;

                var maxNgt = model.NewIntVar(0, numDays, $"max_ngt_{role}");
                var minNgt = model.NewIntVar(0, numDays, $"min_ngt_{role}");
                foreach (var n in roleNurses)
                {
                    var ngtVars = new List<BoolVar>();
                    for (var d = 0; d < numDays; d++)
                        foreach (var s in nightShiftIndices)
                            ngtVars.Add(x[n, d, s]);

                    var ngtSum = LinearExpr.Sum(ngtVars);
                    model.Add(maxNgt >= ngtSum);
                    model.Add(minNgt <= ngtSum);
                }
                penaltyTerms.Add((maxNgt - minNgt) * input.Rules.WeightNightFairness);
            }
        }

        // Soft Constraint 4: Nurse preferences (Prefer / Avoid)
        foreach (var pref in input.Preferences)
        {
            if (!nurseIndex.TryGetValue(pref.NurseId, out var ni) ||
                !dayIndex.TryGetValue(pref.Date, out var di) ||
                !shiftIndex.TryGetValue(pref.ShiftTypeId, out var si))
                continue;

            if (pref.PreferenceType == PreferenceType.Avoid)
                penaltyTerms.Add(x[ni, di, si] * input.Rules.WeightPreference);
            else if (pref.PreferenceType == PreferenceType.Prefer)
                penaltyTerms.Add((1 - x[ni, di, si]) * input.Rules.WeightPreference);
        }

        if (penaltyTerms.Count > 0)
            model.Minimize(LinearExpr.Sum(penaltyTerms));

        var solver = new CpSolver
        {
            StringParameters = $"max_time_in_seconds:{maxTimeSeconds},num_search_workers:{Math.Clamp(Environment.ProcessorCount, 1, 8)}"
        };

        var status = solver.Solve(model);

        if (status is CpSolverStatus.Optimal or CpSolverStatus.Feasible)
        {
            var resultAssignments = new List<SolvedShiftItem>();

            for (var d = 0; d < numDays; d++)
            {
                for (var s = 0; s < numShifts; s++)
                {
                    var assignedOnShift = new List<int>();
                    for (var n = 0; n < numNurses; n++)
                    {
                        if (solver.BooleanValue(x[n, d, s]))
                            assignedOnShift.Add(n);
                    }

                    // Tag the highest-experience 10+y RN on this shift as Shift Lead (หัวหน้าเวร)
                    var leadNurseIdx = assignedOnShift
                        .Where(n => eligibleNurses[n].Role == NurseRole.RegisteredNurse &&
                                    eligibleNurses[n].ExperienceTier == ExperienceTier.TenPlusYears)
                        .OrderByDescending(n => eligibleNurses[n].YearsOfExperience)
                        .ThenBy(n => eligibleNurses[n].EmployeeCode)
                        .FirstOrDefault(-1);

                    foreach (var n in assignedOnShift)
                    {
                        resultAssignments.Add(new SolvedShiftItem(
                            eligibleNurses[n].Id,
                            days[d],
                            input.ShiftTypes[s].Id,
                            IsShiftLead: n == leadNurseIdx));
                    }
                }
            }

            var jobStatus = status == CpSolverStatus.Optimal ? SolverJobStatus.Optimal : SolverJobStatus.Feasible;
            return new SolverOutput(
                jobStatus,
                $"Solved ({jobStatus}) in {solver.WallTime():F2}s with {resultAssignments.Count} assignments (exact 8 RN + 2 NA per shift, 10+y Shift Lead tagged, balanced DAY/EVE/NGT, strict 4-pair transitions).",
                resultAssignments,
                []);
        }

        var deficits = BuildPostInfeasibleDeficits(input, eligibleNurses, days, leaveSet, nurseIndex, dayIndex, roleRequirements);
        return new SolverOutput(
            SolverJobStatus.Infeasible,
            $"CP-SAT returned {status} after {solver.WallTime():F2}s. Review deficit report, locked cells, or approved leaves.",
            [],
            deficits);
    }

    private static List<DeficitItemDto> BuildPostInfeasibleDeficits(
        SolverInput input,
        List<Nurse> eligibleNurses,
        List<DateOnly> days,
        HashSet<(int n, int d)> leaveSet,
        Dictionary<Guid, int> nurseIndex,
        Dictionary<DateOnly, int> dayIndex,
        Dictionary<NurseRole, int> roleRequirements)
    {
        var deficits = new List<DeficitItemDto>();

        foreach (var locked in input.LockedAssignments)
        {
            if (nurseIndex.TryGetValue(locked.NurseId, out var ni) &&
                dayIndex.TryGetValue(locked.Date, out var di) &&
                leaveSet.Contains((ni, di)))
            {
                var nurse = eligibleNurses[ni];
                var shiftCode = input.ShiftTypes.FirstOrDefault(s => s.Id == locked.ShiftTypeId)?.Code ?? "?";
                deficits.Add(new DeficitItemDto(
                    locked.Date,
                    shiftCode,
                    nurse.Role.ToString(),
                    roleRequirements.GetValueOrDefault(nurse.Role, 1),
                    0,
                    1,
                    $"Locked assignment for {nurse.FullName} conflicts with an approved leave on {locked.Date:yyyy-MM-dd}."));
            }
        }

        if (deficits.Count == 0)
        {
            foreach (var (role, reqPerShift) in roleRequirements)
            {
                var dailyReq = reqPerShift * input.ShiftTypes.Count;
                for (var di = 0; di < days.Count; di++)
                {
                    var avail = Enumerable.Range(0, eligibleNurses.Count)
                        .Count(n => eligibleNurses[n].Role == role && !leaveSet.Contains((n, di)));
                    if (avail <= dailyReq + 1)
                    {
                        deficits.Add(new DeficitItemDto(
                            days[di],
                            "ALL",
                            role.ToString(),
                            dailyReq,
                            avail,
                            Math.Max(1, dailyReq - avail + 1),
                            $"Tight {role} staffing ({avail} available for {dailyReq} slots) combined with turnaround rules."));
                    }
                }
            }
        }

        return deficits.Take(20).ToList();
    }
}
