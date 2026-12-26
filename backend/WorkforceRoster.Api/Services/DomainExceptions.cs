using WorkforceRoster.Api.DTOs;

namespace WorkforceRoster.Api.Services;

public sealed class DomainValidationException : Exception
{
    public List<ValidationWarningDto> ValidationWarnings { get; }

    public DomainValidationException(string message, List<ValidationWarningDto>? warnings = null)
        : base(message)
    {
        ValidationWarnings = warnings ?? [];
    }
}

public sealed class DomainForbiddenException : Exception
{
    public DomainForbiddenException(string message) : base(message) { }
}

public sealed class DomainNotFoundException : Exception
{
    public DomainNotFoundException(string message) : base(message) { }
}
