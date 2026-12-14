using System.Text.Json.Serialization;

namespace TaskFlow.Api.Dtos.Users;

public sealed record UserListItemDto(
    int Id,
    string FullName,
    string Email,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Role,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? IsActive,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? CreatedAt);
