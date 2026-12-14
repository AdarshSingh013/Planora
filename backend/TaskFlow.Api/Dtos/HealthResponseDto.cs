namespace TaskFlow.Api.Dtos;

/// <summary>
/// Response payload for the API health check endpoint.
/// </summary>
public sealed record HealthResponseDto(
    string ApiStatus,
    string DatabaseStatus,
    string Environment,
    DateTime TimestampUtc);
