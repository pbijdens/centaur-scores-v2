using CentaurScores.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;

namespace CentaurScores.Api.Application;

// The individual checks behind GET api/health - see SystemHealthService for how they are run and reported, and
// SystemHealthRegistration for their names, order and timeouts. Rules that can be tested without a live MySQL server
// or network live in static Evaluate methods.

public sealed class DatabaseConnectivityHealthCheck(ApplicationDbContext db) : IHealthCheck
{
    public static readonly TimeSpan SlowThreshold = TimeSpan.FromSeconds(1);

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var watch = Stopwatch.StartNew();
        if (!await db.Database.CanConnectAsync(cancellationToken)) return HealthCheckResult.Unhealthy("Cannot connect to the database.");
        return watch.Elapsed > SlowThreshold
            ? HealthCheckResult.Degraded($"Connected, but slowly ({watch.ElapsedMilliseconds} ms).")
            : HealthCheckResult.Healthy("Connected.");
    }
}

/// <summary>Schema and code must agree: pending migrations mean the schema is behind, unknown ones mean the build is.</summary>
public sealed class DatabaseSchemaHealthCheck(ApplicationDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var applied = (await db.Database.GetAppliedMigrationsAsync(cancellationToken)).ToList();
        return Evaluate(db.Database.GetMigrations().ToList(), applied);
    }

    public static HealthCheckResult Evaluate(IReadOnlyCollection<string> known, IReadOnlyCollection<string> applied)
    {
        var pending = known.Except(applied).ToList();
        var unknown = applied.Except(known).ToList();
        if (pending.Count > 0) return HealthCheckResult.Unhealthy($"{pending.Count} migration(s) not applied to the database: {string.Join(", ", pending)}.");
        if (unknown.Count > 0) return HealthCheckResult.Unhealthy($"The database has migration(s) this build does not know - is an older build running against a newer database? {string.Join(", ", unknown)}.");
        return HealthCheckResult.Healthy($"{applied.Count} migrations applied; latest {applied.LastOrDefault() ?? "none"}.");
    }
}

public sealed class DatabaseServerVersionHealthCheck(ApplicationDbContext db, IOptions<HealthOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var version = Convert.ToString(await DatabaseScalar.QueryAsync(db, "SELECT VERSION()", cancellationToken)) ?? "";
        return Evaluate(version, options.Value);
    }

    // version is MySQL's VERSION(): "8.4.3" for MySQL, "10.11.6-MariaDB-0+deb12u1" for MariaDB.
    public static HealthCheckResult Evaluate(string version, HealthOptions options)
    {
        var isMariaDb = version.Contains("MariaDB", StringComparison.OrdinalIgnoreCase);
        var product = isMariaDb ? "MariaDB" : "MySQL";
        var minimumText = isMariaDb ? options.MinimumMariaDbVersion : options.MinimumMySqlVersion;
        var numeric = new string(version.TakeWhile(character => char.IsDigit(character) || character == '.').ToArray());
        if (!Version.TryParse(numeric, out var actual) || !Version.TryParse(minimumText, out var minimum))
            return HealthCheckResult.Degraded($"Could not interpret the database server version '{version}'.");
        return actual < minimum
            ? HealthCheckResult.Degraded($"{product} {version} is older than the minimum supported {product} {minimumText}.")
            : HealthCheckResult.Healthy($"{product} {version}.");
    }
}

/// <summary>JWT expiry (and everything stamped with UTC times) assumes the API server and database agree on the time.</summary>
public sealed class ClockHealthCheck(ApplicationDbContext db, IOptions<HealthOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var before = DateTime.UtcNow;
        var databaseValue = await DatabaseScalar.QueryAsync(db, "SELECT UTC_TIMESTAMP()", cancellationToken);
        var after = DateTime.UtcNow;
        if (databaseValue is not DateTime databaseUtc) return HealthCheckResult.Degraded("Could not read the database server's time.");
        // Compare against the middle of the round trip so query latency does not count as drift.
        var local = before + (after - before) / 2;
        var skew = (local - DateTime.SpecifyKind(databaseUtc, DateTimeKind.Utc)).Duration();
        return skew.TotalSeconds > options.Value.MaxClockSkewSeconds
            ? HealthCheckResult.Degraded($"API server and database clocks differ by {skew.TotalSeconds:0} seconds.")
            : HealthCheckResult.Healthy($"Clocks agree within {skew.TotalSeconds:0.0} seconds.");
    }
}

public sealed class JwtSecretHealthCheck(IConfiguration configuration) : IHealthCheck
{
    public const int MinimumLength = 32;

    // Placeholder values shipped in appsettings.json and config.env.example.
    private static readonly string[] KnownPlaceholders =
    [
        "development-secret-change-this-to-a-long-random-value",
        "replace-with-at-least-32-random-characters"
    ];

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(Evaluate(configuration["Jwt:Secret"]));

