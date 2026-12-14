namespace TaskFlow.Api.Dtos.Dashboard;

public sealed record DashboardSummaryDto(
    int TotalProjects,
    int ActiveProjects,
    int TotalTasks,
    int CompletedTasks,
    int PendingTasks,
    int OverdueTasks);
