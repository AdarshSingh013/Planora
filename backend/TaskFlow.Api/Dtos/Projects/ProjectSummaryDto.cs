namespace TaskFlow.Api.Dtos.Projects;

public sealed record ProjectSummaryDto(
    int Id,
    string ProjectName,
    string Description,
    DateOnly StartDate,
    DateOnly EndDate,
    string Status,
    int ManagerId,
    string ManagerName,
    int CreatedBy,
    DateTime CreatedAt,
    int MemberCount);