    public static HealthCheckResult Evaluate(string? secret)
    {
        if (string.IsNullOrEmpty(secret)) return HealthCheckResult.Unhealthy("Jwt:Secret is not set.");
        if (KnownPlaceholders.Contains(secret)) return HealthCheckResult.Unhealthy("Jwt:Secret is still the example value; anyone can forge login tokens.");
        if (secret.Length < MinimumLength) return HealthCheckResult.Unhealthy($"Jwt:Secret is shorter than {MinimumLength} characters.");
        return HealthCheckResult.Healthy("Jwt:Secret is set and long enough.");
    }
}

/// <summary>DatabaseInitializer seeds the default account into an empty database; its default password must not survive into use.</summary>
public sealed class DefaultAdminPasswordHealthCheck(ApplicationDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var account = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(item => item.Username == DefaultAccount.Username, cancellationToken);
        if (account is null) return HealthCheckResult.Healthy($"No '{DefaultAccount.Username}' account.");
        return DefaultAccount.UsesDefaultPassword(account)
            ? HealthCheckResult.Unhealthy($"The '{DefaultAccount.Username}' account still has its default password.")
            : HealthCheckResult.Healthy($"The '{DefaultAccount.Username}' account's password has been changed.");
    }
}

public sealed class LogDirectoryHealthCheck(IOptions<HealthOptions> options) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var directory = options.Value.LogDirectory;
        if (string.IsNullOrWhiteSpace(directory)) return Task.FromResult(HealthCheckResult.Healthy("Skipped: Health:LogDirectory is not configured."));
        return Task.FromResult(StorageProbe.Check(directory, options.Value.MinimumFreeBytes));
    }
}

/// <summary>Uploads (restore, Excel imports) are buffered in the temp directory.</summary>
public sealed class TempDirectoryHealthCheck(IOptions<HealthOptions> options) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(StorageProbe.Check(Path.GetTempPath(), options.Value.MinimumFreeBytes));
}

public sealed class TlsCertificateHealthCheck(IOptions<HealthOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!PublicUrls.TryGetBase(options.Value.PublicUrl, out var baseUri)) return HealthCheckResult.Healthy("Skipped: Health:PublicUrl is not configured.");
        if (baseUri.Scheme != Uri.UriSchemeHttps) return HealthCheckResult.Degraded($"Health:PublicUrl {baseUri} is not https.");

        X509Certificate2? certificate = null;
        var policyErrors = SslPolicyErrors.None;
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(baseUri.Host, baseUri.Port, cancellationToken);
        // Accept whatever is presented so the certificate can be inspected; trust problems are reported, not thrown.
        await using var ssl = new SslStream(tcp.GetStream(), false, (_, presented, _, errors) =>
        {
            if (presented is not null) certificate = presented as X509Certificate2 ?? X509CertificateLoader.LoadCertificate(presented.GetRawCertData());
            policyErrors = errors;
            return true;
        });
        await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = baseUri.Host }, cancellationToken);
        if (certificate is null) return HealthCheckResult.Unhealthy($"{baseUri.Host} did not present a certificate.");
        return Evaluate(baseUri.Host, certificate.NotAfter.ToUniversalTime(), policyErrors, DateTime.UtcNow, options.Value.CertificateWarningDays);
    }

    public static HealthCheckResult Evaluate(string host, DateTime notAfterUtc, SslPolicyErrors errors, DateTime nowUtc, int warningDays)
    {
        var daysLeft = (int)Math.Floor((notAfterUtc - nowUtc).TotalDays);
        if (notAfterUtc <= nowUtc) return HealthCheckResult.Unhealthy($"The certificate for {host} expired on {notAfterUtc:yyyy-MM-dd}.");
        if (errors != SslPolicyErrors.None) return HealthCheckResult.Unhealthy($"The certificate for {host} is not trusted: {errors}.");
        if (daysLeft < warningDays) return HealthCheckResult.Degraded($"The certificate for {host} expires on {notAfterUtc:yyyy-MM-dd} ({daysLeft} days) - is renewal working?");
        return HealthCheckResult.Healthy($"The certificate for {host} is valid until {notAfterUtc:yyyy-MM-dd} ({daysLeft} days).");
    }
}

