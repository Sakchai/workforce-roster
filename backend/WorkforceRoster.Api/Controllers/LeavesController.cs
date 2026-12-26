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
[Route("api/v{version:apiVersion}/leaves")]
[ApiController]
public sealed class LeavesController : ControllerBase
{
    private readonly ILeaveService _leaveService;

    public LeavesController(ILeaveService leaveService)
    {
        _leaveService = leaveService;
    }

    [HttpGet]
    public async Task<ActionResult<List<LeaveRequestDto>>> GetAll(CancellationToken ct)
        => Ok(await _leaveService.GetLeavesAsync(ct));

    [HttpPost]
    public async Task<ActionResult<LeaveRequestDto>> Submit([FromBody] CreateLeaveRequestDto dto, CancellationToken ct)
    {
        var created = await _leaveService.SubmitLeaveAsync(dto, User.GetNurseId(), User.IsAdmin(), ct);
        return Ok(created);
    }

    [Authorize(Policy = "HeadNurseAdmin")]
    [HttpPatch("{leaveId:guid}/review")]
    public async Task<ActionResult<LeaveRequestDto>> Review(
        Guid leaveId,
        [FromBody] ReviewLeaveRequestDto dto,
        CancellationToken ct)
    {
        var updated = await _leaveService.ReviewLeaveAsync(leaveId, dto.Approve, User.GetNurseId(), User.IsAdmin(), ct);
        return Ok(updated);
    }
}
