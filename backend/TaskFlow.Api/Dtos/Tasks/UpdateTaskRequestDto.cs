using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Api.Dtos.Tasks;

public sealed record UpdateTaskRequestDto
{
    [Required]
    [StringLength(200, MinimumLength = 2)]
    public string Title { get; init; } = string.Empty;

    [MaxLength(4000)]
    public string Description { get; init; } = string.Empty;

    public int? AssignedTo { get; init; }

    [Required]
    public string Priority { get; init; } = string.Empty;

    public string? Status { get; init; }

    public DateOnly? DueDate { get; init; }
}
