using System.Text.Json;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkforceRoster.Api.Authorization;
using WorkforceRoster.Api.Data;
using WorkforceRoster.Api.Domain.Entities;
using WorkforceRoster.Api.Domain.Enums;
using WorkforceRoster.Api.DTOs;
using WorkforceRoster.Api.Solver;

namespace WorkforceRoster.Api.Controllers;

[ApiVersion("1.0")]
[ApiKey]
[Authorize]
[Route("api/v{version:apiVersion}/solver")]
[ApiController]
public sealed class SolverController : ControllerBase
{
    private readonly NspDbContext _db;
    private readonly SolverJobQueue _queue;

    public SolverController(NspDbContext db, SolverJobQueue queue)
    {
        _db = db;
        _queue = queue;
    }

    [Authorize(Policy = "HeadNurseAdmin")]
    [HttpPost("periods/{periodId:guid}/run")]
    public async Task<ActionResult<SolverJobDto>> TriggerSolve(Guid periodId, CancellationToken ct)
    {
        var periodExists = await _db.RosterPeriods.AnyAsync(p => p.Id == periodId, ct);
        if (!periodExists)
            return NotFound(new { message = "Roster period not found." });

        var job = new SolverJob
        {
            RosterPeriodId = periodId,
            RequestedByAdminId = User.GetNurseId(),
            Status = SolverJobStatus.Queued,
            SummaryMessage = "Queued for OR-Tools CP-SAT solver.",
            CreatedAt = DateTime.UtcNow
        };

        _db.SolverJobs.Add(job);
        await _db.SaveChangesAsync(ct);
        await _queue.EnqueueAsync(job.Id, ct);

        return Accepted(MapJob(job));
    }

    [HttpGet("jobs/{jobId:guid}")]
    public async Task<ActionResult<SolverJobDto>> GetJob(Guid jobId, CancellationToken ct)
    {
        var job = await _db.SolverJobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job is null)
            return NotFound(new { message = "Solver job not found." });

        return Ok(MapJob(job));
    }

    private static SolverJobDto MapJob(SolverJob job)
    {
        var deficits = string.IsNullOrWhiteSpace(job.DeficitReportJson)
            ? []
            : JsonSerializer.Deserialize<List<DeficitItemDto>>(job.DeficitReportJson) ?? [];

        return new SolverJobDto(
            job.Id,
            job.RosterPeriodId,
            job.RequestedByAdminId,
            job.Status.ToString(),
            job.SummaryMessage,
            deficits,
            job.CreatedAt,
            job.StartedAt,
            job.CompletedAt);
    }
}
