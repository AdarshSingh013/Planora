using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Api.Dtos.Common;
using TaskFlow.Api.Dtos.Projects;
using TaskFlow.Api.Services;

namespace TaskFlow.Api.Controllers;

/// <summary>
/// Manages projects and project membership with role and resource-level authorization.
/// </summary>
[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class ProjectsController(IProjectService projectService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResultDto<ProjectSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResultDto<ProjectSummaryDto>>> GetProjects(
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await projectService.GetProjectsAsync(search, status, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ProjectDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProjectDetailDto>> GetProjectById(
        int id,
        CancellationToken cancellationToken = default)
    {
        var project = await projectService.GetProjectByIdAsync(id, cancellationToken);
        return Ok(project);
    }

    [Authorize(Policy = AuthPolicies.ProjectManagerOrAdmin)]
    [HttpPost]
    [ProducesResponseType(typeof(ProjectDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ProjectDetailDto>> CreateProject(
        [FromBody] CreateProjectRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var created = await projectService.CreateProjectAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetProjectById), new { id = created.Id }, created);
    }

    [Authorize(Policy = AuthPolicies.ProjectManagerOrAdmin)]
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(ProjectDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProjectDetailDto>> UpdateProject(
        int id,
        [FromBody] UpdateProjectRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var updated = await projectService.UpdateProjectAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [Authorize(Policy = AuthPolicies.ProjectManagerOrAdmin)]
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteProject(
        int id,
        CancellationToken cancellationToken = default)
    {
        await projectService.DeleteProjectAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:int}/members")]
    [ProducesResponseType(typeof(IReadOnlyList<ProjectMemberDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ProjectMemberDto>>> GetMembers(
        int id,
        CancellationToken cancellationToken = default)
    {
        var members = await projectService.GetMembersAsync(id, cancellationToken);
        return Ok(members);
    }

    [HttpGet("{id:int}/board")]
    [ProducesResponseType(typeof(ProjectBoardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProjectBoardDto>> GetBoard(
        int id,
        [FromQuery] int? assignedTo = null,
        CancellationToken cancellationToken = default)
    {
        var board = await projectService.GetProjectBoardAsync(id, assignedTo, cancellationToken);
        return Ok(board);
    }

    [Authorize(Policy = AuthPolicies.ProjectManagerOrAdmin)]
    [HttpPost("{id:int}/members")]
    [ProducesResponseType(typeof(ProjectMemberDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProjectMemberDto>> AddMember(
        int id,
        [FromBody] AddProjectMemberRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var added = await projectService.AddMemberAsync(id, request, cancellationToken);
        return CreatedAtAction(nameof(GetMembers), new { id }, added);
    }

    [Authorize(Policy = AuthPolicies.ProjectManagerOrAdmin)]
    [HttpDelete("{id:int}/members/{userId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveMember(
        int id,
        int userId,
        CancellationToken cancellationToken = default)
    {
        await projectService.RemoveMemberAsync(id, userId, cancellationToken);
        return NoContent();
    }
}
