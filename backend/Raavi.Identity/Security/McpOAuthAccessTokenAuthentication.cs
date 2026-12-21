using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenIddict.Validation.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Configuration;
using Raavi.Identity.Domain;
using Raavi.Identity.Persistence;
using Raavi.Infrastructure.Http;

namespace Raavi.Identity.Security;

/// <summary>Bearer MCP OAuth JWT on the tenant host (ADR-060 Phase 11c minimal for API auth).</summary>
public sealed class McpOAuthAccessTokenAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IdentityDbContext db,
    ITenantContext tenantContext,
    IOptions<McpOAuthOptions> oauth)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = McpOAuth.McpOAuthOpenIddictExtensions.McpOAuthAccessTokenScheme;
    private const string BearerPrefix = "Bearer ";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!oauth.Value.Enabled || Context.GetHostKind() != RaaviHostKind.Tenant)
        {
            return AuthenticateResult.NoResult();
        }

        string header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith(BearerPrefix, StringComparison.Ordinal) || header.Length <= BearerPrefix.Length)
        {
            return AuthenticateResult.NoResult();
        }

        var raw = header[BearerPrefix.Length..].Trim();
        if (string.IsNullOrEmpty(raw) || raw.Count(c => c == '.') < 2)
        {
            return AuthenticateResult.NoResult();
        }

        var validation = await Context.AuthenticateAsync(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme).ConfigureAwait(false);
        if (!validation.Succeeded || validation.Principal is null)
        {
            return AuthenticateResult.NoResult();
        }

        if (!tenantContext.IsResolved)
        {
            return AuthenticateResult.Fail("Tenant is not resolved.");
        }

        var tenantId = tenantContext.Tenant.TenantId;
        var userIdText = validation.Principal.FindFirst(Claims.Subject)?.Value;
        if (!Guid.TryParse(userIdText, out var userId))
        {
            return AuthenticateResult.Fail("Invalid token subject.");
        }

        var clientId = validation.Principal.FindFirst("raavi:mcp_oauth_client_id")?.Value;
        if (string.IsNullOrEmpty(clientId))
        {
            return AuthenticateResult.Fail("Invalid MCP OAuth token.");
        }

        var client = await db.McpOAuthClients
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.ClientId == clientId && c.TenantId == tenantId && !c.Disabled, Context.RequestAborted)
            .ConfigureAwait(false);
        if (client is null)
        {
            return AuthenticateResult.Fail("OAuth client is not registered for this workspace.");
        }

        var isMember = await db.Members
            .AsNoTracking()
            .AnyAsync(m => m.UserId == userId && m.TenantId == tenantId && m.Status == MembershipStatus.Active, Context.RequestAborted)
            .ConfigureAwait(false);
        if (!isMember)
        {
            return AuthenticateResult.Fail("Token owner is not an active member of this workspace.");
        }

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, Context.RequestAborted).ConfigureAwait(false);
        if (user is null || user.Status != UserStatus.Active)
        {
            return AuthenticateResult.Fail("Token owner is not an active user.");
        }

        var identity = new ClaimsIdentity(SchemeName);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, userId.ToString()));
        identity.AddClaim(new Claim(ClaimTypes.Name, user.DisplayName));
        identity.AddClaim(new Claim(RaaviPolicies.ActorTypeClaim, "user"));
        identity.AddClaim(new Claim("raavi:mcp_oauth_client_id", clientId));

        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }
}