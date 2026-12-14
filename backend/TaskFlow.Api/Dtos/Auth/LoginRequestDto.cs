using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Api.Dtos.Auth;

public sealed record LoginRequestDto
{
    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    public string Password { get; init; } = string.Empty;
}
