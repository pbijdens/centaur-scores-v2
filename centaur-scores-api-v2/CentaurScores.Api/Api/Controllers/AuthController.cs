using CentaurScores.Api.Application;
using CentaurScores.Api.Contracts;
using CentaurScores.Api.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CentaurScores.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService authService, ApplicationDbContext db, ITenantContext tenantContext) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.AuthenticateAsync(request, cancellationToken);
        return result is null ? Unauthorized(new ApiError("INVALID_CREDENTIALS", "Invalid username or password.")) : Ok(new { token = result.Token, expiresAt = result.ExpiresAt, account = new { result.Account.Id, result.Account.Username, result.Account.DisplayName, result.Account.Email } });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(item => item.Id == tenantContext.AccountId, cancellationToken);
        if (account is null) return NotFound();
        var authorizedForTenants = await authService.GetAuthorizedTenantsAsync(account.Id, cancellationToken);
        // mustChangePassword: the seeded default account still has its well-known password (see DefaultAccount).
        return Ok(new { account.Id, account.Username, account.DisplayName, account.Email, Authorization = account.Authorization.ToString(), AuthorizedForTenants = authorizedForTenants, MustChangePassword = DefaultAccount.UsesDefaultPassword(account) });
    }

    [Authorize]
    [HttpPost("select-tenant")]
    public async Task<IActionResult> SelectTenant(SelectTenantRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.SelectTenantAsync(tenantContext.AccountId, request.TenantId, tenantContext.TokenExpiresAtUtc, cancellationToken);
        return result is null
            ? StatusCode(StatusCodes.Status403Forbidden, new ApiError("TENANT_NOT_AUTHORIZED", "You are not authorized for this tenant."))
            : Ok(new { token = result.Token, expiresAt = result.ExpiresAt, account = new { result.Account.Id, result.Account.Username, result.Account.DisplayName, result.Account.Email } });
    }

    [Authorize]
    [HttpPut("me")]
    public async Task<IActionResult> UpdateProfile(UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.SingleOrDefaultAsync(item => item.Id == tenantContext.AccountId, cancellationToken);
        if (account is null) return NotFound();
        account.DisplayName = request.DisplayName;
        account.Email = request.Email;
        await db.SaveChangesAsync(cancellationToken);
        return Ok(new { account.Id, account.Username, account.DisplayName, account.Email, Authorization = account.Authorization.ToString() });
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.SingleOrDefaultAsync(item => item.Id == tenantContext.AccountId, cancellationToken);
        if (account is null) return NotFound();
        if (!Passwords.Verify(request.CurrentPassword, account.PasswordHash)) return BadRequest(new ApiError("CURRENT_PASSWORD_INVALID", "Current password is incorrect."));
        if (string.IsNullOrWhiteSpace(request.NewPassword)) return BadRequest(new ApiError("NEW_PASSWORD_REQUIRED", "New password is required."));
        // Mostly for the forced change of the default account's password: "changing" it to the same value would not end that.
        if (request.NewPassword == request.CurrentPassword) return BadRequest(new ApiError("NEW_PASSWORD_UNCHANGED", "The new password must differ from the current one."));
        account.PasswordHash = Passwords.Hash(request.NewPassword);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}