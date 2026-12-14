using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Api.Dtos.Auth;

public sealed record ChangePasswordRequestDto
{
    [Required]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required]
    [StringLength(128, MinimumLength = 8)]
    public string NewPassword { get; init; } = string.Empty;
}
