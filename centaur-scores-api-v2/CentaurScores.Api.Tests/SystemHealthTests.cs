using CentaurScores.Api.Application;
using CentaurScores.Api.Contracts;
using CentaurScores.Api.Controllers;
using CentaurScores.Api.Domain;
using CentaurScores.Api.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using System.Net.Security;
using System.Security.Claims;

namespace CentaurScores.Api.Tests;

public sealed class SystemHealthTests
{
    private static readonly DateTimeOffset CheckedAt = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Project_maps_statuses_and_keeps_details_for_privileged_callers()
    {
        var report = Report(
            ("database", HealthStatus.Healthy, "Connected.", []),
            ("jwt-secret", HealthStatus.Unhealthy, "Jwt:Secret is still the example value.", [SystemHealthService.SensitiveTag]),
            ("log-directory", HealthStatus.Degraded, "Low disk.", []));

        var projected = SystemHealthService.Project(report, HealthAccess.Details, "1.0.0+abc", CheckedAt);

        Assert.Equal("failed", projected.Status);
        Assert.Equal("1.0.0+abc", projected.Version);
        Assert.True(projected.DetailsIncluded);
        Assert.Equal(["database", "jwt-secret", "log-directory"], projected.Checks.Select(check => check.Name));
        Assert.Equal(["ok", "failed", "degraded"], projected.Checks.Select(check => check.Status));
        Assert.Equal("Jwt:Secret is still the example value.", projected.Checks[1].Detail);
        Assert.NotNull(projected.Checks[0].DurationMs);
    }

    [Theory]
    [InlineData(HealthAccess.Anonymous)]
    [InlineData(HealthAccess.Version)]
    public void Project_hides_details_and_leaves_sensitive_checks_out_entirely_without_details(HealthAccess access)
    {
        var report = Report(
            ("database", HealthStatus.Healthy, "Connected.", []),
            ("jwt-secret", HealthStatus.Healthy, "Fine.", [SystemHealthService.SensitiveTag]),
            ("default-admin-password", HealthStatus.Unhealthy, "Default password.", [SystemHealthService.SensitiveTag]),
            ("log-directory", HealthStatus.Healthy, "/var/log", []));

        var projected = SystemHealthService.Project(report, access, "1.0.0", CheckedAt);

        Assert.False(projected.DetailsIncluded);
        Assert.Equal(["database", "log-directory"], projected.Checks.Select(check => check.Name));
        // The failing sensitive check does not leak through the overall status (and so the HTTP status code) either.
        Assert.Equal("ok", projected.Status);
        Assert.Equal(access == HealthAccess.Anonymous ? null : "1.0.0", projected.Version);
        Assert.All(projected.Checks, check => Assert.Null(check.Detail));
        Assert.All(projected.Checks, check => Assert.Null(check.DurationMs));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("development-secret-change-this-to-a-long-random-value", false)]
    [InlineData("replace-with-at-least-32-random-characters", false)]
    [InlineData("too-short", false)]
    [InlineData("0123456789abcdef0123456789abcdef", true)]
    public void Jwt_secret_check_rejects_missing_placeholder_and_short_secrets(string? secret, bool healthy)
    {
        Assert.Equal(healthy ? HealthStatus.Healthy : HealthStatus.Unhealthy, JwtSecretHealthCheck.Evaluate(secret).Status);
    }

    [Fact]
    public async Task Default_admin_password_check_fails_until_the_password_is_changed()
    {
        await using var fixture = await DbFixture.CreateAsync();
        var tenant = new Tenant { Id = Guid.NewGuid(), Name = "Root" };
        var account = new Account { Id = Guid.NewGuid(), TenantId = tenant.Id, Username = "centaurscores", PasswordHash = Passwords.Hash("centaurscores"), Authorization = AuthorizationProfile.Administrator };
        fixture.Db.Tenants.Add(tenant);
        fixture.Db.Accounts.Add(account);
        await fixture.Db.SaveChangesAsync();
        var check = new DefaultAdminPasswordHealthCheck(fixture.Db);

        Assert.Equal(HealthStatus.Unhealthy, (await check.CheckHealthAsync(new HealthCheckContext())).Status);

        account.PasswordHash = Passwords.Hash("something-else");
        await fixture.Db.SaveChangesAsync();
        Assert.Equal(HealthStatus.Healthy, (await check.CheckHealthAsync(new HealthCheckContext())).Status);
    }

