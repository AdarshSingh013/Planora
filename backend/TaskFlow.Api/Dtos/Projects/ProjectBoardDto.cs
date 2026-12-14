namespace TaskFlow.Api.Dtos.Projects;

public sealed record ProjectBoardCardDto(
    int Id,
    string Title,
    int? AssignedTo,
    string? AssigneeName,
    string Priority,
    string Status,
    DateOnly? DueDate,
    bool IsOverdue,
    bool CanChangeStatus);

public sealed record ProjectBoardColumnDto(
    string Status,
    string Label,
    IReadOnlyList<ProjectBoardCardDto> Tasks);

public sealed record ProjectBoardDto(
    int ProjectId,
    string ProjectName,
    bool CanManage,
    IReadOnlyList<ProjectBoardColumnDto> Columns);
