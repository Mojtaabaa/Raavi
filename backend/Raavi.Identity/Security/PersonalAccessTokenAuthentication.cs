using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Identity.Domain;
using Raavi.Identity.Persistence;
using Raavi.Infrastructure.Http;

namespace Raavi.Identity.Security;

/// <summary>
/// Bearer PAT authentication on the tenant host.
/// The raw token is never stored; only its SHA-256 hex hash is compared.
/// </summary>
public sealed class PersonalAccessTokenAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IdentityDbContext db,
    ITenantContext tenantContext,
    IClock clock)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "PersonalAccessToken";
    private const string BearerPrefix = "Bearer ";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Context.GetHostKind() != RaaviHostKind.Tenant)
        {
            return AuthenticateResult.NoResult();
        }

        string header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith(BearerPrefix, StringComparison.Ordinal) || header.Length <= BearerPrefix.Length)
        {
            return AuthenticateResult.NoResult();
        }

        var raw = header[BearerPrefix.Length..].Trim();
        if (string.IsNullOrEmpty(raw) || raw.Count(c => c == '.') >= 2)
        {
            return AuthenticateResult.NoResult();
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
        var now = clock.UtcNow;

        if (!tenantContext.IsResolved)
        {
            return AuthenticateResult.NoResult();
        }

        var tenantId = tenantContext.Tenant.TenantId;
        var pat = await db.PersonalAccessTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.TokenHash == hash && p.TenantId == tenantId, Context.RequestAborted)
            .ConfigureAwait(false);

        if (pat is null || !pat.IsActive(now))
        {
            return AuthenticateResult.Fail("Invalid or expired token.");
        }

        // Check membership — the user must still be an active member.
        var isMember = await db.Members
            .AsNoTracking()
            .AnyAsync(m => m.UserId == pat.UserId && m.TenantId == tenantId && m.Status == MembershipStatus.Active, Context.RequestAborted)
            .ConfigureAwait(false);

        if (!isMember)
        {
            return AuthenticateResult.Fail("Token owner is not an active member of this tenant.");
        }

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == pat.UserId, Context.RequestAborted).ConfigureAwait(false);
        if (user is null || user.Status != UserStatus.Active)
        {
            return AuthenticateResult.Fail("Token owner is not an active user.");
        }

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, pat.UserId.ToString()),
                new Claim(ClaimTypes.Name, user.DisplayName),
                new Claim(RaaviPolicies.ActorTypeClaim, "user"),
                new Claim("raavi:pat_id", pat.Id.ToString()),
            ],
            SchemeName);

        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }
}
