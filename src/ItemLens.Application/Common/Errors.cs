namespace ItemLens.Application.Common;

/// <summary>Base type for expected business errors. The API maps each subtype to an HTTP status.</summary>
public abstract class AppException(string message) : Exception(message);

/// <summary>404: the requested resource does not exist.</summary>
public sealed class NotFoundException(string message) : AppException(message);

/// <summary>400: the request is malformed or breaks a validation rule.</summary>
public sealed class ValidationException(string message) : AppException(message);

/// <summary>409: the request is valid but conflicts with the current state (for example, the time limit has passed).</summary>
public sealed class ConflictException(string message) : AppException(message);

/// <summary>Abstraction over the system clock so time-limit rules can be unit tested.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
