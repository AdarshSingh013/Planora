namespace TaskFlow.Api.Dtos.Projects;

public sealed record ProjectDetailDto(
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
    bool CanManage,
    IReadOnlyList<ProjectMemberDto> Members);
