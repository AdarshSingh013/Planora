using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Middleware;

namespace TaskFlow.Api.Services;

/// <summary>
/// Resource-level project access checks returning 404 for invisible resources and 403 for unauthorized mutations.
/// </summary>
public sealed class ProjectAccessService(
    TaskFlowDbContext dbContext,
    ICurrentUser currentUser) : IProjectAccessService
{
    public IQueryable<Project> ApplyVisibleProjectsFilter(IQueryable<Project> query)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var role = currentUser.Role ?? throw new UnauthorizedException();

        return role switch
        {
            UserRole.Admin => query,
            UserRole.ProjectManager => query.Where(p =>
                p.ManagerId == userId || p.Members.Any(m => m.UserId == userId)),
            _ => query.Where(p => p.Members.Any(m => m.UserId == userId))
        };
    }

    public IQueryable<TaskItem> ApplyVisibleTasksFilter(IQueryable<TaskItem> query)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var role = currentUser.Role ?? throw new UnauthorizedException();

        return role switch
        {
            UserRole.Admin => query,
            UserRole.ProjectManager => query.Where(t =>
                t.Project.ManagerId == userId || t.Project.Members.Any(m => m.UserId == userId)),
            _ => query.Where(t => t.Project.Members.Any(m => m.UserId == userId))
        };
    }

    public IQueryable<ActivityLog> ApplyVisibleActivitiesFilter(IQueryable<ActivityLog> query)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var role = currentUser.Role ?? throw new UnauthorizedException();

        return role switch
        {
            UserRole.Admin => query,
            UserRole.ProjectManager => query.Where(a =>
                a.Project.ManagerId == userId || a.Project.Members.Any(m => m.UserId == userId)),
            _ => query.Where(a => a.Project.Members.Any(m => m.UserId == userId))
        };
    }

    public async Task<ProjectAccessInfo> EnsureCanViewProjectAsync(
        int projectId,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var role = currentUser.Role ?? throw new UnauthorizedException();

        if (projectId <= 0)
        {
            throw new NotFoundException($"Project {projectId} was not found.");
        }

        var snapshot = await dbContext.Projects
            .AsNoTracking()
            .Where(p => p.Id == projectId)
            .Select(p => new
            {
                p.Id,
                p.ManagerId,
                IsMember = p.Members.Any(m => m.UserId == userId)
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (snapshot is null)
        {
            throw new NotFoundException($"Project {projectId} was not found.");
        }

        var isAdmin = role == UserRole.Admin;
        var isManagingPm = role == UserRole.ProjectManager && snapshot.ManagerId == userId;
        var canView = isAdmin || isManagingPm || snapshot.IsMember;

        if (!canView)
        {
            throw new NotFoundException($"Project {projectId} was not found.");
        }

        var canManage = isAdmin || isManagingPm;
        return new ProjectAccessInfo(snapshot.Id, snapshot.ManagerId, canManage);
    }

    public async Task<ProjectAccessInfo> EnsureCanManageProjectAsync(
        int projectId,
        CancellationToken cancellationToken = default)
    {
        var access = await EnsureCanViewProjectAsync(projectId, cancellationToken);

        if (!access.CanManage)
        {
            throw new ForbiddenException("Only an Admin or the project's managing Project Manager can perform this action.");
        }

        return access;
    }
}
