using CentaurScores.Api.Contracts;
using CentaurScores.Api.Domain;
using CentaurScores.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using System.IdentityModel.Tokens.Jwt;
using System.Reflection;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace CentaurScores.Api.Application;

/// <summary>Configuration section "Health" (env vars Health__Token, Health__PublicUrl, ...). Everything is optional.</summary>
public sealed class HealthOptions
{
    public const string Section = "Health";

    // Shared secret for monitors: a request carrying it in the X-Health-Token header gets the full report.
    public string? Token { get; set; }
    // Public base URL of the installation (e.g. https://scores.example.com/). Enables the TLS certificate check and
    // the web UI / scoring app reachability checks; left empty, those checks report "skipped".
    public string? PublicUrl { get; set; }
    // Path of the mobile scoring app under PublicUrl (PUBLIC_APP_VDIR).
    public string ScorekeeperPath { get; set; } = "/scores/";
    // Directory the API's logs are written to; left empty, the log directory check reports "skipped".
    public string? LogDirectory { get; set; }
    public int CertificateWarningDays { get; set; } = 14;
    public long MinimumFreeBytes { get; set; } = 1L << 30;
    public int MaxClockSkewSeconds { get; set; } = 30;
    public string MinimumMySqlVersion { get; set; } = "8.4";
    public string MinimumMariaDbVersion { get; set; } = "10.11";
}

/// <summary>What a caller of GET api/health may see: Anonymous, Version (any signed-in session) or Details.</summary>
public enum HealthAccess { Anonymous, Version, Details }

public interface ISystemHealthService
{
    Task<HealthAccess> ResolveAccessAsync(ClaimsPrincipal user, string? healthToken, CancellationToken cancellationToken);
    Task<SystemHealthReport> GetReportAsync(HealthAccess access, CancellationToken cancellationToken);
}

/// <summary>
/// Runs the registered IHealthChecks (SystemHealthChecks.cs) for GET api/health and shapes the answer. The endpoint is
/// anonymous, so a run is cached for a short while: refreshing the status page or a tight monitor cannot multiply the
/// outbound requests, database queries and the PBKDF2 default-password probe. Callers without details get each check's
/// name and status only, and never see the checks tagged "sensitive" (which would tell an attacker exactly what is
/// weak): those are left out, and also left out of the overall status and so of the HTTP status code. The build version
/// is only shown to signed-in sessions. Root-tenant administrators and callers with the configured token get everything.
/// </summary>
public sealed class SystemHealthService(HealthCheckService healthChecks, IMemoryCache cache, ApplicationDbContext db, IOptions<HealthOptions> options) : ISystemHealthService
{
    public const string SensitiveTag = "sensitive";
    public static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(15);
    private const string CacheKey = "system-health-report";

