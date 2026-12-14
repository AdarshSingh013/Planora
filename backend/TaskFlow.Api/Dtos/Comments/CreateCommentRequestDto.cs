using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Api.Dtos.Comments;

public sealed record CreateCommentRequestDto
{
    [Required]
    [StringLength(2000, MinimumLength = 1)]
    public string Message { get; init; } = string.Empty;
}
