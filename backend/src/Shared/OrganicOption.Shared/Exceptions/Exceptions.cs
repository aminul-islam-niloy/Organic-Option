using FluentValidation.Results;

namespace OrganicOption.Shared.Exceptions;

/// <summary>A business rule was violated (HTTP 400).</summary>
public class BadRequestException : Exception
{
    public BadRequestException(string message) : base(message) { }
}

/// <summary>The entity does not exist or is not visible to the caller (HTTP 404).</summary>
public class NotFoundException : Exception
{
    public NotFoundException(string message) : base(message) { }
    public NotFoundException(string name, object key) : base($"{name} ({key}) was not found.") { }
}

/// <summary>The state changed concurrently, e.g. stock changed or an offer was already taken (HTTP 409).</summary>
public class ConflictException : Exception
{
    public ConflictException(string message) : base(message) { }
}

/// <summary>Authenticated but not allowed to perform the action (HTTP 403).</summary>
public class ForbiddenException : Exception
{
    public ForbiddenException(string message) : base(message) { }
}

/// <summary>Not authenticated or invalid credentials (HTTP 401).</summary>
public class UnAuthorizedException : Exception
{
    public UnAuthorizedException(string message) : base(message) { }
}

/// <summary>An external service (Keycloak, payment gateway) is not configured or not reachable (HTTP 503).</summary>
public class ServiceUnavailableException : Exception
{
    public ServiceUnavailableException(string message) : base(message) { }
}

/// <summary>FluentValidation failures grouped by property (HTTP 422).</summary>
public class ValidationException : Exception
{
    public ValidationException() : base("One or more validation failures have occurred.")
    {
        Failures = new Dictionary<string, string[]>();
    }

    public ValidationException(string propertyName, string message) : this()
    {
        Failures.Add(propertyName, new[] { message });
    }

    public ValidationException(IEnumerable<ValidationFailure> failures) : this()
    {
        foreach (var group in failures.GroupBy(f => f.PropertyName))
            Failures.Add(group.Key, group.Select(f => f.ErrorMessage).ToArray());
    }

    public IDictionary<string, string[]> Failures { get; }
}
