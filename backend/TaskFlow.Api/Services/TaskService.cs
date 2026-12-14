using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos.Common;
using TaskFlow.Api.Dtos.Tasks;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Middleware;

namespace TaskFlow.Api.Services;

/// <summary>
/// Implements task management, server-side filtering, assignment validation, and role/resource authorization.
/// </summary>
public sealed class TaskService(
    TaskFlowDbContext dbContext,
    IProjectAccessService projectAccessService,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ILogger<TaskService> logger) : ITaskService
{
    private const int MaxPageSize = 100;

    public async Task<PagedResultDto<TaskSummaryDto>> GetTasksAsync(
        TaskFilterQueryDto filter,
        CancellationToken cancellationToken = default)
    {
        var normalizedPage = Math.Max(1, filter.Page);
        var normalizedPageSize = Math.Clamp(filter.PageSize, 1, MaxPageSize);

        if (filter.DueFrom.HasValue && filter.DueTo.HasValue && filter.DueTo.Value < filter.DueFrom.Value)
        {
            throw new BadRequestException(
                "Invalid due date filter range.",
                new Dictionary<string, string[]>
                {
                    ["dueTo"] = ["Due-to date cannot be earlier than due-from date."]
                });
        }

        var query = projectAccessService.ApplyVisibleTasksFilter(
            dbContext.Tasks.AsNoTracking());

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(t => t.Title.ToLower().Contains(term));
        }

        if (filter.ProjectId.HasValue)
        {
            query = query.Where(t => t.ProjectId == filter.ProjectId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            if (!TryParseStatus(filter.Status, out var statusFilter))
            {
                throw new BadRequestException(
                    "Invalid task status filter.",
                    new Dictionary<string, string[]>
                    {
                        ["status"] = ["Status must be ToDo, InProgress, InReview, or Completed."]
                    });
            }

            query = query.Where(t => t.Status == statusFilter);
        }

        if (!string.IsNullOrWhiteSpace(filter.Priority))
        {
            if (!TryParsePriority(filter.Priority, out var priorityFilter))
            {
                throw new BadRequestException(
                    "Invalid task priority filter.",
                    new Dictionary<string, string[]>
                    {
                        ["priority"] = ["Priority must be Low, Medium, High, or Critical."]
                    });
            }

            query = query.Where(t => t.Priority == priorityFilter);
        }

        if (filter.AssignedTo.HasValue)
        {
            query = query.Where(t => t.AssignedTo == filter.AssignedTo.Value);
        }

        if (filter.DueFrom.HasValue)
        {
            query = query.Where(t => t.DueDate.HasValue && t.DueDate.Value >= filter.DueFrom.Value);
        }

        if (filter.DueTo.HasValue)
        {
            query = query.Where(t => t.DueDate.HasValue && t.DueDate.Value <= filter.DueTo.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var todayUtc = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        var items = await query
            .OrderBy(t => t.Status == TaskItemStatus.Completed)
            .ThenBy(t => t.DueDate == null)
            .ThenBy(t => t.DueDate)
            .ThenByDescending(t => t.UpdatedAt)
            .ThenByDescending(t => t.Id)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(t => new TaskSummaryDto(
                t.Id,
                t.Title,
                t.Description,
                t.ProjectId,
                t.Project.ProjectName,
                t.AssignedTo,
                t.Assignee != null ? t.Assignee.FullName : null,
                t.CreatedBy,
                t.CreatedByUser.FullName,
                t.Priority.ToString(),
                t.Status.ToString(),
                t.DueDate,
                t.DueDate.HasValue && t.DueDate.Value < todayUtc && t.Status != TaskItemStatus.Completed,
                t.CreatedAt,
                t.UpdatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResultDto<TaskSummaryDto>(items, normalizedPage, normalizedPageSize, totalCount);
    }

    public async Task<TaskDetailDto> GetTaskByIdAsync(
        int taskId,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var taskInfo = await LoadTaskAccessSnapshotAsync(taskId, cancellationToken);
        var access = await projectAccessService.EnsureCanViewProjectAsync(taskInfo.ProjectId, cancellationToken);

        return await BuildTaskDetailAsync(taskId, access.CanManage, userId, cancellationToken);
    }

    public async Task<TaskDetailDto> CreateTaskAsync(
        CreateTaskRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var role = currentUser.Role ?? throw new UnauthorizedException();

        if (role != UserRole.Admin && role != UserRole.ProjectManager)
        {
            throw new ForbiddenException("Only Administrators and Project Managers can create tasks.");
        }

        if (!request.ProjectId.HasValue || request.ProjectId.Value <= 0)
        {
            throw new BadRequestException(
                "Validation failed.",
                new Dictionary<string, string[]>
                {
                    ["projectId"] = ["A valid projectId is required."]
                });
        }

        var projectId = request.ProjectId.Value;
        var access = await projectAccessService.EnsureCanManageProjectAsync(projectId, cancellationToken);

        var title = ValidateTitle(request.Title);
        var priority = ParsePriorityOrDefault(request.Priority);

        await ValidateAssigneeAsync(projectId, request.AssignedTo, cancellationToken);

        var now = timeProvider.GetUtcNow().UtcDateTime;

        var task = new TaskItem
        {
            Title = title,
            Description = (request.Description ?? string.Empty).Trim(),
            ProjectId = projectId,
            AssignedTo = request.AssignedTo,
            CreatedBy = userId,
            Priority = priority,
            Status = TaskItemStatus.ToDo,
            DueDate = request.DueDate,
            CreatedAt = now,
            UpdatedAt = now
        };

        dbContext.Tasks.Add(task);
        dbContext.ActivityLogs.Add(ActivityLog.Create(
            projectId,
            userId,
            "TaskCreated",
            $"Created task \"{title}\".",
            now));

        if (task.AssignedTo.HasValue)
        {
            var actorName = await TaskNotificationHelper.GetActorDisplayNameAsync(dbContext, userId, cancellationToken);
            await TaskNotificationHelper.EnqueueAssignmentNotificationAsync(
                dbContext,
                userId,
                actorName,
                task,
                now,
                cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "UserId {UserId} created TaskId {TaskId} in ProjectId {ProjectId}.",
            userId,
            task.Id,
            projectId);

        return await BuildTaskDetailAsync(task.Id, access.CanManage, userId, cancellationToken);
    }

    public async Task<TaskDetailDto> UpdateTaskAsync(
        int taskId,
        UpdateTaskRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var task = await dbContext.Tasks
            .FirstOrDefaultAsync(t => t.Id == taskId, cancellationToken)
            ?? throw new NotFoundException($"Task {taskId} was not found.");

        var access = await projectAccessService.EnsureCanManageProjectAsync(task.ProjectId, cancellationToken);

        var title = ValidateTitle(request.Title);

        if (!TryParsePriority(request.Priority, out var priority))
        {
            throw new BadRequestException(
                "Invalid task priority.",
                new Dictionary<string, string[]>
                {
                    ["priority"] = ["Priority must be Low, Medium, High, or Critical."]
                });
        }

        var status = task.Status;
        if (!string.IsNullOrWhiteSpace(request.Status) && !TryParseStatus(request.Status, out status))
        {
            throw new BadRequestException(
                "Invalid task status.",
                new Dictionary<string, string[]>
                {
                    ["status"] = ["Status must be ToDo, InProgress, InReview, or Completed."]
                });
        }

        await ValidateAssigneeAsync(task.ProjectId, request.AssignedTo, cancellationToken);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var previousAssignee = task.AssignedTo;
        var previousStatus = task.Status;

        task.Title = title;
        task.Description = (request.Description ?? string.Empty).Trim();
        task.AssignedTo = request.AssignedTo;
        task.Priority = priority;
        task.Status = status;
        task.DueDate = request.DueDate;
        task.UpdatedAt = now;

        dbContext.ActivityLogs.Add(ActivityLog.Create(
            task.ProjectId,
            userId,
            "TaskUpdated",
            $"Updated task \"{title}\".",
            now));

        var assigneeChanged = previousAssignee != request.AssignedTo;
        var statusChanged = previousStatus != status;
        if (assigneeChanged || statusChanged)
        {
            var actorName = await TaskNotificationHelper.GetActorDisplayNameAsync(dbContext, userId, cancellationToken);
            int? newlyNotifiedAssigneeId = null;

            if (assigneeChanged && request.AssignedTo.HasValue)
            {
                await TaskNotificationHelper.EnqueueAssignmentNotificationAsync(
                    dbContext,
                    userId,
                    actorName,
                    task,
                    now,
                    cancellationToken);
                newlyNotifiedAssigneeId = request.AssignedTo.Value;
            }

            if (statusChanged)
            {
                await TaskNotificationHelper.EnqueueStatusChangeNotificationsAsync(
                    dbContext,
                    userId,
                    actorName,
                    task,
                    status,
                    now,
                    excludeUserId: newlyNotifiedAssigneeId,
                    cancellationToken);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "UserId {UserId} updated TaskId {TaskId}.",
            userId,
            taskId);

        return await BuildTaskDetailAsync(task.Id, access.CanManage, userId, cancellationToken);
    }

    public async Task<TaskDetailDto> UpdateTaskStatusAsync(
        int taskId,
        UpdateTaskStatusRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var task = await dbContext.Tasks
            .FirstOrDefaultAsync(t => t.Id == taskId, cancellationToken)
            ?? throw new NotFoundException($"Task {taskId} was not found.");

        var access = await projectAccessService.EnsureCanViewProjectAsync(task.ProjectId, cancellationToken);

        if (!access.CanManage && task.AssignedTo != userId)
        {
            throw new ForbiddenException("You can only update the status of tasks assigned to you.");
        }

        if (!TryParseStatus(request.Status, out var newStatus))
        {
            throw new BadRequestException(
                "Invalid task status.",
                new Dictionary<string, string[]>
                {
                    ["status"] = ["Status must be ToDo, InProgress, InReview, or Completed."]
                });
        }

        var previousStatus = task.Status;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        task.Status = newStatus;
        task.UpdatedAt = now;

        if (previousStatus != newStatus)
        {
            dbContext.ActivityLogs.Add(ActivityLog.Create(
                task.ProjectId,
                userId,
                "TaskStatusChanged",
                $"Moved task \"{task.Title}\" from {FormatStatusLabel(previousStatus)} to {FormatStatusLabel(newStatus)}.",
                now));

            var actorName = await TaskNotificationHelper.GetActorDisplayNameAsync(dbContext, userId, cancellationToken);
            await TaskNotificationHelper.EnqueueStatusChangeNotificationsAsync(
                dbContext,
                userId,
                actorName,
                task,
                newStatus,
                now,
                cancellationToken: cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "UserId {UserId} changed TaskId {TaskId} status to {Status}.",
            userId,
            taskId,
            newStatus);

        return await BuildTaskDetailAsync(task.Id, access.CanManage, userId, cancellationToken);
    }

    public async Task<TaskDetailDto> AssignTaskAsync(
        int taskId,
        AssignTaskRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var task = await dbContext.Tasks
            .FirstOrDefaultAsync(t => t.Id == taskId, cancellationToken)
            ?? throw new NotFoundException($"Task {taskId} was not found.");

        var access = await projectAccessService.EnsureCanManageProjectAsync(task.ProjectId, cancellationToken);

        await ValidateAssigneeAsync(task.ProjectId, request.AssignedTo, cancellationToken);

        var previousAssignee = task.AssignedTo;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        task.AssignedTo = request.AssignedTo;
        task.UpdatedAt = now;

        if (previousAssignee != request.AssignedTo)
        {
            string description;
            if (request.AssignedTo.HasValue)
            {
                var assigneeName = await dbContext.Users
                    .AsNoTracking()
                    .Where(u => u.Id == request.AssignedTo.Value)
                    .Select(u => u.FullName)
                    .FirstOrDefaultAsync(cancellationToken) ?? $"User #{request.AssignedTo.Value}";
                description = $"Assigned task \"{task.Title}\" to {assigneeName}.";
            }
            else
            {
                description = $"Unassigned task \"{task.Title}\".";
            }

            dbContext.ActivityLogs.Add(ActivityLog.Create(
                task.ProjectId,
                userId,
                "TaskAssigned",
                description,
                now));

            if (request.AssignedTo.HasValue)
            {
                var actorName = await TaskNotificationHelper.GetActorDisplayNameAsync(dbContext, userId, cancellationToken);
                await TaskNotificationHelper.EnqueueAssignmentNotificationAsync(
                    dbContext,
                    userId,
                    actorName,
                    task,
                    now,
                    cancellationToken);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "UserId {UserId} assigned TaskId {TaskId} to AssigneeId {AssigneeId}.",
            userId,
            taskId,
            request.AssignedTo);

        return await BuildTaskDetailAsync(task.Id, access.CanManage, userId, cancellationToken);
    }

    public async Task DeleteTaskAsync(int taskId, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var task = await dbContext.Tasks
            .FirstOrDefaultAsync(t => t.Id == taskId, cancellationToken)
            ?? throw new NotFoundException($"Task {taskId} was not found.");

        await projectAccessService.EnsureCanManageProjectAsync(task.ProjectId, cancellationToken);

        dbContext.Tasks.Remove(task);
        dbContext.ActivityLogs.Add(ActivityLog.Create(
            task.ProjectId,
            userId,
            "TaskDeleted",
            $"Deleted task \"{task.Title}\".",
            timeProvider.GetUtcNow().UtcDateTime));

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "UserId {UserId} deleted TaskId {TaskId}.",
            userId,
            taskId);
    }

    private async Task<(int Id, int ProjectId)> LoadTaskAccessSnapshotAsync(
        int taskId,
        CancellationToken cancellationToken)
    {
        if (taskId <= 0)
        {
            throw new NotFoundException($"Task {taskId} was not found.");
        }

        var snapshot = await dbContext.Tasks
            .AsNoTracking()
            .Where(t => t.Id == taskId)
            .Select(t => new { t.Id, t.ProjectId })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Task {taskId} was not found.");

        return (snapshot.Id, snapshot.ProjectId);
    }

    private async Task<TaskDetailDto> BuildTaskDetailAsync(
        int taskId,
        bool canManage,
        int currentUserId,
        CancellationToken cancellationToken)
    {
        var todayUtc = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        var detail = await dbContext.Tasks
            .AsNoTracking()
            .Where(t => t.Id == taskId)
            .Select(t => new TaskDetailDto(
                t.Id,
                t.Title,
                t.Description,
                t.ProjectId,
                t.Project.ProjectName,
                t.AssignedTo,
                t.Assignee != null ? t.Assignee.FullName : null,
                t.CreatedBy,
                t.CreatedByUser.FullName,
                t.Priority.ToString(),
                t.Status.ToString(),
                t.DueDate,
                t.DueDate.HasValue && t.DueDate.Value < todayUtc && t.Status != TaskItemStatus.Completed,
                t.CreatedAt,
                t.UpdatedAt,
                canManage,
                canManage || t.AssignedTo == currentUserId))
            .FirstOrDefaultAsync(cancellationToken);

        return detail ?? throw new NotFoundException($"Task {taskId} was not found.");
    }

    private async Task ValidateAssigneeAsync(
        int projectId,
        int? assignedTo,
        CancellationToken cancellationToken)
    {
        if (!assignedTo.HasValue)
        {
            return;
        }

        if (assignedTo.Value <= 0)
        {
            throw new BadRequestException(
                "Invalid task assignee.",
                new Dictionary<string, string[]>
                {
                    ["assignedTo"] = ["Selected assignee is invalid."]
                });
        }

        var user = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == assignedTo.Value)
            .Select(u => new { u.Id, u.IsActive })
            .FirstOrDefaultAsync(cancellationToken);

        if (user is null)
        {
            throw new BadRequestException(
                "Selected assignee does not exist.",
                new Dictionary<string, string[]>
                {
                    ["assignedTo"] = ["Selected assignee was not found."]
                });
        }

        if (!user.IsActive)
        {
            throw new BadRequestException(
                "Inactive users cannot be assigned tasks.",
                new Dictionary<string, string[]>
                {
                    ["assignedTo"] = ["Only active project members can be assigned tasks."]
                });
        }

        var isMember = await dbContext.ProjectMembers
            .AsNoTracking()
            .AnyAsync(pm => pm.ProjectId == projectId && pm.UserId == assignedTo.Value, cancellationToken);

        if (!isMember)
        {
            throw new BadRequestException(
                "Assignee must be a member of the task's project.",
                new Dictionary<string, string[]>
                {
                    ["assignedTo"] = ["Selected user is not a member of this project."]
                });
        }
    }

    private static string ValidateTitle(string rawTitle)
    {
        var title = rawTitle.Trim();
        if (title.Length < 2)
        {
            throw new BadRequestException(
                "Validation failed.",
                new Dictionary<string, string[]>
                {
                    ["title"] = ["Task title must be at least 2 characters."]
                });
        }

        return title;
    }

    private static TaskPriority ParsePriorityOrDefault(string? rawPriority)
    {
        if (string.IsNullOrWhiteSpace(rawPriority))
        {
            return TaskPriority.Medium;
        }

        if (!TryParsePriority(rawPriority, out var priority))
        {
            throw new BadRequestException(
                "Invalid task priority.",
                new Dictionary<string, string[]>
                {
                    ["priority"] = ["Priority must be Low, Medium, High, or Critical."]
                });
        }

        return priority;
    }

    private static bool TryParsePriority(string? rawPriority, out TaskPriority priority)
    {
        if (!string.IsNullOrWhiteSpace(rawPriority) &&
            !int.TryParse(rawPriority, out _) &&
            Enum.TryParse(rawPriority.Trim(), ignoreCase: true, out priority) &&
            Enum.IsDefined(priority))
        {
            return true;
        }

        priority = default;
        return false;
    }

    private static bool TryParseStatus(string? rawStatus, out TaskItemStatus status)
    {
        if (!string.IsNullOrWhiteSpace(rawStatus))
        {
            var normalized = rawStatus.Replace(" ", string.Empty, StringComparison.Ordinal).Trim();
            if (!int.TryParse(normalized, out _) &&
                Enum.TryParse(normalized, ignoreCase: true, out status) &&
                Enum.IsDefined(status))
            {
                return true;
            }
        }

        status = default;
        return false;
    }

    private static string FormatStatusLabel(TaskItemStatus status) => status switch
    {
        TaskItemStatus.ToDo => "To Do",
        TaskItemStatus.InProgress => "In Progress",
        TaskItemStatus.InReview => "In Review",
        TaskItemStatus.Completed => "Completed",
        _ => status.ToString()
    };
}
