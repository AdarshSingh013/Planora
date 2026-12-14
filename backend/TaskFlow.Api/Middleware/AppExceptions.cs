namespace TaskFlow.Api.Middleware;

/// <summary>
/// Base domain exception mapped to RFC 7807 Problem Details by <see cref="GlobalExceptionHandler"/>.
/// </summary>
public abstract class AppException(
    string title,
    string detail,
    int statusCode,
    IDictionary<string, string[]>? errors = null) : Exception(detail)
{
    public string Title { get; } = title;

    public int StatusCode { get; } = statusCode;

    public IDictionary<string, string[]>? Errors { get; } = errors;
}

public sealed class BadRequestException(
    string detail,
    IDictionary<string, string[]>? errors = null,
    string title = "Validation failed")
    : AppException(title, detail, StatusCodes.Status400BadRequest, errors);

public sealed class UnauthorizedException(
    string detail = "Authentication is required.",
    string title = "Unauthorized")
    : AppException(title, detail, StatusCodes.Status401Unauthorized);

public sealed class ForbiddenException(
    string detail = "You do not have permission to perform this action.",
    string title = "Forbidden")
    : AppException(title, detail, StatusCodes.Status403Forbidden);

public sealed class ConflictException(
    string detail,
    string title = "Conflict")
    : AppException(title, detail, StatusCodes.Status409Conflict);

public sealed class NotFoundException(
    string detail,
    string title = "Not found")
    : AppException(title, detail, StatusCodes.Status404NotFound);
