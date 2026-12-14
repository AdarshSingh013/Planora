using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Api.Dtos.Tasks;

public sealed record UpdateTaskStatusRequestDto
{
    [Required]
    public string Status { get; init; } = string.Empty;
}
