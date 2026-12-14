namespace TaskFlow.Api.Dtos.Auth;

public sealed record UserProfileDto(
    int Id,
    string FullName,
    string Email,
    string Role,
    bool IsActive,
    DateTime CreatedAt);
