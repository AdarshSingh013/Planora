using TaskFlow.Api.Dtos.Comments;

namespace TaskFlow.Api.Services;

/// <summary>
/// Application service for viewing and creating task-level comments.
/// </summary>
public interface ICommentService
{
    Task<IReadOnlyList<CommentDto>> GetCommentsAsync(int taskId, CancellationToken cancellationToken = default);

    Task<CommentDto> AddCommentAsync(
        int taskId,
        CreateCommentRequestDto request,
        CancellationToken cancellationToken = default);
}
