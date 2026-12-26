using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WorkforceRoster.Api.Domain.Entities;
using WorkforceRoster.Api.Domain.Enums;
using WorkforceRoster.Api.Domain.Models;
using WorkforceRoster.Api.Domain.Services;

namespace WorkforceRoster.Api.Data;

public static class DbSeeder
{
    public const string DefaultDemoPassword = "Password123!";

    public static async Task SeedAsync(NspDbContext db, ILogger logger, CancellationToken ct = default)
    {
        await db.Database.EnsureCreatedAsync(ct);

        if (!await db.ShiftTypes.AnyAsync(ct))
        {
            var shifts = new List<ShiftType>
            {
                new() { Code = "DAY", Name = "Day Shift (07:00-15:00)", StartTime = new TimeOnly(7, 0), EndTime = new TimeOnly(15, 0), DurationHours = 8, IsNightShift = false, IsActiveInDefaultSchedule = true, ColorHex = "#2563eb" },
                new() { Code = "EVE", Name = "Evening Shift (15:00-23:00)", StartTime = new TimeOnly(15, 0), EndTime = new TimeOnly(23, 0), DurationHours = 8, IsNightShift = false, IsActiveInDefaultSchedule = true, ColorHex = "#7c3aed" },
                new() { Code = "NGT", Name = "Night Shift (23:00-07:00)", StartTime = new TimeOnly(23, 0), EndTime = new TimeOnly(7, 0), DurationHours = 8, IsNightShift = true, IsActiveInDefaultSchedule = true, ColorHex = "#0f172a" },
                new() { Code = "D12", Name = "Day Shift (12h)", StartTime = new TimeOnly(7, 0), EndTime = new TimeOnly(19, 0), DurationHours = 12, IsNightShift = false, IsActiveInDefaultSchedule = false, ColorHex = "#0284c7" },
                new() { Code = "N12", Name = "Night Shift (12h)", StartTime = new TimeOnly(19, 0), EndTime = new TimeOnly(7, 0), DurationHours = 12, IsNightShift = true, IsActiveInDefaultSchedule = false, ColorHex = "#312e81" }
            };
            db.ShiftTypes.AddRange(shifts);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Seeded {Count} shift types (DAY 07:00-15:00, EVE 15:00-23:00, NGT 23:00-07:00).", shifts.Count);
        }

        if (!await db.Nurses.AnyAsync(ct))
        {
            var hasher = new PasswordHasher<Nurse>();
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var nurses = new List<Nurse>();

            // 1 Head Nurse (Management / Roster Admin only, Mon-Fri, Sat-Sun off, does NOT enter shifts)
            var hnHireDate = today.AddYears(-15).AddMonths(-2);
            var (hnYears, hnTier) = ExperienceCalculator.Evaluate(hnHireDate, today);
            var hn = new Nurse
            {
                EmployeeCode = "HN01",
                FullName = "Head Nurse 01",
                Email = "hn01@hospital.local",
                Department = "IPD Ward 4A",
                Position = "Head Nurse",
                HireDate = hnHireDate,
                Role = NurseRole.HeadNurse,
                ExperienceTier = hnTier,
                YearsOfExperience = hnYears,
                IsShiftEligible = false,
                IsAdmin = true,
                TargetMonthlyHours = 160
            };
            hn.PasswordHash = hasher.HashPassword(hn, DefaultDemoPassword);
            nurses.Add(hn);

            // 27 Registered Nurses with HireDate determining exact years & ExperienceTier:
            // RN01-RN06: 10+ years (6 Shift Leads / หัวหน้าเวร)
            // RN07-RN14: 5-9 years (8 Experienced)
            // RN15-RN21: 3-4 years (7 Mid-level)
            // RN22-RN27: 0-2 years (6 Junior)
            for (var i = 1; i <= 27; i++)
            {
                var (targetYears, position, label) = i switch
                {
                    <= 6 => (10 + (i % 6), "Senior Registered Nurse (Shift Lead)", "10+y"),
                    <= 14 => (5 + (i % 5), "Registered Nurse (Senior)", "5-10y"),
                    <= 21 => (3 + (i % 2), "Registered Nurse", "3-4y"),
                    _ => (i % 3, "Junior Registered Nurse", "0-2y")
                };

                var hireDate = today.AddYears(-targetYears).AddMonths(-(i % 6) - 1);
                var (years, tier) = ExperienceCalculator.Evaluate(hireDate, today);

                var rn = new Nurse
                {
                    EmployeeCode = $"RN{i:00}",
                    FullName = $"Registered Nurse {i:00} ({label})",
                    Email = $"rn{i:00}@hospital.local",
                    Department = "IPD Ward 4A",
                    Position = position,
                    HireDate = hireDate,
                    Role = NurseRole.RegisteredNurse,
                    ExperienceTier = tier,
                    YearsOfExperience = years,
                    IsShiftEligible = true,
                    IsAdmin = false,
                    TargetMonthlyHours = 216
                };
                rn.PasswordHash = hasher.HashPassword(rn, DefaultDemoPassword);
                nurses.Add(rn);
            }

            // 7 Nursing Assistants with HireDate determining years & ExperienceTier
            for (var i = 1; i <= 7; i++)
            {
                var targetYears = 1 + (i % 7);
                var hireDate = today.AddYears(-targetYears).AddMonths(-(i % 5) - 1);
                var (years, tier) = ExperienceCalculator.Evaluate(hireDate, today);

                var na = new Nurse
                {
                    EmployeeCode = $"NA{i:00}",
                    FullName = $"Nursing Assistant {i:00}",
                    Email = $"na{i:00}@hospital.local",
                    Department = "IPD Ward 4A",
                    Position = "Nursing Assistant",
                    HireDate = hireDate,
                    Role = NurseRole.NursingAssistant,
                    ExperienceTier = tier,
                    YearsOfExperience = years,
                    IsShiftEligible = true,
                    IsAdmin = false,
                    TargetMonthlyHours = 216
                };
                na.PasswordHash = hasher.HashPassword(na, DefaultDemoPassword);
                nurses.Add(na);
            }

            db.Nurses.AddRange(nurses);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Seeded {Count} staff with Department, Position, and HireDate-calculated experience (1 HeadNurse, 27 RN, 7 NA).", nurses.Count);
        }

        if (!await db.RosterPeriods.AnyAsync(ct))
        {
            var nextMonth = DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(1);
            var startDate = new DateOnly(nextMonth.Year, nextMonth.Month, 1);
            var endDate = startDate.AddMonths(1).AddDays(-1);

            var period = new RosterPeriod
            {
                Name = $"{startDate:MMMM yyyy} Ward Roster",
                Year = startDate.Year,
                Month = startDate.Month,
                StartDate = startDate,
                EndDate = endDate,
                RuleSetJson = JsonSerializer.Serialize(new SchedulingRuleSet())
            };
            db.RosterPeriods.Add(period);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Seeded initial roster period '{Name}' ({Start} - {End}).", period.Name, startDate, endDate);

            // Seed 2 sample leave requests (1 approved, 1 pending)
            var rn1 = await db.Nurses.FirstAsync(x => x.EmployeeCode == "RN01", ct);
            var na1 = await db.Nurses.FirstAsync(x => x.EmployeeCode == "NA01", ct);
            var hn1 = await db.Nurses.FirstAsync(x => x.EmployeeCode == "HN01", ct);

            db.LeaveRequests.AddRange(
                new LeaveRequest
                {
                    NurseId = rn1.Id,
                    LeaveType = LeaveType.Vacation,
                    StartDate = startDate.AddDays(4),
                    EndDate = startDate.AddDays(5),
                    Reason = "Planned family vacation",
                    Status = LeaveStatus.Approved,
                    ReviewedByAdminId = hn1.Id,
                    ReviewedAt = DateTime.UtcNow
                },
                new LeaveRequest
                {
                    NurseId = na1.Id,
                    LeaveType = LeaveType.Personal,
                    StartDate = startDate.AddDays(9),
                    EndDate = startDate.AddDays(9),
                    Reason = "Personal errand",
                    Status = LeaveStatus.Pending
                });
            await db.SaveChangesAsync(ct);
        }
    }
}
