namespace TaskFlow.Api.Dtos.Comments;

public sealed record CommentDto(
    int Id,
    int TaskId,
    int UserId,
    string AuthorName,
    string Message,
    DateTime CreatedAt);
