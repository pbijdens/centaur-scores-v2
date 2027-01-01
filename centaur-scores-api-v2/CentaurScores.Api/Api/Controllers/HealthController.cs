using CentaurScores.Api.Application;
using CentaurScores.Api.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CentaurScores.Api.Controllers;

/// <summary>
/// System health for monitors and the web UI's /status page: one entry per database, configuration, storage and
/// outbound dependency check (see SystemHealthChecks.cs). Anonymous; the plain /health liveness probe used by deploy
/// scripts and Docker stays separate and cheap. 200 when ok or degraded, 503 when any check failed, so a monitor can
/// alert on the status code alone. Check details (and the security checks) are only included for a root-tenant
/// administrator's token or a request carrying the configured X-Health-Token header; the version for any signed-in session.
/// </summary>
[ApiController]
[AllowAnonymous]
[NoIndex]
[Route("api/health")]
[EnableRateLimiting(PublicRateLimiting.HealthPolicy)]
public sealed class HealthController(ISystemHealthService healthService) : ControllerBase
{
    public const string TokenHeader = "X-Health-Token";

    [HttpGet]
    [ProducesResponseType<SystemHealthReport>(StatusCodes.Status200OK)]
    [ProducesResponseType<SystemHealthReport>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<SystemHealthReport>> Get(CancellationToken cancellationToken)
    {
        var access = await healthService.ResolveAccessAsync(User, Request.Headers[TokenHeader].ToString(), cancellationToken);
        var report = await healthService.GetReportAsync(access, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return StatusCode(report.Status == "failed" ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status200OK, report);
    }
}
