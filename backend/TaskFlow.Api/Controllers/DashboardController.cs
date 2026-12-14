using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Api.Dtos.Dashboard;
using TaskFlow.Api.Services;

namespace TaskFlow.Api.Controllers;

/// <summary>
/// Exposes role-scoped workspace summary metrics, analytics distributions, project progress, and recent activities.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthPolicies.AuthenticatedUser)]
public sealed class DashboardController(IDashboardService dashboardService) : ControllerBase
{
    [HttpGet("summary")]
    [ProducesResponseType<DashboardSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary(CancellationToken cancellationToken)
    {
        var result = await dashboardService.GetSummaryAsync(cancellationToken);
        return Ok(result);
    }

    [HttpGet("project-progress")]
    [ProducesResponseType<IReadOnlyList<ProjectProgressDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProjectProgressDto>>> GetProjectProgress(
        CancellationToken cancellationToken)
    {
        var result = await dashboardService.GetProjectProgressAsync(cancellationToken);
        return Ok(result);
    }

    [HttpGet("task-statistics")]
    [ProducesResponseType<TaskStatisticsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TaskStatisticsDto>> GetTaskStatistics(CancellationToken cancellationToken)
    {
        var result = await dashboardService.GetTaskStatisticsAsync(cancellationToken);
        return Ok(result);
    }

    [HttpGet("recent-activity")]
    [ProducesResponseType<IReadOnlyList<RecentActivityDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<RecentActivityDto>>> GetRecentActivity(
        [FromQuery] int limit = DashboardService.DefaultRecentActivityLimit,
        CancellationToken cancellationToken = default)
    {
        var result = await dashboardService.GetRecentActivityAsync(limit, cancellationToken);
        return Ok(result);
    }
}
