using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos.Common;
using TaskFlow.Api.Dtos.Projects;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Middleware;

namespace TaskFlow.Api.Services;

/// <summary>
/// Implements project lifecycle operations, date/manager rules, and membership management.
/// </summary>
public sealed class ProjectService(
    TaskFlowDbContext dbContext,
    IProjectAccessService projectAccessService,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ILogger<ProjectService> logger) : IProjectService
{
    private const int MaxPageSize = 100;

    public async Task<PagedResultDto<ProjectSummaryDto>> GetProjectsAsync(
        string? search,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = projectAccessService.ApplyVisibleProjectsFilter(
            dbContext.Projects.AsNoTracking());

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.ProjectName.ToLower().Contains(term) ||
                p.Description.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!TryParseStatus(status, out var parsedStatus))
            {
                throw new BadRequestException(
                    "Invalid project status filter.",
                    new Dictionary<string, string[]>
                    {
                        ["status"] = ["Status must be Planning, Active, Completed, or OnHold."]
                    });
            }

            query = query.Where(p => p.Status == parsedStatus);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(p => new ProjectSummaryDto(
                p.Id,
                p.ProjectName,
                p.Description,
                p.StartDate,
                p.EndDate,
                p.Status.ToString(),
                p.ManagerId,
                p.Manager.FullName,
                p.CreatedBy,
                p.CreatedAt,
                p.Members.Count))
            .ToListAsync(cancellationToken);

        return new PagedResultDto<ProjectSummaryDto>(items, normalizedPage, normalizedPageSize, totalCount);
    }

    public async Task<ProjectDetailDto> GetProjectByIdAsync(
        int projectId,
        CancellationToken cancellationToken = default)
    {
        var access = await projectAccessService.EnsureCanViewProjectAsync(projectId, cancellationToken);

        var project = await dbContext.Projects
            .AsNoTracking()
            .Where(p => p.Id == projectId)
            .Select(p => new
            {
                p.Id,
                p.ProjectName,
                p.Description,
                p.StartDate,
                p.EndDate,
                Status = p.Status.ToString(),
                p.ManagerId,
                ManagerName = p.Manager.FullName,
                p.CreatedBy,
                p.CreatedAt
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Project {projectId} was not found.");

        var members = await GetMembersCoreAsync(projectId, project.ManagerId, cancellationToken);

        return new ProjectDetailDto(
            project.Id,
            project.ProjectName,
            project.Description,
            project.StartDate,
            project.EndDate,
            project.Status,
            project.ManagerId,
            project.ManagerName,
            project.CreatedBy,
            project.CreatedAt,
            access.CanManage,
            members);
    }

    public async Task<ProjectDetailDto> CreateProjectAsync(
        CreateProjectRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var role = currentUser.Role ?? throw new UnauthorizedException();

        if (role != UserRole.Admin && role != UserRole.ProjectManager)
        {
            throw new ForbiddenException("Only Administrators and Project Managers can create projects.");
        }

        var (projectName, description, startDate, endDate, status) = ValidateProjectInputs(
            request.ProjectName,
            request.Description,
            request.StartDate,
            request.EndDate,
            request.Status,
            allowDefaultStatus: true);

        int managerId;
        if (role == UserRole.Admin)
        {
            managerId = request.ManagerId ?? userId;
            await EnsureValidManagerAsync(managerId, cancellationToken);
        }
        else
        {
            if (request.ManagerId.HasValue && request.ManagerId.Value != userId)
            {
                throw new ForbiddenException("Project Managers cannot assign another user as project manager.");
            }

            managerId = userId;
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;

        var project = new Project
        {
            ProjectName = projectName,
            Description = description,
            StartDate = startDate,
            EndDate = endDate,
            Status = status,
            ManagerId = managerId,
            CreatedBy = userId,
            CreatedAt = now
        };

        project.Members.Add(new ProjectMember
        {
            UserId = managerId,
            JoinedAt = now
        });

        project.ActivityLogs.Add(ActivityLog.Create(
            project.Id,
            userId,
            "ProjectCreated",
            $"Created project \"{projectName}\".",
            now));

        dbContext.Projects.Add(project);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "UserId {UserId} created ProjectId {ProjectId} managed by UserId {ManagerId}.",
            userId,
            project.Id,
            managerId);

        return await GetProjectByIdAsync(project.Id, cancellationToken);
    }

    public async Task<ProjectDetailDto> UpdateProjectAsync(
        int projectId,
        UpdateProjectRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException();
        await projectAccessService.EnsureCanManageProjectAsync(projectId, cancellationToken);

        var (projectName, description, startDate, endDate, status) = ValidateProjectInputs(
            request.ProjectName,
            request.Description,
            request.StartDate,
            request.EndDate,
            request.Status,
            allowDefaultStatus: false);

        var project = await dbContext.Projects
            .Include(p => p.Members)
            .FirstOrDefaultAsync(p => p.Id == projectId, cancellationToken)
            ?? throw new NotFoundException($"Project {projectId} was not found.");

        var managerChanged = false;
        if (request.ManagerId.HasValue && request.ManagerId.Value != project.ManagerId)
        {
            if (currentUser.Role != UserRole.Admin)
            {
                throw new ForbiddenException("Only an Admin can change the project manager.");
            }

            await EnsureValidManagerAsync(request.ManagerId.Value, cancellationToken);
            project.ManagerId = request.ManagerId.Value;
            managerChanged = true;

            if (project.Members.All(m => m.UserId != project.ManagerId))
            {
                project.Members.Add(new ProjectMember
                {
                    ProjectId = project.Id,
                    UserId = project.ManagerId,
                    JoinedAt = timeProvider.GetUtcNow().UtcDateTime
                });
            }
        }

        project.ProjectName = projectName;
        project.Description = description;
        project.StartDate = startDate;
        project.EndDate = endDate;
        project.Status = status;

        var activityDescription = managerChanged
            ? $"Updated project \"{projectName}\" and reassigned project manager."
            : $"Updated project \"{projectName}\".";

        dbContext.ActivityLogs.Add(ActivityLog.Create(
            project.Id,
            actorId,
            "ProjectUpdated",
            activityDescription,
            timeProvider.GetUtcNow().UtcDateTime));

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "UserId {UserId} updated ProjectId {ProjectId}.",
            currentUser.UserId,
            projectId);

        return await GetProjectByIdAsync(projectId, cancellationToken);
    }

    public async Task DeleteProjectAsync(int projectId, CancellationToken cancellationToken = default)
    {
        await projectAccessService.EnsureCanManageProjectAsync(projectId, cancellationToken);

        var project = await dbContext.Projects
            .FirstOrDefaultAsync(p => p.Id == projectId, cancellationToken)
            ?? throw new NotFoundException($"Project {projectId} was not found.");

        dbContext.Projects.Remove(project);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "UserId {UserId} deleted ProjectId {ProjectId}.",
            currentUser.UserId,
            projectId);
    }

    public async Task<IReadOnlyList<ProjectMemberDto>> GetMembersAsync(
        int projectId,
        CancellationToken cancellationToken = default)
    {
        var access = await projectAccessService.EnsureCanViewProjectAsync(projectId, cancellationToken);
        return await GetMembersCoreAsync(projectId, access.ManagerId, cancellationToken);
    }

    public async Task<ProjectBoardDto> GetProjectBoardAsync(
        int projectId,
        int? assignedTo = null,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var access = await projectAccessService.EnsureCanViewProjectAsync(projectId, cancellationToken);

        var projectName = await dbContext.Projects
            .AsNoTracking()
            .Where(p => p.Id == projectId)
            .Select(p => p.ProjectName)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Project {projectId} was not found.");

        var todayUtc = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        var tasksQuery = dbContext.Tasks
            .AsNoTracking()
            .Where(t => t.ProjectId == projectId);

        if (assignedTo.HasValue)
        {
            tasksQuery = tasksQuery.Where(t => t.AssignedTo == assignedTo.Value);
        }

        var cards = await tasksQuery
            .OrderBy(t => t.DueDate == null)
            .ThenBy(t => t.DueDate)
            .ThenByDescending(t => t.UpdatedAt)
            .ThenByDescending(t => t.Id)
            .Select(t => new ProjectBoardCardDto(
                t.Id,
                t.Title,
                t.AssignedTo,
                t.Assignee != null ? t.Assignee.FullName : null,
                t.Priority.ToString(),
                t.Status.ToString(),
                t.DueDate,
                t.DueDate.HasValue && t.DueDate.Value < todayUtc && t.Status != TaskItemStatus.Completed,
                access.CanManage || t.AssignedTo == userId))
            .ToListAsync(cancellationToken);

        var grouped = cards
            .GroupBy(c => c.Status)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<ProjectBoardCardDto>)g.ToList());

        var columnDefinitions = new (TaskItemStatus Status, string Label)[]
        {
            (TaskItemStatus.ToDo, "To Do"),
            (TaskItemStatus.InProgress, "In Progress"),
            (TaskItemStatus.InReview, "In Review"),
            (TaskItemStatus.Completed, "Completed")
        };

        var columns = columnDefinitions
            .Select(col =>
            {
                var key = col.Status.ToString();
                var colCards = grouped.TryGetValue(key, out var list)
                    ? list
                    : Array.Empty<ProjectBoardCardDto>();
                return new ProjectBoardColumnDto(key, col.Label, colCards);
            })
            .ToList();

        return new ProjectBoardDto(projectId, projectName, access.CanManage, columns);
    }

    private async Task<IReadOnlyList<ProjectMemberDto>> GetMembersCoreAsync(
        int projectId,
        int managerId,
        CancellationToken cancellationToken)
    {
        var members = await dbContext.ProjectMembers
            .AsNoTracking()
            .Where(pm => pm.ProjectId == projectId)
            .OrderBy(pm => pm.User.FullName)
            .Select(pm => new ProjectMemberDto(
                pm.UserId,
                pm.User.FullName,
                pm.User.Email,
                pm.User.Role.ToString(),
                pm.UserId == managerId,
                pm.JoinedAt))
            .ToListAsync(cancellationToken);

        return members
            .OrderByDescending(m => m.IsManager)
            .ThenBy(m => m.FullName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<ProjectMemberDto> AddMemberAsync(
        int projectId,
        AddProjectMemberRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException();
        await projectAccessService.EnsureCanManageProjectAsync(projectId, cancellationToken);

        if (!request.UserId.HasValue || request.UserId.Value <= 0)
        {
            throw new BadRequestException(
                "Validation failed.",
                new Dictionary<string, string[]>
                {
                    ["userId"] = ["A valid userId is required."]
                });
        }

        var targetUserId = request.UserId.Value;

        var targetUser = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == targetUserId)
            .Select(u => new { u.Id, u.FullName, u.Email, u.Role, u.IsActive })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"User {targetUserId} was not found.");

        if (!targetUser.IsActive)
        {
            throw new BadRequestException(
                "Inactive users cannot be added to a project.",
                new Dictionary<string, string[]>
                {
                    ["userId"] = ["Only active users can be added to a project."]
                });
        }

        var alreadyMember = await dbContext.ProjectMembers
            .AsNoTracking()
            .AnyAsync(pm => pm.ProjectId == projectId && pm.UserId == targetUserId, cancellationToken);

        if (alreadyMember)
        {
            throw new ConflictException("User is already a member of this project.");
        }

        var joinedAt = timeProvider.GetUtcNow().UtcDateTime;
        var member = new ProjectMember
        {
            ProjectId = projectId,
            UserId = targetUserId,
            JoinedAt = joinedAt
        };

        dbContext.ProjectMembers.Add(member);
        dbContext.ActivityLogs.Add(ActivityLog.Create(
            projectId,
            actorId,
            "MemberAdded",
            $"Added {targetUser.FullName} to the project.",
            joinedAt));

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new ConflictException("User is already a member of this project.");
        }

        logger.LogInformation(
            "UserId {ActorId} added UserId {MemberId} to ProjectId {ProjectId}.",
            currentUser.UserId,
            targetUserId,
            projectId);

        return new ProjectMemberDto(
            targetUser.Id,
            targetUser.FullName,
            targetUser.Email,
            targetUser.Role.ToString(),
            IsManager: false,
            JoinedAt: joinedAt);
    }

    public async Task RemoveMemberAsync(
        int projectId,
        int userId,
        CancellationToken cancellationToken = default)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException();
        var access = await projectAccessService.EnsureCanManageProjectAsync(projectId, cancellationToken);

        if (userId == access.ManagerId)
        {
            throw new BadRequestException(
                "The project manager cannot be removed unless a replacement manager is assigned.",
                new Dictionary<string, string[]>
                {
                    ["userId"] = ["Assign a replacement project manager before removing the current manager."]
                });
        }

        var member = await dbContext.ProjectMembers
            .FirstOrDefaultAsync(pm => pm.ProjectId == projectId && pm.UserId == userId, cancellationToken)
            ?? throw new NotFoundException($"User {userId} is not a member of project {projectId}.");

        await using var transaction = dbContext.Database.IsRelational()
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var unfinishedAssignedTasks = await dbContext.Tasks
            .Where(t => t.ProjectId == projectId &&
                        t.AssignedTo == userId &&
                        t.Status != TaskItemStatus.Completed)
            .ToListAsync(cancellationToken);

        foreach (var task in unfinishedAssignedTasks)
        {
            task.AssignedTo = null;
            task.UpdatedAt = now;
        }

        var memberName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync(cancellationToken) ?? $"User #{userId}";

        dbContext.ProjectMembers.Remove(member);
        dbContext.ActivityLogs.Add(ActivityLog.Create(
            projectId,
            actorId,
            "MemberRemoved",
            $"Removed {memberName} from the project.",
            now));

        await dbContext.SaveChangesAsync(cancellationToken);

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        logger.LogInformation(
            "UserId {ActorId} removed UserId {MemberId} from ProjectId {ProjectId}.",
            currentUser.UserId,
            userId,
            projectId);
    }

    private async Task EnsureValidManagerAsync(int managerId, CancellationToken cancellationToken)
    {
        var manager = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == managerId)
            .Select(u => new { u.Id, u.IsActive, u.Role })
            .FirstOrDefaultAsync(cancellationToken);

        if (manager is null)
        {
            throw new BadRequestException(
                "Selected project manager was not found.",
                new Dictionary<string, string[]>
                {
                    ["managerId"] = ["Selected project manager does not exist."]
                });
        }

        if (!manager.IsActive)
        {
            throw new BadRequestException(
                "Selected project manager is inactive.",
                new Dictionary<string, string[]>
                {
                    ["managerId"] = ["Project manager must be an active user."]
                });
        }

        if (manager.Role != UserRole.Admin && manager.Role != UserRole.ProjectManager)
        {
            throw new BadRequestException(
                "Selected user cannot manage a project.",
                new Dictionary<string, string[]>
                {
                    ["managerId"] = ["Project manager must have an Admin or Project Manager role."]
                });
        }
    }

    private static (string ProjectName, string Description, DateOnly StartDate, DateOnly EndDate, ProjectStatus Status)
        ValidateProjectInputs(
            string rawName,
            string? rawDescription,
            DateOnly? rawStartDate,
            DateOnly? rawEndDate,
            string? rawStatus,
            bool allowDefaultStatus)
    {
        var errors = new Dictionary<string, string[]>();

        var projectName = rawName.Trim();
        if (projectName.Length < 2)
        {
            errors["projectName"] = ["Project name must be at least 2 characters."];
        }

        if (!rawStartDate.HasValue)
        {
            errors["startDate"] = ["Start date is required."];
        }

        if (!rawEndDate.HasValue)
        {
            errors["endDate"] = ["End date is required."];
        }

        if (rawStartDate.HasValue && rawEndDate.HasValue && rawEndDate.Value < rawStartDate.Value)
        {
            errors["endDate"] = ["End date cannot be earlier than start date."];
        }

        var status = ProjectStatus.Planning;
        if (string.IsNullOrWhiteSpace(rawStatus))
        {
            if (!allowDefaultStatus)
            {
                errors["status"] = ["Project status is required."];
            }
        }
        else if (!TryParseStatus(rawStatus, out status))
        {
            errors["status"] = ["Status must be Planning, Active, Completed, or OnHold."];
        }

        if (errors.Count > 0)
        {
            throw new BadRequestException("Project validation failed.", errors);
        }

        return (projectName, (rawDescription ?? string.Empty).Trim(), rawStartDate!.Value, rawEndDate!.Value, status);
    }

    private static bool TryParseStatus(string? rawStatus, out ProjectStatus status)
    {
        if (!string.IsNullOrWhiteSpace(rawStatus) &&
            !int.TryParse(rawStatus, out _) &&
            Enum.TryParse(rawStatus.Trim(), ignoreCase: true, out status) &&
            Enum.IsDefined(status))
        {
            return true;
        }

        status = default;
        return false;
    }
}