    public async Task<HealthAccess> ResolveAccessAsync(ClaimsPrincipal user, string? healthToken, CancellationToken cancellationToken)
    {
        if (TokenMatches(options.Value.Token, healthToken)) return HealthAccess.Details;
        // The JWT handler only authenticates a valid, unexpired token; anything else arrives here as anonymous.
        if (user.Identity?.IsAuthenticated != true) return HealthAccess.Anonymous;
        if (!user.IsInRole(AuthorizationProfile.Administrator.ToString())) return HealthAccess.Version;
        var accountIdText = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!Guid.TryParse(accountIdText, out var accountId)) return HealthAccess.Version;
        // Only administrators whose home tenant is a root tenant (no parent) run the installation; administrators of
        // a club sub-tenant get the version but not the details.
        var isRootAdministrator = await db.Accounts.AsNoTracking()
            .Where(account => account.Id == accountId)
            .Join(db.Tenants, account => account.TenantId, tenant => tenant.Id, (_, tenant) => tenant)
            .AnyAsync(tenant => tenant.ParentTenantId == null, cancellationToken);
        return isRootAdministrator ? HealthAccess.Details : HealthAccess.Version;
    }

    public async Task<SystemHealthReport> GetReportAsync(HealthAccess access, CancellationToken cancellationToken)
    {
        var (report, checkedAtUtc) = await cache.GetOrCreateAsync(CacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            // Not the caller's token: a run started by one request is shared with others that may still want it.
            var result = await healthChecks.CheckHealthAsync(CancellationToken.None);
            return (result, DateTimeOffset.UtcNow);
        });
        return Project(report, access, BuildVersion(), checkedAtUtc);
    }

    public static SystemHealthReport Project(HealthReport report, HealthAccess access, string version, DateTimeOffset checkedAtUtc)
    {
        var includeDetails = access == HealthAccess.Details;
        var checks = new List<SystemHealthCheckEntry>();
        var overall = HealthStatus.Healthy;
        foreach (var (name, entry) in report.Entries)
        {
            if (!includeDetails && entry.Tags.Contains(SensitiveTag)) continue;
            overall = Worst(overall, entry.Status);
            checks.Add(includeDetails
                ? new SystemHealthCheckEntry(name, StatusText(entry.Status), entry.Description ?? entry.Exception?.Message, (long)entry.Duration.TotalMilliseconds)
                : new SystemHealthCheckEntry(name, StatusText(entry.Status), null, null));
        }
        return new SystemHealthReport(StatusText(overall), access == HealthAccess.Anonymous ? null : version, checkedAtUtc, includeDetails, checks);
    }

    public static string StatusText(HealthStatus status) => status switch
    {
        HealthStatus.Healthy => "ok",
        HealthStatus.Degraded => "degraded",
        _ => "failed"
    };

    private static HealthStatus Worst(HealthStatus left, HealthStatus right) => left < right ? left : right;

    // InformationalVersion, e.g. "1.0.0+3f2a9c1" when the build passed -p:SourceRevisionId=<commit> (deploy.sh, Dockerfile).
    private static string BuildVersion() =>
        typeof(SystemHealthService).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    public static bool TokenMatches(string? configured, string? presented)
    {
        if (string.IsNullOrEmpty(configured) || string.IsNullOrEmpty(presented)) return false;
        return CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(configured)), SHA256.HashData(Encoding.UTF8.GetBytes(presented)));
    }
}

public static class SystemHealthRegistration
{
    public const string HttpClientName = "health";
    private static readonly TimeSpan LocalTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan OutboundTimeout = TimeSpan.FromSeconds(10);

    // Registration order is the order the checks appear in the report.
    public static IServiceCollection AddSystemHealth(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<HealthOptions>(configuration.GetSection(HealthOptions.Section));
        services.AddScoped<ISystemHealthService, SystemHealthService>();
        services.AddHttpClient(HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(8);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("CentaurScores-HealthCheck/1.0");
        });
        services.AddHealthChecks()
            .AddCheck<DatabaseConnectivityHealthCheck>("database", timeout: LocalTimeout)
            .AddCheck<DatabaseSchemaHealthCheck>("database-schema", timeout: LocalTimeout)
            .AddCheck<DatabaseServerVersionHealthCheck>("database-version", timeout: LocalTimeout)
            .AddCheck<ClockHealthCheck>("clock", timeout: LocalTimeout)
            .AddCheck<JwtSecretHealthCheck>("jwt-secret", tags: [SystemHealthService.SensitiveTag], timeout: LocalTimeout)
            .AddCheck<DefaultAdminPasswordHealthCheck>("default-admin-password", tags: [SystemHealthService.SensitiveTag], timeout: LocalTimeout)
            .AddCheck<LogDirectoryHealthCheck>("log-directory", timeout: LocalTimeout)
            .AddCheck<TempDirectoryHealthCheck>("temp-directory", timeout: LocalTimeout)
            .AddCheck<TlsCertificateHealthCheck>("tls-certificate", timeout: OutboundTimeout)
            .AddTypeActivatedCheck<PublicSiteHealthCheck>("web-ui", failureStatus: HealthStatus.Degraded, tags: [], timeout: OutboundTimeout, args: [PublicSiteHealthCheck.WebUi])
            .AddTypeActivatedCheck<PublicSiteHealthCheck>("scoring-app", failureStatus: HealthStatus.Degraded, tags: [], timeout: OutboundTimeout, args: [PublicSiteHealthCheck.ScoringApp])
            .AddCheck<ScorekeeperUrlHealthCheck>("scorekeeper-urls", failureStatus: HealthStatus.Degraded, timeout: OutboundTimeout);
        return services;
    }
}
