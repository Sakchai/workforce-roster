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
[Route("api/v{version:apiVersion}/swaps")]
[ApiController]
public sealed class SwapsController : ControllerBase
{
    private readonly IShiftSwapService _swapService;

    public SwapsController(IShiftSwapService swapService)
    {
        _swapService = swapService;
    }

    [HttpGet]
    public async Task<ActionResult<List<ShiftSwapRequestDto>>> GetAll([FromQuery] Guid? periodId, CancellationToken ct)
        => Ok(await _swapService.GetSwapsAsync(periodId, ct));

    [HttpPost]
    public async Task<ActionResult<ShiftSwapRequestDto>> Execute(
        [FromBody] ExecuteSwapRequestDto request,
        CancellationToken ct)
    {
        var result = await _swapService.ExecuteSwapAsync(request, User.GetNurseId(), User.IsAdmin(), ct);
        return Ok(result);
    }
}
