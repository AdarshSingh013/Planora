using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Api.Dtos.Users;

public sealed record UpdateUserRoleRequestDto
{
    [Required]
    public string Role { get; init; } = string.Empty;
}
