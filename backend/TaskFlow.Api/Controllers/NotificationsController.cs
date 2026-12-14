using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Api.Dtos.Notifications;
using TaskFlow.Api.Services;

namespace TaskFlow.Api.Controllers;

/// <summary>
/// Exposes in-app notification retrieval and read-state updates for the signed-in user.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = AuthPolicies.AuthenticatedUser)]
public sealed class NotificationsController(INotificationService notificationService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<NotificationsFeedResponseDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationsFeedResponseDto>> GetNotifications(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] bool unreadOnly = false,
        CancellationToken cancellationToken = default)
    {
        var result = await notificationService.GetNotificationsAsync(
            page,
            pageSize,
            unreadOnly,
            cancellationToken);
        return Ok(result);
    }

    [HttpPatch("{id:int}/read")]
    [ProducesResponseType<NotificationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NotificationDto>> MarkAsRead(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await notificationService.MarkAsReadAsync(id, cancellationToken);
        return Ok(result);
    }
}
