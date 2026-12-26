using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkforceRoster.Api.Authorization;
using WorkforceRoster.Api.Domain.Enums;
using WorkforceRoster.Api.DTOs;
using WorkforceRoster.Api.Services;

namespace WorkforceRoster.Api.Controllers;

[ApiVersion("1.0")]
[ApiKey]
[Authorize]
[Route("api/v{version:apiVersion}/nurses")]
[ApiController]
public sealed class NursesController : ControllerBase
{
    private readonly INurseService _nurseService;

    public NursesController(INurseService nurseService)
    {
        _nurseService = nurseService;
    }

    [HttpGet]
    public async Task<ActionResult<List<NurseDto>>> GetAll(CancellationToken ct)
        => Ok(await _nurseService.GetAllActiveAsync(ct));

    [HttpGet("departments")]
    public async Task<ActionResult<List<string>>> GetDepartments(CancellationToken ct)
        => Ok(await _nurseService.GetDepartmentsAsync(ct));

    [HttpGet("search")]
    public async Task<ActionResult<PagedResultDto<NurseDto>>> Search(
        [FromQuery] string? keyword = null,
        [FromQuery] string? department = null,
        [FromQuery] NurseRole? role = null,
        [FromQuery] ExperienceTier? experienceTier = null,
        [FromQuery] bool includeInactive = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? sortBy = "employeeCode",
        [FromQuery] string? sortDir = "asc",
        CancellationToken ct = default)
    {
        var result = await _nurseService.SearchPagedAsync(
            keyword, department, role, experienceTier, includeInactive, page, pageSize, sortBy, sortDir, ct);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<NurseDto>> GetById(Guid id, CancellationToken ct)
        => Ok(await _nurseService.GetByIdAsync(id, ct));

    [Authorize(Policy = "HeadNurseAdmin")]
    [HttpPost]
    public async Task<ActionResult<NurseDto>> Create([FromBody] CreateNurseRequestDto dto, CancellationToken ct)
    {
        var created = await _nurseService.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id, version = "1.0" }, created);
    }

    [Authorize(Policy = "HeadNurseAdmin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<NurseDto>> Update(Guid id, [FromBody] UpdateNurseRequestDto dto, CancellationToken ct)
        => Ok(await _nurseService.UpdateAsync(id, dto, ct));

    [Authorize(Policy = "HeadNurseAdmin")]
    [HttpDelete("{id:guid}")]
    public async Task<ActionResult> Delete(Guid id, CancellationToken ct)
    {
        var (softDeleted, message) = await _nurseService.DeleteAsync(id, ct);
        return Ok(new { softDeleted, message });
    }
}