    [Fact]
    public void Schema_check_fails_on_pending_and_on_unknown_migrations()
    {
        Assert.Equal(HealthStatus.Healthy, DatabaseSchemaHealthCheck.Evaluate(["a", "b"], ["a", "b"]).Status);
        Assert.Equal(HealthStatus.Unhealthy, DatabaseSchemaHealthCheck.Evaluate(["a", "b"], ["a"]).Status);
        Assert.Equal(HealthStatus.Unhealthy, DatabaseSchemaHealthCheck.Evaluate(["a"], ["a", "b"]).Status);
    }

    [Theory]
    [InlineData("8.4.3", HealthStatus.Healthy)]
    [InlineData("8.0.39", HealthStatus.Degraded)]
    [InlineData("10.11.6-MariaDB-0+deb12u1", HealthStatus.Healthy)]
    [InlineData("10.6.18-MariaDB", HealthStatus.Degraded)]
    [InlineData("11.8.2-MariaDB-1 from Debian", HealthStatus.Healthy)]
    [InlineData("garbage", HealthStatus.Degraded)]
    public void Database_version_check_compares_against_the_product_minimum(string version, HealthStatus expected)
    {
        Assert.Equal(expected, DatabaseServerVersionHealthCheck.Evaluate(version, new HealthOptions()).Status);
    }

    [Fact]
    public void Tls_check_degrades_near_expiry_and_fails_when_expired_or_untrusted()
    {
        var now = new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(HealthStatus.Healthy, TlsCertificateHealthCheck.Evaluate("h", now.AddDays(60), SslPolicyErrors.None, now, 14).Status);
        Assert.Equal(HealthStatus.Degraded, TlsCertificateHealthCheck.Evaluate("h", now.AddDays(5), SslPolicyErrors.None, now, 14).Status);
        Assert.Equal(HealthStatus.Unhealthy, TlsCertificateHealthCheck.Evaluate("h", now.AddDays(-1), SslPolicyErrors.None, now, 14).Status);
        Assert.Equal(HealthStatus.Unhealthy, TlsCertificateHealthCheck.Evaluate("h", now.AddDays(60), SslPolicyErrors.RemoteCertificateNameMismatch, now, 14).Status);
    }

    [Theory]
    [InlineData("https://scores.example.com/scores/", true)]
    [InlineData("http://192.168.1.10/scores/", true)]
    [InlineData("scores.example.com", false)]
    [InlineData("ftp://example.com/", false)]
    public void Scorekeeper_url_must_be_absolute_http_or_https(string url, bool valid)
    {
        Assert.Equal(valid, ScorekeeperUrlHealthCheck.IsValid(url));
    }

    [Fact]
    public async Task Access_is_details_for_root_administrators_and_the_token_version_for_other_sessions_and_anonymous_otherwise()
    {
        await using var fixture = await DbFixture.CreateAsync();
        var root = new Tenant { Id = Guid.NewGuid(), Name = "Root" };
        var club = new Tenant { Id = Guid.NewGuid(), Name = "Club", ParentTenantId = root.Id };
        var rootAdmin = new Account { Id = Guid.NewGuid(), TenantId = root.Id, Username = "root", PasswordHash = "x", Authorization = AuthorizationProfile.Administrator };
        var clubAdmin = new Account { Id = Guid.NewGuid(), TenantId = club.Id, Username = "club", PasswordHash = "x", Authorization = AuthorizationProfile.Administrator };
        var rootManager = new Account { Id = Guid.NewGuid(), TenantId = root.Id, Username = "manager", PasswordHash = "x", Authorization = AuthorizationProfile.Manager };
        fixture.Db.Tenants.AddRange(root, club);
        fixture.Db.Accounts.AddRange(rootAdmin, clubAdmin, rootManager);
        await fixture.Db.SaveChangesAsync();
        var service = new SystemHealthService(null!, new MemoryCache(new MemoryCacheOptions()), fixture.Db, Options.Create(new HealthOptions { Token = "monitor-token" }));

        Assert.Equal(HealthAccess.Details, await service.ResolveAccessAsync(User(rootAdmin), null, CancellationToken.None));
        Assert.Equal(HealthAccess.Version, await service.ResolveAccessAsync(User(clubAdmin), null, CancellationToken.None));
        Assert.Equal(HealthAccess.Version, await service.ResolveAccessAsync(User(rootManager), null, CancellationToken.None));
        Assert.Equal(HealthAccess.Anonymous, await service.ResolveAccessAsync(new ClaimsPrincipal(), null, CancellationToken.None));
        Assert.Equal(HealthAccess.Details, await service.ResolveAccessAsync(new ClaimsPrincipal(), "monitor-token", CancellationToken.None));
        Assert.Equal(HealthAccess.Anonymous, await service.ResolveAccessAsync(new ClaimsPrincipal(), "wrong", CancellationToken.None));
    }

