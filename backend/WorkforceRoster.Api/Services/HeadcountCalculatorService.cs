using Microsoft.EntityFrameworkCore;
using WorkforceRoster.Api.Data;
using WorkforceRoster.Api.Domain.Enums;
using WorkforceRoster.Api.DTOs;

namespace WorkforceRoster.Api.Services;

public interface IHeadcountCalculatorService
{
    Task<CapacityReportDto> CalculateAsync(
        int shiftsPerDay = 3,
        int workingDaysPerMonthPerNurse = 20,
        int daysInMonth = 30,
        double leaveBufferPercent = 15.0,
        CancellationToken ct = default);
}

public sealed class HeadcountCalculatorService : IHeadcountCalculatorService
{
    private readonly NspDbContext _db;

    public HeadcountCalculatorService(NspDbContext db)
    {
        _db = db;
    }

    public async Task<CapacityReportDto> CalculateAsync(
        int shiftsPerDay = 3,
        int workingDaysPerMonthPerNurse = 20,
        int daysInMonth = 30,
        double leaveBufferPercent = 15.0,
        CancellationToken ct = default)
    {
        shiftsPerDay = Math.Clamp(shiftsPerDay, 1, 3);
        workingDaysPerMonthPerNurse = Math.Clamp(workingDaysPerMonthPerNurse, 10, 26);
        daysInMonth = Math.Clamp(daysInMonth, 28, 31);
        leaveBufferPercent = Math.Clamp(leaveBufferPercent, 0.0, 50.0);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var activeNurses = await _db.Nurses
            .AsNoTracking()
            .Where(n => n.IsActive)
            .Select(n => new { n.Role, n.HireDate, n.IsShiftEligible })
            .ToListAsync(ct);

        var hnCount = activeNurses.Count(n => n.Role == NurseRole.HeadNurse);
        var rnLeadCount = activeNurses.Count(n =>
            n.Role == NurseRole.RegisteredNurse &&
            n.IsShiftEligible &&
            WorkforceRoster.Api.Domain.Services.ExperienceCalculator.Evaluate(n.HireDate, today).Tier == ExperienceTier.TenPlusYears);
        var rnTotalCount = activeNurses.Count(n => n.Role == NurseRole.RegisteredNurse && n.IsShiftEligible);
        var naCount = activeNurses.Count(n => n.Role == NurseRole.NursingAssistant && n.IsShiftEligible);

        RoleCapacityDto BuildShiftRole(string label, int perShift, int current)
        {
            var dailySlots = perShift * shiftsPerDay;
            var monthlySlots = dailySlots * daysInMonth;
            var minHeadcount = (int)Math.Ceiling((double)monthlySlots / workingDaysPerMonthPerNurse);
            var recHeadcount = (int)Math.Ceiling(minHeadcount * (1.0 + leaveBufferPercent / 100.0));

            return new RoleCapacityDto(
                Role: label,
                RequiredPerShift: perShift,
                ShiftsPerDay: shiftsPerDay,
                DailySlotsRequired: dailySlots,
                CurrentHeadcount: current,
                MinimumHeadcount: minHeadcount,
                RecommendedHeadcount: recHeadcount,
                DeficitAgainstMinimum: Math.Max(0, minHeadcount - current),
                DeficitAgainstRecommended: Math.Max(0, recHeadcount - current),
                IsSufficient: current >= minHeadcount);
        }

        // Head Nurse 01 is management-only (Mon-Fri admin, Sat-Sun off, 0 shift slots)
        var hnDto = new RoleCapacityDto(
            Role: "HeadNurse (Admin Mon-Fri)",
            RequiredPerShift: 0,
            ShiftsPerDay: 0,
            DailySlotsRequired: 0,
            CurrentHeadcount: hnCount,
            MinimumHeadcount: 1,
            RecommendedHeadcount: 1,
            DeficitAgainstMinimum: Math.Max(0, 1 - hnCount),
            DeficitAgainstRecommended: Math.Max(0, 1 - hnCount),
            IsSufficient: hnCount >= 1);

        var roleDtos = new List<RoleCapacityDto>
        {
            hnDto,
            BuildShiftRole("RN Shift Lead (10+ yrs)", 1, rnLeadCount),
            BuildShiftRole("RegisteredNurse (Total 8/shift)", 8, rnTotalCount),
            BuildShiftRole("NursingAssistant (2/shift)", 2, naCount)
        };

        return new CapacityReportDto(
            ShiftsPerDay: shiftsPerDay,
            WorkingDaysPerMonthPerNurse: workingDaysPerMonthPerNurse,
            DaysInMonth: daysInMonth,
            LeaveBufferPercent: leaveBufferPercent,
            TotalRequiredPerShift: 10, // 8 RN (incl. >=1 Shift Lead 10+y) + 2 NA
            Roles: roleDtos,
            IsOverallSufficient: roleDtos.All(r => r.IsSufficient));
    }
}
