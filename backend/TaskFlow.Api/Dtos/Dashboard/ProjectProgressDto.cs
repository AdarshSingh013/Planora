namespace TaskFlow.Api.Dtos.Dashboard;

public sealed record ProjectProgressDto(
    int ProjectId,
    string ProjectName,
    int TotalTasks,
    int CompletedTasks,
    double CompletionPercentage);
