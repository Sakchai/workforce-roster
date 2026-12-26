using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkforceRoster.Api.Authorization;
using WorkforceRoster.Api.Data;
using WorkforceRoster.Api.Domain.Entities;
using WorkforceRoster.Api.DTOs;

namespace WorkforceRoster.Api.Controllers;

[ApiVersion("1.0")]
[ApiKey]
[Route("api/v{version:apiVersion}/auth")]
[ApiController]
public sealed class AuthController : ControllerBase
{
    private readonly NspDbContext _db;
    private readonly IJwtTokenService _jwt;

    public AuthController(NspDbContext db, IJwtTokenService jwt)
    {
        _db = db;
        _jwt = jwt;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponseDto>> Login([FromBody] LoginRequestDto request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(new { message = "Email and password are required." });

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var nurse = await _db.Nurses
            .AsNoTracking()
            .FirstOrDefaultAsync(n => n.Email.ToLower() == normalizedEmail && n.IsActive, ct);

        if (nurse is null)
            return Unauthorized(new { message = "Invalid email or password." });

        var hasher = new PasswordHasher<Nurse>();
        var result = hasher.VerifyHashedPassword(nurse, nurse.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed)
            return Unauthorized(new { message = "Invalid email or password." });

        var (token, expiresAt) = _jwt.GenerateToken(nurse);
        var userDto = new AuthUserDto(nurse.Id, nurse.EmployeeCode, nurse.FullName, nurse.Email, nurse.Role.ToString(), nurse.IsAdmin);

        return Ok(new LoginResponseDto(token, expiresAt, userDto));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<AuthUserDto>> Me(CancellationToken ct)
    {
        var nurseId = User.GetNurseId();
        var nurse = await _db.Nurses
            .AsNoTracking()
            .FirstOrDefaultAsync(n => n.Id == nurseId && n.IsActive, ct);

        if (nurse is null)
            return Unauthorized(new { message = "User not found or inactive." });

        return Ok(new AuthUserDto(nurse.Id, nurse.EmployeeCode, nurse.FullName, nurse.Email, nurse.Role.ToString(), nurse.IsAdmin));
    }
}
