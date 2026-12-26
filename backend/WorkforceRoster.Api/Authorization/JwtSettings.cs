namespace WorkforceRoster.Api.Authorization;

public sealed class JwtSettings
{
    public const string SectionName = "JwtSettings";
    public string SecretKey { get; init; } = string.Empty;
    public string Issuer { get; init; } = "WorkforceRoster.Api";
    public string Audience { get; init; } = "WorkforceRoster.Web";
    public int ExpirationMinutes { get; init; } = 480;
}
