using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Api.Dtos.Auth;

public sealed record UpdateProfileRequestDto
{
    [Required]
    [StringLength(120, MinimumLength = 2)]
    public string FullName { get; init; } = string.Empty;
}
