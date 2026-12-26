using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkforceRoster.Api.Authorization;
using WorkforceRoster.Api.DTOs;
using WorkforceRoster.Api.Services;

namespace WorkforceRoster.Api.Controllers;

[ApiVersion("1.0")]
[ApiKey]
[Authorize(Policy = "HeadNurseAdmin")]
[Route("api/v{version:apiVersion}/capacity")]
[ApiController]
public sealed class CapacityController : ControllerBase
{
    private readonly IHeadcountCalculatorService _calculator;

    public CapacityController(IHeadcountCalculatorService calculator)
    {
        _calculator = calculator;
    }

    [HttpGet]
    public async Task<ActionResult<CapacityReportDto>> Calculate(
        [FromQuery] int shiftsPerDay = 3,
        [FromQuery] int workingDaysPerMonth = 20,
        [FromQuery] int daysInMonth = 30,
        [FromQuery] double leaveBufferPercent = 15.0,
        CancellationToken ct = default)
    {
        var report = await _calculator.CalculateAsync(shiftsPerDay, workingDaysPerMonth, daysInMonth, leaveBufferPercent, ct);
        return Ok(report);
    }
}
