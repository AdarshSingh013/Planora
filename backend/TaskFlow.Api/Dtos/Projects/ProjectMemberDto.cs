namespace TaskFlow.Api.Dtos.Projects;

public sealed record ProjectMemberDto(
    int UserId,
    string FullName,
    string Email,
    string Role,
    bool IsManager,
    DateTime JoinedAt);
