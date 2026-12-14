using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using TaskFlow.Api.Dtos;

namespace TaskFlow.Api.Controllers;

/// <summary>
/// Exposes application and database health status for API verification.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public sealed class HealthController(
    HealthCheckService healthCheckService,
    IHostEnvironment environment,
    TimeProvider timeProvider) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(HealthResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<HealthResponseDto>> GetHealth(CancellationToken cancellationToken)
    {
        var report = await healthCheckService.CheckHealthAsync(cancellationToken);
        var dbStatus = report.Entries.TryGetValue("database", out var dbEntry)
            ? dbEntry.Status.ToString()
            : HealthStatus.Unhealthy.ToString();

        var response = new HealthResponseDto(
            ApiStatus: HealthStatus.Healthy.ToString(),
            DatabaseStatus: dbStatus,
            Environment: environment.EnvironmentName,
            TimestampUtc: timeProvider.GetUtcNow().UtcDateTime);

        return Ok(response);
    }
}
