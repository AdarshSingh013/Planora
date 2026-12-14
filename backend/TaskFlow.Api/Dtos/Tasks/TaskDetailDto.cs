namespace TaskFlow.Api.Dtos.Tasks;

public sealed record TaskDetailDto(
    int Id,
    string Title,
    string Description,
    int ProjectId,
    string ProjectName,
    int? AssignedTo,
    string? AssigneeName,
    int CreatedBy,
    string CreatedByName,
    string Priority,
    string Status,
    DateOnly? DueDate,
    bool IsOverdue,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool CanManage,
    bool CanChangeStatus);
