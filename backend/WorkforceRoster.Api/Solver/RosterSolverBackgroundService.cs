using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkforceRoster.Api.Data;
using WorkforceRoster.Api.Domain.Entities;
using WorkforceRoster.Api.Domain.Enums;
using WorkforceRoster.Api.Domain.Models;

namespace WorkforceRoster.Api.Solver;

public sealed class RosterSolverBackgroundService : BackgroundService
{
    private readonly SolverJobQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<RosterSolverBackgroundService> _logger;

    public RosterSolverBackgroundService(
        SolverJobQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<RosterSolverBackgroundService> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("RosterSolverBackgroundService started.");

        await foreach (var jobId in _queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ProcessJobAsync(jobId, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Unhandled error processing solver job {JobId}.", jobId);
                await MarkFailedAsync(jobId, ex.Message, stoppingToken);
            }
        }
    }

    private async Task ProcessJobAsync(Guid jobId, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NspDbContext>();
        var engine = scope.ServiceProvider.GetRequiredService<RosterSolverEngine>();

        var job = await db.SolverJobs
            .Include(j => j.RosterPeriod)
            .FirstOrDefaultAsync(j => j.Id == jobId, ct);

        if (job is null)
        {
            _logger.LogWarning("Solver job {JobId} not found.", jobId);
            return;
        }

        job.Status = SolverJobStatus.Running;
        job.StartedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        var period = job.RosterPeriod;
        var rules = JsonSerializer.Deserialize<SchedulingRuleSet>(period.RuleSetJson) ?? new SchedulingRuleSet();

        var shiftTypes = await db.ShiftTypes
            .AsNoTracking()
            .Where(s => rules.ActiveShiftCodes.Contains(s.Code))
            .OrderBy(s => s.StartTime)
            .ToListAsync(ct);

        var nurses = await db.Nurses
            .AsNoTracking()
            .Where(n => n.IsActive)
            .OrderBy(n => n.Role)
            .ThenBy(n => n.EmployeeCode)
            .ToListAsync(ct);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        foreach (var n in nurses)
        {
            var (yrs, tier) = WorkforceRoster.Api.Domain.Services.ExperienceCalculator.Evaluate(n.HireDate, today);
            n.YearsOfExperience = yrs;
            n.ExperienceTier = tier;
        }

        var approvedLeaves = await db.LeaveRequests
            .AsNoTracking()
            .Where(l => l.Status == LeaveStatus.Approved &&
                        l.StartDate <= period.EndDate &&
                        l.EndDate >= period.StartDate)
            .ToListAsync(ct);

        var lockedAssignments = await db.ShiftAssignments
            .AsNoTracking()
            .Where(a => a.RosterPeriodId == period.Id && a.IsLockedByAdmin)
            .ToListAsync(ct);

        var preferences = await db.NursePreferences
            .AsNoTracking()
            .Where(p => p.RosterPeriodId == period.Id)
            .ToListAsync(ct);

        // Load cross-month boundary shifts (e.g., 31 Jan -> 1 Feb, and last day -> 1st of next month)
        var prevBoundaryDate = period.StartDate.AddDays(-1);
        var nextBoundaryDate = period.EndDate.AddDays(1);
        var boundaryAssignments = await db.ShiftAssignments
            .AsNoTracking()
            .Include(a => a.ShiftType)
            .Where(a => a.Date == prevBoundaryDate || a.Date == nextBoundaryDate)
            .ToListAsync(ct);

        var prevDayShiftByNurse = boundaryAssignments
            .Where(a => a.Date == prevBoundaryDate)
            .GroupBy(a => a.NurseId)
            .ToDictionary(g => g.Key, g => g.First().ShiftType.Code);

        var nextDayShiftByNurse = boundaryAssignments
            .Where(a => a.Date == nextBoundaryDate)
            .GroupBy(a => a.NurseId)
            .ToDictionary(g => g.Key, g => g.First().ShiftType.Code);

        var input = new SolverInput(
            period,
            rules,
            shiftTypes,
            nurses,
            approvedLeaves,
            lockedAssignments,
            preferences,
            prevDayShiftByNurse,
            nextDayShiftByNurse);

        // Run CPU-bound CP-SAT solver on thread pool
        var output = await Task.Run(() => engine.Solve(input, maxTimeSeconds: 30.0), ct);

        if (output.Status is SolverJobStatus.Optimal or SolverJobStatus.Feasible)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            // Preserve all IsLockedByAdmin assignments; replace only unlocked assignments
            var unlocked = await db.ShiftAssignments
                .Where(a => a.RosterPeriodId == period.Id && !a.IsLockedByAdmin)
                .ToListAsync(ct);

            db.ShiftAssignments.RemoveRange(unlocked);
            await db.SaveChangesAsync(ct);

            var lockedKeys = lockedAssignments
                .Select(a => (a.NurseId, a.Date))
                .ToHashSet();

            var now = DateTime.UtcNow;
            var newAssignments = output.Assignments
                .Where(a => !lockedKeys.Contains((a.NurseId, a.Date)))
                .Select(a => new ShiftAssignment
                {
                    RosterPeriodId = period.Id,
                    NurseId = a.NurseId,
                    Date = a.Date,
                    ShiftTypeId = a.ShiftTypeId,
                    IsShiftLead = a.IsShiftLead,
                    IsLockedByAdmin = false,
                    UpdatedAt = now
                })
                .ToList();

            db.ShiftAssignments.AddRange(newAssignments);

            job.Status = output.Status;
            job.SummaryMessage = output.SummaryMessage;
            job.DeficitReportJson = null;
            job.CompletedAt = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        else
        {
            job.Status = output.Status;
            job.SummaryMessage = output.SummaryMessage;
            job.DeficitReportJson = JsonSerializer.Serialize(output.Deficits);
            job.CompletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }

        _logger.LogInformation("Solver job {JobId} finished with status {Status}: {Summary}", job.Id, job.Status, job.SummaryMessage);
    }

    private async Task MarkFailedAsync(Guid jobId, string error, CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<NspDbContext>();
            var job = await db.SolverJobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
            if (job is not null)
            {
                job.Status = SolverJobStatus.Failed;
                job.SummaryMessage = $"Solver error: {error}";
                job.CompletedAt = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update job {JobId} status to Failed.", jobId);
        }
    }
}
