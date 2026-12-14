using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Api.Dtos.Auth;
using TaskFlow.Api.Dtos.Common;
using TaskFlow.Api.Dtos.Users;
using TaskFlow.Api.Services;

namespace TaskFlow.Api.Controllers;

/// <summary>
/// Manages user directory listing, role updates, and account activation.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public sealed class UsersController(IUserService userService) : ControllerBase
{
    [Authorize(Policy = AuthPolicies.ProjectManagerOrAdmin)]
    [HttpGet]
    [ProducesResponseType(typeof(PagedResultDto<UserListItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResultDto<UserListItemDto>>> GetUsers(
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await userService.GetUsersAsync(search, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [Authorize(Policy = AuthPolicies.AdminOnly)]
    [HttpPatch("{id:int}/role")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfileDto>> UpdateRole(
        int id,
        [FromBody] UpdateUserRoleRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var updated = await userService.UpdateRoleAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [Authorize(Policy = AuthPolicies.AdminOnly)]
    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfileDto>> UpdateStatus(
        int id,
        [FromBody] UpdateUserStatusRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var updated = await userService.UpdateStatusAsync(id, request, cancellationToken);
        return Ok(updated);
    }
}
