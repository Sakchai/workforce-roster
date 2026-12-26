using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkforceRoster.Api.Authorization;
using WorkforceRoster.Api.DTOs;
using WorkforceRoster.Api.Services;

namespace WorkforceRoster.Api.Controllers;

[ApiVersion("1.0")]
[ApiKey]
[Authorize]
[Route("api/v{version:apiVersion}/rosters")]
[ApiController]
public sealed class RostersController : ControllerBase
{
    private readonly IRosterService _rosterService;
    private readonly IRosterExcelExportService _excelExportService;

    public RostersController(IRosterService rosterService, IRosterExcelExportService excelExportService)
    {
        _rosterService = rosterService;
        _excelExportService = excelExportService;
    }

    [HttpGet]
    public async Task<ActionResult<List<RosterPeriodDto>>> GetPeriods(CancellationToken ct)
        => Ok(await _rosterService.GetPeriodsAsync(ct));

    [Authorize(Policy = "HeadNurseAdmin")]
    [HttpPost]
    public async Task<ActionResult<RosterPeriodDto>> CreatePeriod([FromBody] CreateRosterPeriodDto dto, CancellationToken ct)
    {
        var created = await _rosterService.CreatePeriodAsync(dto, ct);
        return CreatedAtAction(nameof(GetMatrix), new { periodId = created.Id, version = "1.0" }, created);
    }

    [Authorize(Policy = "HeadNurseAdmin")]
    [HttpPost("ensure")]
    public async Task<ActionResult<RosterPeriodDto>> EnsurePeriod([FromBody] CreateRosterPeriodDto dto, CancellationToken ct)
        => Ok(await _rosterService.EnsurePeriodAsync(dto.Year, dto.Month, ct));

    [Authorize(Policy = "HeadNurseAdmin")]
    [HttpDelete("{periodId:guid}/assignments")]
    public async Task<ActionResult> ClearAssignments(
        Guid periodId,
        [FromQuery] bool includeLocked = false,
        CancellationToken ct = default)
    {
        var deletedCount = await _rosterService.ClearAssignmentsAsync(periodId, includeLocked, ct);
        return Ok(new { deletedCount });
    }

    [HttpGet("{periodId:guid}")]
    public async Task<ActionResult<RosterMatrixDto>> GetMatrix(Guid periodId, CancellationToken ct)
        => Ok(await _rosterService.GetMatrixAsync(periodId, ct));

    [HttpGet("{periodId:guid}/export")]
    public async Task<IActionResult> ExportExcel(Guid periodId, CancellationToken ct)
    {
        var (content, fileName) = await _excelExportService.ExportPeriodAsync(periodId, ct);
        return File(
            content,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            fileName);
    }

    [Authorize(Policy = "HeadNurseAdmin")]
    [HttpPut("{periodId:guid}/assignments")]
    public async Task<ActionResult<ShiftAssignmentDto?>> UpsertAssignment(
        Guid periodId,
        [FromBody] UpsertAssignmentRequestDto request,
        CancellationToken ct)
    {
        var result = await _rosterService.UpsertAssignmentAsync(
            periodId,
            request,
            User.GetNurseId(),
            User.IsAdmin(),
            ct);

        return result is null ? NoContent() : Ok(result);
    }
}
