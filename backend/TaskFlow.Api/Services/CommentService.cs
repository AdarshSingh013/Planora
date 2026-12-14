using Microsoft.EntityFrameworkCore;
using TaskFlow.Api.Data;
using TaskFlow.Api.Dtos.Comments;
using TaskFlow.Api.Entities;
using TaskFlow.Api.Middleware;

namespace TaskFlow.Api.Services;

/// <summary>
/// Implements task comment retrieval and creation with project-level visibility enforcement.
/// </summary>
public sealed class CommentService(
    TaskFlowDbContext dbContext,
    IProjectAccessService projectAccessService,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ILogger<CommentService> logger) : ICommentService
{
    public async Task<IReadOnlyList<CommentDto>> GetCommentsAsync(
        int taskId,
        CancellationToken cancellationToken = default)
    {
        var taskInfo = await LoadTaskProjectAsync(taskId, cancellationToken);
        await projectAccessService.EnsureCanViewProjectAsync(taskInfo.ProjectId, cancellationToken);

        return await dbContext.Comments
            .AsNoTracking()
            .Where(c => c.TaskId == taskId)
            .OrderBy(c => c.CreatedAt)
            .ThenBy(c => c.Id)
            .Select(c => new CommentDto(
                c.Id,
                c.TaskId,
                c.UserId,
                c.Author.FullName,
                c.Message,
                c.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<CommentDto> AddCommentAsync(
        int taskId,
        CreateCommentRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var taskInfo = await LoadTaskProjectAsync(taskId, cancellationToken);
        await projectAccessService.EnsureCanViewProjectAsync(taskInfo.ProjectId, cancellationToken);

        var message = (request.Message ?? string.Empty).Trim();
        if (message.Length == 0)
        {
            throw new BadRequestException(
                "Comment validation failed.",
                new Dictionary<string, string[]>
                {
                    ["message"] = ["Comment message cannot be empty."]
                });
        }

        if (message.Length > 2000)
        {
            throw new BadRequestException(
                "Comment validation failed.",
                new Dictionary<string, string[]>
                {
                    ["message"] = ["Comment message cannot exceed 2000 characters."]
                });
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var comment = new Comment
        {
            TaskId = taskId,
            UserId = userId,
            Message = message,
            CreatedAt = now
        };

        dbContext.Comments.Add(comment);
        dbContext.ActivityLogs.Add(ActivityLog.Create(
            taskInfo.ProjectId,
            userId,
            "CommentAdded",
            $"Commented on task \"{taskInfo.Title}\".",
            now));

        var authorName = await TaskNotificationHelper.GetActorDisplayNameAsync(dbContext, userId, cancellationToken);
        await TaskNotificationHelper.EnqueueCommentNotificationsAsync(
            dbContext,
            userId,
            authorName,
            taskId,
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "UserId {UserId} added CommentId {CommentId} to TaskId {TaskId}.",
            userId,
            comment.Id,
            taskId);

        return new CommentDto(
            comment.Id,
            comment.TaskId,
            comment.UserId,
            authorName,
            comment.Message,
            comment.CreatedAt);
    }

    private async Task<(int Id, int ProjectId, string Title)> LoadTaskProjectAsync(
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
            .Select(t => new { t.Id, t.ProjectId, t.Title })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Task {taskId} was not found.");

        return (snapshot.Id, snapshot.ProjectId, snapshot.Title);
    }
}
