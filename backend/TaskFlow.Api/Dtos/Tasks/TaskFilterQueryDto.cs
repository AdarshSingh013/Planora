namespace TaskFlow.Api.Dtos.Tasks;

public sealed record TaskFilterQueryDto(
    string? Search = null,
    int? ProjectId = null,
    string? Status = null,
    string? Priority = null,
    int? AssignedTo = null,
    DateOnly? DueFrom = null,
    DateOnly? DueTo = null,
    int Page = 1,
    int PageSize = 20);
