using TaskFlow.Api.Entities;

namespace TaskFlow.Api.Services;

public sealed record ProjectAccessInfo(int ProjectId, int ManagerId, bool CanManage);

/// <summary>
/// Enforces resource-level project visibility and management permissions.
/// </summary>
public interface IProjectAccessService
{
    IQueryable<Project> ApplyVisibleProjectsFilter(IQueryable<Project> query);

    IQueryable<TaskItem> ApplyVisibleTasksFilter(IQueryable<TaskItem> query);

    IQueryable<ActivityLog> ApplyVisibleActivitiesFilter(IQueryable<ActivityLog> query);

    Task<ProjectAccessInfo> EnsureCanViewProjectAsync(int projectId, CancellationToken cancellationToken = default);

    Task<ProjectAccessInfo> EnsureCanManageProjectAsync(int projectId, CancellationToken cancellationToken = default);
}