    [Fact]
    public void Token_never_matches_when_none_is_configured()
    {
        Assert.False(SystemHealthService.TokenMatches(null, ""));
        Assert.False(SystemHealthService.TokenMatches("", ""));
        Assert.False(SystemHealthService.TokenMatches(null, "anything"));
    }

    [Fact]
    public async Task Profile_reports_mustChangePassword_until_the_default_password_is_changed_to_a_different_one()
    {
        await using var fixture = await DbFixture.CreateAsync();
        var tenant = new Tenant { Id = Guid.NewGuid(), Name = "Root" };
        var account = new Account { Id = Guid.NewGuid(), TenantId = tenant.Id, Username = DefaultAccount.Username, PasswordHash = Passwords.Hash(DefaultAccount.Password), Authorization = AuthorizationProfile.Administrator };
        fixture.Db.Tenants.Add(tenant);
        fixture.Db.Accounts.Add(account);
        await fixture.Db.SaveChangesAsync();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Secret"] = "test-secret-that-is-long-enough-for-jwt" }).Build();
        var controller = new AuthController(new AuthService(fixture.Db, configuration), fixture.Db, new AccountContext(account.Id));

        Assert.True(MustChangePassword(await controller.Me(CancellationToken.None)));

        var unchanged = await controller.ChangePassword(new ChangePasswordRequest(DefaultAccount.Password, DefaultAccount.Password), CancellationToken.None);
        Assert.Equal("NEW_PASSWORD_UNCHANGED", Assert.IsType<ApiError>(Assert.IsType<BadRequestObjectResult>(unchanged).Value).Code);
        Assert.True(MustChangePassword(await controller.Me(CancellationToken.None)));

        Assert.IsType<NoContentResult>(await controller.ChangePassword(new ChangePasswordRequest(DefaultAccount.Password, "a-new-password"), CancellationToken.None));
        Assert.False(MustChangePassword(await controller.Me(CancellationToken.None)));
    }

    [Fact]
    public void Only_the_seeded_account_name_counts_as_the_default_account()
    {
        var other = new Account { Username = "someone", PasswordHash = Passwords.Hash(DefaultAccount.Password) };
        Assert.False(DefaultAccount.UsesDefaultPassword(other));
    }

    private static bool MustChangePassword(IActionResult result)
    {
        var value = Assert.IsType<OkObjectResult>(result).Value!;
        return (bool)value.GetType().GetProperty("MustChangePassword")!.GetValue(value)!;
    }

    private sealed class AccountContext(Guid accountId) : ITenantContext
    {
        public Guid TenantId => Guid.Empty;
        public Guid AccountId { get; } = accountId;
        public bool IsAdministrator => true;
        public bool CanManage => true;
        public DateTime TokenExpiresAtUtc => DateTime.UtcNow.AddHours(4);
    }

    private static ClaimsPrincipal User(Account account) => new(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()), new Claim(ClaimTypes.Role, account.Authorization.ToString())], "test"));

    private static HealthReport Report(params (string Name, HealthStatus Status, string Description, string[] Tags)[] entries)
    {
        var dictionary = entries.ToDictionary(
            entry => entry.Name,
            entry => new HealthReportEntry(entry.Status, entry.Description, TimeSpan.FromMilliseconds(3), null, null, entry.Tags));
        return new HealthReport(dictionary, TimeSpan.FromMilliseconds(10));
    }

    private sealed class DbFixture : IAsyncDisposable
    {
        private readonly SqliteConnection connection;
        public ApplicationDbContext Db { get; }

        private DbFixture(SqliteConnection connection, ApplicationDbContext db)
        {
            this.connection = connection;
            Db = db;
        }

        public static async Task<DbFixture> CreateAsync()
        {
            var connection = new SqliteConnection("Filename=:memory:");
            await connection.OpenAsync();
            var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
            await db.Database.EnsureCreatedAsync();
            return new DbFixture(connection, db);
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
