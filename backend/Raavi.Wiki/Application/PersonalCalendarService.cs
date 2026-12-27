using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record PersonalCalendarLinkDto(string Provider, string CalendarEmail, DateTimeOffset ConnectedAt);

public sealed class PersonalCalendarService(
    WikiDbContext db,
    WikiAuthorizer authz,
    IDataProtectionProvider protection,
    ITenantContext tenant,
    IOptions<OutlookCalendarOptions> outlookOpts,
    IOptions<GoogleCalendarOptions> googleOpts,
    IHttpClientFactory clients)
{
    private const string ProtectorPurpose = "PersonalCalendarLink";
    private const string OAuthStatePurpose = "PersonalCalendarOAuthState";
    private const string OutlookOAuthScopes = "Calendars.Read Tasks.ReadWrite offline_access";
    private static readonly TimeSpan StateExpiry = TimeSpan.FromMinutes(10);

    // ── Provider availability ─────────────────────────────────────────────

    public sealed record ProvidersDto(bool OutlookEnabled, bool GoogleEnabled);

    public ProvidersDto GetProviders() => new(outlookOpts.Value.Enabled, googleOpts.Value.Enabled);

    // ── List connections ──────────────────────────────────────────────────

    public async Task<IReadOnlyList<PersonalCalendarLinkDto>> ListAsync(CancellationToken ct)
    {
        var current = await authz.PrincipalAsync(ct).ConfigureAwait(false);
        return await db.PersonalCalendarLinks.AsNoTracking()
            .Where(l => l.UserId == current.UserId)
            .OrderBy(l => l.Provider)
            .Select(l => new PersonalCalendarLinkDto(l.Provider, l.CalendarEmail, l.ConnectedAt))
            .ToListAsync(ct).ConfigureAwait(false);
    }

    // ── Authorize URLs ────────────────────────────────────────────────────

    public Result<string> GetOutlookAuthorizeUrl(string redirectUri)
    {
        var opts = outlookOpts.Value;
        if (!opts.Enabled)
        {
            return Result<string>.Failure(new Error("calendar.outlook_disabled", "Outlook integration is not configured.", ErrorKind.Validation));
        }

        var state = CreateState(redirectUri);
        var scopes = Uri.EscapeDataString(OutlookOAuthScopes);
        var uri = $"https://login.microsoftonline.com/{opts.TenantId}/oauth2/v2.0/authorize" +
                  $"?client_id={Uri.EscapeDataString(opts.ClientId!)}" +
                  $"&response_type=code" +
                  $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
                  $"&scope={scopes}" +
                  $"&state={Uri.EscapeDataString(state)}" +
                  $"&prompt=select_account";
        return Result<string>.Success(uri);
    }

    public Result<string> GetGoogleAuthorizeUrl(string redirectUri)
    {
        var opts = googleOpts.Value;
        if (!opts.Enabled)
        {
            return Result<string>.Failure(new Error("calendar.google_disabled", "Google Calendar integration is not configured.", ErrorKind.Validation));
        }

        var state = CreateState(redirectUri);
        var scopes = Uri.EscapeDataString("https://www.googleapis.com/auth/calendar https://www.googleapis.com/auth/tasks");
        var uri = "https://accounts.google.com/o/oauth2/v2/auth" +
                  $"?client_id={Uri.EscapeDataString(opts.ClientId!)}" +
                  $"&response_type=code" +
                  $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
                  $"&scope={scopes}" +
                  $"&state={Uri.EscapeDataString(state)}" +
                  $"&access_type=offline" +
                  $"&prompt=consent";
        return Result<string>.Success(uri);
    }

    // ── Callbacks ─────────────────────────────────────────────────────────

    public async Task<Result<PersonalCalendarLinkDto>> HandleOutlookCallbackAsync(string code, string state, string redirectUri, CancellationToken ct)
    {
        if (!ValidateState(state, redirectUri))
        {
            return Result<PersonalCalendarLinkDto>.Failure(new Error("calendar.invalid_state", "OAuth state mismatch.", ErrorKind.Validation));
        }

        var opts = outlookOpts.Value;
        var tokenUrl = $"https://login.microsoftonline.com/{opts.TenantId}/oauth2/v2.0/token";
        var body = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = opts.ClientId!,
            ["client_secret"] = opts.ClientSecret!,
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
            ["scope"] = OutlookOAuthScopes,
        };

        var tokens = await ExchangeCodeAsync(tokenUrl, body, ct).ConfigureAwait(false);
        if (tokens is null)
        {
            return Result<PersonalCalendarLinkDto>.Failure(new Error("calendar.token_exchange_failed", "Failed to exchange authorization code.", ErrorKind.Validation));
        }

        var email = await GetOutlookEmailAsync(tokens.AccessToken, ct).ConfigureAwait(false) ?? string.Empty;
        return await UpsertLinkAsync("outlook", email, tokens, ct).ConfigureAwait(false);
    }

    public async Task<Result<PersonalCalendarLinkDto>> HandleGoogleCallbackAsync(string code, string state, string redirectUri, CancellationToken ct)
    {
        if (!ValidateState(state, redirectUri))
        {
            return Result<PersonalCalendarLinkDto>.Failure(new Error("calendar.invalid_state", "OAuth state mismatch.", ErrorKind.Validation));
        }

        var opts = googleOpts.Value;
        const string tokenUrl = "https://oauth2.googleapis.com/token";
        var body = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = opts.ClientId!,
            ["client_secret"] = opts.ClientSecret!,
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
        };

        var tokens = await ExchangeCodeAsync(tokenUrl, body, ct).ConfigureAwait(false);
        if (tokens is null)
        {
            return Result<PersonalCalendarLinkDto>.Failure(new Error("calendar.token_exchange_failed", "Failed to exchange authorization code.", ErrorKind.Validation));
        }

        var email = await GetGoogleEmailAsync(tokens.AccessToken, ct).ConfigureAwait(false) ?? string.Empty;
        return await UpsertLinkAsync("google", email, tokens, ct).ConfigureAwait(false);
    }

    // ── Disconnect ────────────────────────────────────────────────────────

    public async Task<Result> DisconnectAsync(string provider, CancellationToken ct)
    {
        var current = await authz.PrincipalAsync(ct).ConfigureAwait(false);
        var link = await db.PersonalCalendarLinks.FirstOrDefaultAsync(l => l.UserId == current.UserId && l.Provider == provider, ct).ConfigureAwait(false);
        if (link is null)
        {
            return Result.Success();
        }

        db.PersonalCalendarLinks.Remove(link);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    // ── Token refresh (called by overlay sources) ─────────────────────────

    public async Task<string?> GetValidAccessTokenAsync(Guid userId, string provider, CancellationToken ct)
    {
        var link = await db.PersonalCalendarLinks.FirstOrDefaultAsync(l => l.UserId == userId && l.Provider == provider, ct).ConfigureAwait(false);
        if (link is null)
        {
            return null;
        }

        var protector = protection.CreateProtector(ProtectorPurpose);
        string accessToken;
        string refreshToken;
        try
        {
            accessToken = protector.Unprotect(link.ProtectedAccessToken);
            refreshToken = protector.Unprotect(link.ProtectedRefreshToken);
        }
        catch
        {
            return null;
        }

        if (link.ExpiresAt > DateTimeOffset.UtcNow.AddMinutes(5))
        {
            return accessToken;
        }

        // Token expired — refresh
        Dictionary<string, string> body;
        string tokenUrl;
        if (provider == "outlook")
        {
            tokenUrl = $"https://login.microsoftonline.com/{outlookOpts.Value.TenantId}/oauth2/v2.0/token";
            body = new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["client_id"] = outlookOpts.Value.ClientId!,
                ["client_secret"] = outlookOpts.Value.ClientSecret!,
                ["refresh_token"] = refreshToken,
                ["scope"] = OutlookOAuthScopes,
            };
        }
        else
        {
            tokenUrl = "https://oauth2.googleapis.com/token";
            body = new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["client_id"] = googleOpts.Value.ClientId!,
                ["client_secret"] = googleOpts.Value.ClientSecret!,
                ["refresh_token"] = refreshToken,
            };
        }

        var tokens = await ExchangeCodeAsync(tokenUrl, body, ct).ConfigureAwait(false);
        if (tokens is null)
        {
            db.PersonalCalendarLinks.Remove(link);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return null;
        }

        link.ProtectedAccessToken = protector.Protect(tokens.AccessToken);
        if (!string.IsNullOrEmpty(tokens.RefreshToken))
        {
            link.ProtectedRefreshToken = protector.Protect(tokens.RefreshToken);
        }

        link.ExpiresAt = tokens.ExpiresAt;
        link.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return tokens.AccessToken;
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    private sealed record OAuthTokens(string AccessToken, string? RefreshToken, DateTimeOffset ExpiresAt);

    private async Task<OAuthTokens?> ExchangeCodeAsync(string tokenUrl, Dictionary<string, string> body, CancellationToken ct)
    {
        try
        {
            var client = clients.CreateClient();
            using var req = new HttpRequestMessage(HttpMethod.Post, tokenUrl)
            {
                Content = new FormUrlEncodedContent(body),
            };
            req.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
            using var resp = await client.SendAsync(req, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return null;
            }

            await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            var root = doc.RootElement;
            if (!root.TryGetProperty("access_token", out var at))
            {
                return null;
            }

            var accessToken = at.GetString() ?? string.Empty;
            var refreshToken = root.TryGetProperty("refresh_token", out var rt) ? rt.GetString() : null;
            var expiresIn = root.TryGetProperty("expires_in", out var ei) ? ei.GetInt32() : 3600;
            return new OAuthTokens(accessToken, refreshToken, DateTimeOffset.UtcNow.AddSeconds(expiresIn - 60));
        }
        catch
        {
            return null;
        }
    }

    private async Task<string?> GetOutlookEmailAsync(string accessToken, CancellationToken ct)
    {
        try
        {
            var client = clients.CreateClient();
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://graph.microsoft.com/v1.0/me?$select=mail,userPrincipalName");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            req.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
            using var resp = await client.SendAsync(req, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return null;
            }

            await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            var root = doc.RootElement;
            return (root.TryGetProperty("mail", out var mail) ? mail.GetString() : null)
                ?? (root.TryGetProperty("userPrincipalName", out var upn) ? upn.GetString() : null);
        }
        catch
        {
            return null;
        }
    }

    private async Task<string?> GetGoogleEmailAsync(string accessToken, CancellationToken ct)
    {
        try
        {
            var client = clients.CreateClient();
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://www.googleapis.com/oauth2/v2/userinfo?fields=email");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            req.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
            using var resp = await client.SendAsync(req, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return null;
            }

            await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            return doc.RootElement.TryGetProperty("email", out var e) ? e.GetString() : null;
        }
        catch
        {
            return null;
        }
    }

    private async Task<Result<PersonalCalendarLinkDto>> UpsertLinkAsync(string provider, string email, OAuthTokens tokens, CancellationToken ct)
    {
        var current = await authz.PrincipalAsync(ct).ConfigureAwait(false);
        var protector = protection.CreateProtector(ProtectorPurpose);
        var now = DateTimeOffset.UtcNow;

        var existing = await db.PersonalCalendarLinks.FirstOrDefaultAsync(l => l.UserId == current.UserId && l.Provider == provider, ct).ConfigureAwait(false);
        if (existing is not null)
        {
            existing.CalendarEmail = email;
            existing.ProtectedAccessToken = protector.Protect(tokens.AccessToken);
            if (!string.IsNullOrEmpty(tokens.RefreshToken))
            {
                existing.ProtectedRefreshToken = protector.Protect(tokens.RefreshToken);
            }

            existing.ExpiresAt = tokens.ExpiresAt;
            existing.UpdatedAt = now;
        }
        else
        {
            db.PersonalCalendarLinks.Add(new PersonalCalendarLink
            {
                Id = Guid.NewGuid(),
                TenantId = tenant.Tenant.TenantId,
                UserId = current.UserId,
                Provider = provider,
                CalendarEmail = email,
                ProtectedAccessToken = protector.Protect(tokens.AccessToken),
                ProtectedRefreshToken = protector.Protect(tokens.RefreshToken ?? string.Empty),
                ExpiresAt = tokens.ExpiresAt,
                ConnectedAt = now,
                UpdatedAt = now,
            });
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<PersonalCalendarLinkDto>.Success(new PersonalCalendarLinkDto(provider, email, now));
    }

    private string CreateState(string redirectUri)
    {
        var payload = $"{redirectUri}|{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
        var protector = protection.CreateProtector(OAuthStatePurpose).ToTimeLimitedDataProtector();
        return protector.Protect(payload, StateExpiry);
    }

    private bool ValidateState(string state, string expectedRedirectUri)
    {
        try
        {
            var protector = protection.CreateProtector(OAuthStatePurpose).ToTimeLimitedDataProtector();
            var payload = protector.Unprotect(state);
            var sep = payload.LastIndexOf('|');
            if (sep < 0)
            {
                return false;
            }

            var uri = payload[..sep];
            return string.Equals(uri, expectedRedirectUri, StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }
}
