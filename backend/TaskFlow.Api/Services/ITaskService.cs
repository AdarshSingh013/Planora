using TaskFlow.Api.Dtos.Common;
using TaskFlow.Api.Dtos.Tasks;

namespace TaskFlow.Api.Services;

/// <summary>
/// Application service for task creation, querying, updates, assignment, status transitions, and deletion.
/// </summary>
public interface ITaskService
{
    Task<PagedResultDto<TaskSummaryDto>> GetTasksAsync(
        TaskFilterQueryDto filter,
        CancellationToken cancellationToken = default);

    Task<TaskDetailDto> GetTaskByIdAsync(int taskId, CancellationToken cancellationToken = default);

    Task<TaskDetailDto> CreateTaskAsync(
        CreateTaskRequestDto request,
        CancellationToken cancellationToken = default);

    Task<TaskDetailDto> UpdateTaskAsync(
        int taskId,
        UpdateTaskRequestDto request,
        CancellationToken cancellationToken = default);

    Task<TaskDetailDto> UpdateTaskStatusAsync(
        int taskId,
        UpdateTaskStatusRequestDto request,
        CancellationToken cancellationToken = default);

    Task<TaskDetailDto> AssignTaskAsync(
        int taskId,
        AssignTaskRequestDto request,
        CancellationToken cancellationToken = default);

    Task DeleteTaskAsync(int taskId, CancellationToken cancellationToken = default);
}