/// <summary>Fetches the web UI or the scoring app through the public URL, i.e. through nginx, as a visitor would.</summary>
public sealed class PublicSiteHealthCheck(IHttpClientFactory httpClientFactory, IOptions<HealthOptions> options, string site) : IHealthCheck
{
    public const string WebUi = "web-ui";
    public const string ScoringApp = "scoring-app";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!PublicUrls.TryGetBase(options.Value.PublicUrl, out var baseUri)) return HealthCheckResult.Healthy("Skipped: Health:PublicUrl is not configured.");
        var target = site == ScoringApp ? new Uri(baseUri, options.Value.ScorekeeperPath.TrimStart('/')) : baseUri;
        using var response = await httpClientFactory.CreateClient(SystemHealthRegistration.HttpClientName).GetAsync(target, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var mediaType = response.Content.Headers.ContentType?.MediaType;
        if (!response.IsSuccessStatusCode) return HealthCheckResult.Degraded($"{target} answered {(int)response.StatusCode} {response.ReasonPhrase}.");
        if (mediaType != "text/html") return HealthCheckResult.Degraded($"{target} answered with {mediaType ?? "no content type"} instead of a web page.");
        return HealthCheckResult.Healthy($"{target} is reachable.");
    }
}

/// <summary>A tenant's ScorekeeperBaseUrl ends up in every device QR code; a broken one breaks pairing for that club.</summary>
public sealed class ScorekeeperUrlHealthCheck(ApplicationDbContext db, IHttpClientFactory httpClientFactory) : IHealthCheck
{
    // Bounds the outbound requests a single run can make.
    public const int MaxUrlsProbed = 20;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var tenants = await db.Tenants.AsNoTracking()
            .Where(tenant => tenant.ScorekeeperBaseUrl != null && tenant.ScorekeeperBaseUrl != "")
            .Select(tenant => new { tenant.Name, Url = tenant.ScorekeeperBaseUrl! })
            .ToListAsync(cancellationToken);
        if (tenants.Count == 0) return HealthCheckResult.Healthy("No tenant overrides the scoring app URL.");

        var problems = new List<string>();
        var reachable = new Dictionary<string, string?>();
        var client = httpClientFactory.CreateClient(SystemHealthRegistration.HttpClientName);
        foreach (var tenant in tenants)
        {
            if (!IsValid(tenant.Url))
            {
                problems.Add($"{tenant.Name}: '{tenant.Url}' is not an absolute http(s) URL");
                continue;
            }
            if (!reachable.TryGetValue(tenant.Url, out var failure))
            {
                failure = reachable.Count >= MaxUrlsProbed ? null : await ProbeAsync(client, tenant.Url, cancellationToken);
                reachable[tenant.Url] = failure;
            }
            if (failure is not null) problems.Add($"{tenant.Name}: {tenant.Url} {failure}");
        }
        return problems.Count == 0
            ? HealthCheckResult.Healthy($"{tenants.Count} tenant scoring app URL(s) valid and reachable.")
            : HealthCheckResult.Degraded(string.Join("; ", problems) + ".");
    }

    public static bool IsValid(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    private static async Task<string?> ProbeAsync(HttpClient client, string url, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            return response.IsSuccessStatusCode ? null : $"answered {(int)response.StatusCode}";
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return $"is unreachable ({exception.Message})";
        }
    }
}

internal static class PublicUrls
{
    public static bool TryGetBase(string? configured, out Uri baseUri)
    {
        baseUri = null!;
        if (string.IsNullOrWhiteSpace(configured)) return false;
        var text = configured.EndsWith('/') ? configured : configured + "/";
        if (!Uri.TryCreate(text, UriKind.Absolute, out var parsed)) return false;
        baseUri = parsed;
        return true;
    }
}

internal static class StorageProbe
{
    public static HealthCheckResult Check(string directory, long minimumFreeBytes)
    {
        if (!Directory.Exists(directory)) return HealthCheckResult.Degraded($"{directory} does not exist.");
        var probe = Path.Combine(directory, $".health-{Guid.NewGuid():N}");
        try
        {
            File.WriteAllText(probe, "");
            File.Delete(probe);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return HealthCheckResult.Degraded($"{directory} is not writable: {exception.Message}");
        }
        var free = new DriveInfo(Path.GetFullPath(directory)).AvailableFreeSpace;
        return free < minimumFreeBytes
            ? HealthCheckResult.Degraded($"{directory} is writable, but only {FormatBytes(free)} is free.")
            : HealthCheckResult.Healthy($"{directory} is writable; {FormatBytes(free)} free.");
    }

    private static string FormatBytes(long bytes) => bytes >= 1L << 30 ? $"{bytes / (double)(1L << 30):0.0} GiB" : $"{bytes / (double)(1L << 20):0} MiB";
}

internal static class DatabaseScalar
{
    // Raw ADO.NET rather than SqlQueryRaw, so the scalar's type comes straight from the driver.
    public static async Task<object?> QueryAsync(ApplicationDbContext db, string sql, CancellationToken cancellationToken)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = sql;
            return await command.ExecuteScalarAsync(cancellationToken);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
