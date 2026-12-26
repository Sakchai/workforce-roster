using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using WorkforceRoster.Api.Domain.Entities;
using WorkforceRoster.Api.Domain.Enums;

namespace WorkforceRoster.Api.Authorization;

public interface IJwtTokenService
{
    (string Token, DateTime ExpiresAt) GenerateToken(Nurse nurse);
}

public sealed class JwtTokenService : IJwtTokenService
{
    private readonly JwtSettings _settings;

    public JwtTokenService(IOptions<JwtSettings> settings)
    {
        _settings = settings.Value;
    }

    public (string Token, DateTime ExpiresAt) GenerateToken(Nurse nurse)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expiresAt = DateTime.UtcNow.AddMinutes(_settings.ExpirationMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, nurse.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, nurse.Email),
            new(JwtRegisteredClaimNames.Name, nurse.FullName),
            new(ClaimTypes.NameIdentifier, nurse.Id.ToString()),
            new(ClaimTypes.Name, nurse.FullName),
            new(ClaimTypes.Role, nurse.Role.ToString()),
            new("employee_code", nurse.EmployeeCode),
            new("is_admin", nurse.IsAdmin ? "true" : "false"),
        };

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}

public static class CurrentUserExtensions
{
    public static Guid GetNurseId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue(JwtRegisteredClaimNames.Sub);

        return Guid.TryParse(raw, out var id)
            ? id
            : throw new UnauthorizedAccessException("Missing or invalid nurse identity claim.");
    }

    public static bool IsAdmin(this ClaimsPrincipal user)
        => string.Equals(user.FindFirstValue("is_admin"), "true", StringComparison.OrdinalIgnoreCase);

    public static NurseRole GetNurseRole(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.Role);
        return Enum.TryParse<NurseRole>(raw, ignoreCase: true, out var role)
            ? role
            : throw new UnauthorizedAccessException("Missing or invalid nurse role claim.");
    }
}
