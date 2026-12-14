using TaskFlow.Api.Dtos.Dashboard;

namespace TaskFlow.Api.Services;

/// <summary>
/// Provides role-filtered workspace metrics, project completion progress, task analytics, and recent activity.
/// </summary>
public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProjectProgressDto>> GetProjectProgressAsync(CancellationToken cancellationToken = default);

    Task<TaskStatisticsDto> GetTaskStatisticsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RecentActivityDto>> GetRecentActivityAsync(int limit = 10, CancellationToken cancellationToken = default);
}
