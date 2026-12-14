using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos.Dashboard;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Middleware;

namespace TaskFlow.Api.Services;

/// <summary>
/// Computes role-scoped dashboard metrics, analytics distributions, project progress, and activity feeds via SQL aggregations.
/// </summary>
public sealed class DashboardService(
    TaskFlowDbContext dbContext,
    IProjectAccessService projectAccessService,
    TimeProvider timeProvider) : IDashboardService
{
    public const int DefaultRecentActivityLimit = 10;
    public const int MaxRecentActivityLimit = 50;

    private static readonly (TaskItemStatus Status, string Label)[] CanonicalStatuses =
    [
        (TaskItemStatus.ToDo, "To Do"),
        (TaskItemStatus.InProgress, "In Progress"),
        (TaskItemStatus.InReview, "In Review"),
        (TaskItemStatus.Completed, "Completed")
    ];

    private static readonly TaskPriority[] CanonicalPriorities =
    [
        TaskPriority.Low,
        TaskPriority.Medium,
        TaskPriority.High,
        TaskPriority.Critical
    ];

    public async Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var todayUtc = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        var projectCounts = await projectAccessService
            .ApplyVisibleProjectsFilter(dbContext.Projects.AsNoTracking())
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalProjects = g.Count(),
                ActiveProjects = g.Sum(p => p.Status == ProjectStatus.Active ? 1 : 0)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var taskCounts = await projectAccessService
            .ApplyVisibleTasksFilter(dbContext.Tasks.AsNoTracking())
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalTasks = g.Count(),
                CompletedTasks = g.Sum(t => t.Status == TaskItemStatus.Completed ? 1 : 0),
                PendingTasks = g.Sum(t => t.Status != TaskItemStatus.Completed ? 1 : 0),
                OverdueTasks = g.Sum(t =>
                    t.DueDate.HasValue &&
                    t.DueDate.Value < todayUtc &&
                    t.Status != TaskItemStatus.Completed
                        ? 1
                        : 0)
            })
            .FirstOrDefaultAsync(cancellationToken);

        return new DashboardSummaryDto(
            projectCounts?.TotalProjects ?? 0,
            projectCounts?.ActiveProjects ?? 0,
            taskCounts?.TotalTasks ?? 0,
            taskCounts?.CompletedTasks ?? 0,
            taskCounts?.PendingTasks ?? 0,
            taskCounts?.OverdueTasks ?? 0);
    }

    public async Task<IReadOnlyList<ProjectProgressDto>> GetProjectProgressAsync(
        CancellationToken cancellationToken = default)
    {
        var projectRows = await projectAccessService
            .ApplyVisibleProjectsFilter(dbContext.Projects.AsNoTracking())
            .OrderBy(p => p.ProjectName)
            .Select(p => new
            {
                p.Id,
                p.ProjectName,
                TotalTasks = p.Tasks.Count(),
                CompletedTasks = p.Tasks.Count(t => t.Status == TaskItemStatus.Completed)
            })
            .ToListAsync(cancellationToken);

        return projectRows
            .Select(row => new ProjectProgressDto(
                row.Id,
                row.ProjectName,
                row.TotalTasks,
                row.CompletedTasks,
                row.TotalTasks == 0
                    ? 0.0
                    : Math.Round((double)row.CompletedTasks * 100.0 / row.TotalTasks, 1, MidpointRounding.AwayFromZero)))
            .ToList();
    }

    public async Task<TaskStatisticsDto> GetTaskStatisticsAsync(CancellationToken cancellationToken = default)
    {
        var visibleTasks = projectAccessService.ApplyVisibleTasksFilter(dbContext.Tasks.AsNoTracking());

        var statusRows = await visibleTasks
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var priorityRows = await visibleTasks
            .GroupBy(t => t.Priority)
            .Select(g => new { Priority = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var statusLookup = statusRows.ToDictionary(x => x.Status, x => x.Count);
        var priorityLookup = priorityRows.ToDictionary(x => x.Priority, x => x.Count);

        var byStatus = CanonicalStatuses
            .Select(s => new TaskStatisticBucketDto(
                s.Status.ToString(),
                s.Label,
                statusLookup.GetValueOrDefault(s.Status)))
            .ToList();

        var byPriority = CanonicalPriorities
            .Select(p => new TaskStatisticBucketDto(
                p.ToString(),
                p.ToString(),
                priorityLookup.GetValueOrDefault(p)))
            .ToList();

        return new TaskStatisticsDto(byStatus, byPriority);
    }

    public async Task<IReadOnlyList<RecentActivityDto>> GetRecentActivityAsync(
        int limit = DefaultRecentActivityLimit,
        CancellationToken cancellationToken = default)
    {
        if (limit < 1)
        {
            throw new BadRequestException(
                "Invalid recent activity limit.",
                new Dictionary<string, string[]>
                {
                    ["limit"] = ["Limit must be at least 1."]
                });
        }

        var boundedLimit = Math.Min(limit, MaxRecentActivityLimit);

        return await projectAccessService
            .ApplyVisibleActivitiesFilter(dbContext.ActivityLogs.AsNoTracking())
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Take(boundedLimit)
            .Select(a => new RecentActivityDto(
                a.Id,
                a.ProjectId,
                a.Project.ProjectName,
                a.UserId,
                a.Actor.FullName,
                a.Action,
                a.Description,
                a.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}
