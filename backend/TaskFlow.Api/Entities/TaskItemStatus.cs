namespace TaskFlow.Api.Entities;

/// <summary>
/// Workflow statuses for a task item.
/// </summary>
public enum TaskItemStatus
{
    ToDo = 1,
    InProgress = 2,
    InReview = 3,
    Completed = 4
}
