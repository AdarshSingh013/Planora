using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Api.Dtos.Comments;
using TaskFlow.Api.Dtos.Common;
using TaskFlow.Api.Dtos.Tasks;
using TaskFlow.Api.Services;

namespace TaskFlow.Api.Controllers;

/// <summary>
/// Manages task CRUD, assignment, status transitions, comments, and server-side filtering.
/// </summary>
[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class TasksController(
    ITaskService taskService,
    ICommentService commentService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResultDto<TaskSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResultDto<TaskSummaryDto>>> GetTasks(
        [FromQuery] string? search = null,
        [FromQuery] int? projectId = null,
        [FromQuery] string? status = null,
        [FromQuery] string? priority = null,
        [FromQuery] int? assignedTo = null,
        [FromQuery] DateOnly? dueFrom = null,
        [FromQuery] DateOnly? dueTo = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var filter = new TaskFilterQueryDto(
            search,
            projectId,
            status,
            priority,
            assignedTo,
            dueFrom,
            dueTo,
            page,
            pageSize);

        var result = await taskService.GetTasksAsync(filter, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(TaskDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskDetailDto>> GetTaskById(
        int id,
        CancellationToken cancellationToken = default)
    {
        var task = await taskService.GetTaskByIdAsync(id, cancellationToken);
        return Ok(task);
    }

    [Authorize(Policy = AuthPolicies.ProjectManagerOrAdmin)]
    [HttpPost]
    [ProducesResponseType(typeof(TaskDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskDetailDto>> CreateTask(
        [FromBody] CreateTaskRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var created = await taskService.CreateTaskAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetTaskById), new { id = created.Id }, created);
    }

    [Authorize(Policy = AuthPolicies.ProjectManagerOrAdmin)]
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(TaskDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskDetailDto>> UpdateTask(
        int id,
        [FromBody] UpdateTaskRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var updated = await taskService.UpdateTaskAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(typeof(TaskDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskDetailDto>> UpdateTaskStatus(
        int id,
        [FromBody] UpdateTaskStatusRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var updated = await taskService.UpdateTaskStatusAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [Authorize(Policy = AuthPolicies.ProjectManagerOrAdmin)]
    [HttpPatch("{id:int}/assign")]
    [ProducesResponseType(typeof(TaskDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskDetailDto>> AssignTask(
        int id,
        [FromBody] AssignTaskRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var updated = await taskService.AssignTaskAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [Authorize(Policy = AuthPolicies.ProjectManagerOrAdmin)]
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteTask(
        int id,
        CancellationToken cancellationToken = default)
    {
        await taskService.DeleteTaskAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:int}/comments")]
    [ProducesResponseType(typeof(IReadOnlyList<CommentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<CommentDto>>> GetComments(
        int id,
        CancellationToken cancellationToken = default)
    {
        var comments = await commentService.GetCommentsAsync(id, cancellationToken);
        return Ok(comments);
    }

    [HttpPost("{id:int}/comments")]
    [ProducesResponseType(typeof(CommentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CommentDto>> AddComment(
        int id,
        [FromBody] CreateCommentRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var created = await commentService.AddCommentAsync(id, request, cancellationToken);
        return CreatedAtAction(nameof(GetComments), new { id }, created);
    }
}
