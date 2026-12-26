using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace WorkforceRoster.Api.Authorization;

public sealed class ApiKeyFilter : IAuthorizationFilter
{
    public const string ApiKeyHeaderName = "x-functions-key";
    private readonly ApiKeySettings _settings;
    private readonly ILogger<ApiKeyFilter> _logger;

    public ApiKeyFilter(IOptions<ApiKeySettings> settings, ILogger<ApiKeyFilter> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var hasApiKeyAttribute = context.ActionDescriptor.EndpointMetadata
            .OfType<ApiKeyAttribute>()
            .Any();

        if (!hasApiKeyAttribute)
            return;

        if (!context.HttpContext.Request.Headers.TryGetValue(ApiKeyHeaderName, out var receivedValues))
        {
            context.Result = new UnauthorizedObjectResult(new { message = "Missing API key." });
            return;
        }

        var receivedKey = receivedValues.ToString();
        if (string.IsNullOrEmpty(receivedKey))
        {
            context.Result = new UnauthorizedObjectResult(new { message = "Missing API key." });
            return;
        }

        var now = DateTime.UtcNow;
        var receivedBytes = Encoding.UTF8.GetBytes(receivedKey);

        ApiKeyEntry? matchedKey = null;
        foreach (var entry in _settings.Keys)
        {
            if (string.IsNullOrEmpty(entry.Key) || entry.ExpiresAt <= now)
                continue;

            var entryBytes = Encoding.UTF8.GetBytes(entry.Key);
            if (entryBytes.Length == receivedBytes.Length &&
                CryptographicOperations.FixedTimeEquals(entryBytes, receivedBytes))
            {
                matchedKey = entry;
                break;
            }
        }

        if (matchedKey is null)
        {
            _logger.LogWarning("Unauthorized API key access attempt at {Time}.", now);
            context.Result = new UnauthorizedObjectResult(new { message = "Invalid or expired API key." });
            return;
        }

        var daysUntilExpiry = (matchedKey.ExpiresAt - now).TotalDays;
        if (daysUntilExpiry <= 14)
        {
            _logger.LogWarning(
                "API key '{Description}' expires in {Days:F0} day(s) on {ExpiresAt:yyyy-MM-dd}. Schedule rotation.",
                matchedKey.Description,
                daysUntilExpiry,
                matchedKey.ExpiresAt);
        }
    }
}
