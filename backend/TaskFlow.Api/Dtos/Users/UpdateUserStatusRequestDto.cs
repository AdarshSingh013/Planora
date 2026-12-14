using System.ComponentModel.DataAnnotations;

namespace TaskFlow.Api.Dtos.Users;

public sealed record UpdateUserStatusRequestDto
{
    [Required]
    public bool? IsActive { get; init; }
}
