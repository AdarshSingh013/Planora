namespace TaskFlow.Api.Dtos.Dashboard;

public sealed record RecentActivityDto(
    int Id,
    int ProjectId,
    string ProjectName,
    int UserId,
    string ActorName,
    string Action,
    string Description,
    DateTime CreatedAt);
