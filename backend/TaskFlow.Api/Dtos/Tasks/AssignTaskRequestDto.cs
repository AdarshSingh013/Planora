namespace TaskFlow.Api.Dtos.Tasks;

public sealed record AssignTaskRequestDto
{
    public int? AssignedTo { get; init; }
}
