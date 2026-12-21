using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Common;
using Raavi.Application.Configuration;
using Raavi.Domain.Common;
using Microsoft.Extensions.Options;
using Raavi.Identity.Domain;
using Raavi.Identity.Persistence;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Raavi.Identity.Application;

public sealed class McpOAuthClientService(
    IdentityDbContext db,
    ITenantContext tenantContext,
    IClock clock,
    IOpenIddictApplicationManager applications,
    IOptions<McpOAuthOptions> oauthOptions)
{
    public static readonly Error OAuthDisabled = new("mcp.oauth.disabled", "MCP OAuth is not enabled for this workspace.", ErrorKind.Unavailable);
    public static string BuildClientId(Guid tenantId, string slug) =>
        $"t.{tenantId:N}.{slug.Trim()}";

    public async Task<Result<IReadOnlyList<McpOAuthClientDto>>> ListAsync(CancellationToken ct)
    {
        if (!EnsureTenantAdmin().IsSuccess)
        {
            return Result<IReadOnlyList<McpOAuthClientDto>>.Failure(EnsureTenantAdmin().Error!);
        }

        var rows = await db.McpOAuthClients.AsNoTracking().OrderBy(c => c.DisplayName).ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<McpOAuthClientDto>>.Success(rows.Select(Map).ToList());
    }

    public async Task<Result<McpOAuthClientDto>> GetAsync(Guid id, CancellationToken ct)
    {
        if (!EnsureTenantAdmin().IsSuccess)
        {
            return Result<McpOAuthClientDto>.Failure(EnsureTenantAdmin().Error!);
        }

        var row = await db.McpOAuthClients.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct).ConfigureAwait(false);
        return row is null
            ? Result<McpOAuthClientDto>.Failure(NotFound())
            : Result<McpOAuthClientDto>.Success(Map(row));
    }

    public async Task<Result<McpOAuthClientDto>> CreateAsync(CreateMcpOAuthClientRequest req, CancellationToken ct)
    {
        if (!oauthOptions.Value.Enabled)
        {
            return Result<McpOAuthClientDto>.Failure(OAuthDisabled);
        }

        var gate = EnsureTenantAdmin();
        if (!gate.IsSuccess)
        {
            return Result<McpOAuthClientDto>.Failure(gate.Error!);
        }

        try
        {
            ValidateClientIdSlug(req.ClientIdSlug);
            McpOAuthClient.ValidateDisplayName(req.DisplayName);
            McpOAuthClient.ValidateRedirectUris(req.RedirectUris);
            ValidateScopes(req.AllowedScopes);
        }
        catch (DomainException ex)
        {
            return Result<McpOAuthClientDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }

        var tenantId = tenantContext.Tenant.TenantId;
        var clientId = BuildClientId(tenantId, req.ClientIdSlug);
        var exists = await db.McpOAuthClients.AnyAsync(c => c.ClientId == clientId, ct).ConfigureAwait(false);
        if (exists)
        {
            return Result<McpOAuthClientDto>.Failure(new Error("mcp.oauth.client_exists", "A client with this id already exists.", ErrorKind.Conflict));
        }

        var now = clock.UtcNow;
        var entity = McpOAuthClient.Create(tenantId, clientId, req.DisplayName, req.RedirectUris, req.AllowedScopes, now);
        db.McpOAuthClients.Add(entity);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        var sync = await SyncOpenIddictAsync(entity, ct).ConfigureAwait(false);
        if (!sync.IsSuccess)
        {
            db.McpOAuthClients.Remove(entity);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<McpOAuthClientDto>.Failure(sync.Error!);
        }

        entity.SetOpenIddictApplicationId(sync.Value!);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<McpOAuthClientDto>.Success(Map(entity));
    }

    public async Task<Result<McpOAuthClientDto>> UpdateAsync(Guid id, UpdateMcpOAuthClientRequest req, CancellationToken ct)
    {
        if (!oauthOptions.Value.Enabled)
        {
            return Result<McpOAuthClientDto>.Failure(OAuthDisabled);
        }

        var gate = EnsureTenantAdmin();
        if (!gate.IsSuccess)
        {
            return Result<McpOAuthClientDto>.Failure(gate.Error!);
        }

        try
        {
            McpOAuthClient.ValidateDisplayName(req.DisplayName);
            McpOAuthClient.ValidateRedirectUris(req.RedirectUris);
            ValidateScopes(req.AllowedScopes);
        }
        catch (DomainException ex)
        {
            return Result<McpOAuthClientDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }

        var entity = await db.McpOAuthClients.FirstOrDefaultAsync(c => c.Id == id, ct).ConfigureAwait(false);
        if (entity is null)
        {
            return Result<McpOAuthClientDto>.Failure(NotFound());
        }

        var now = clock.UtcNow;
        entity.Update(req.DisplayName, req.RedirectUris, req.AllowedScopes, now);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        var sync = await SyncOpenIddictAsync(entity, ct).ConfigureAwait(false);
        if (!sync.IsSuccess)
        {
            return Result<McpOAuthClientDto>.Failure(sync.Error!);
        }

        return Result<McpOAuthClientDto>.Success(Map(entity));
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        var gate = EnsureTenantAdmin();
        if (!gate.IsSuccess)
        {
            return Result.Failure(gate.Error!);
        }

        var entity = await db.McpOAuthClients.FirstOrDefaultAsync(c => c.Id == id, ct).ConfigureAwait(false);
        if (entity is null)
        {
            return Result.Failure(NotFound());
        }

        if (!string.IsNullOrEmpty(entity.OpenIddictApplicationId))
        {
            await applications.DeleteAsync(entity.OpenIddictApplicationId, ct).ConfigureAwait(false);
        }

        db.McpOAuthClients.Remove(entity);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<McpOAuthClient?> FindByClientIdAsync(string clientId, CancellationToken ct) =>
        await db.McpOAuthClients.AsNoTracking().FirstOrDefaultAsync(c => c.ClientId == clientId && !c.Disabled, ct).ConfigureAwait(false);

    private async Task<Result<string>> SyncOpenIddictAsync(McpOAuthClient entity, CancellationToken ct)
    {
        var descriptor = BuildDescriptor(entity);
        if (!string.IsNullOrEmpty(entity.OpenIddictApplicationId))
        {
            var existing = await applications.FindByIdAsync(entity.OpenIddictApplicationId, ct).ConfigureAwait(false);
            if (existing is not null)
            {
                await applications.UpdateAsync(existing, descriptor, ct).ConfigureAwait(false);
                return Result<string>.Success(entity.OpenIddictApplicationId);
            }
        }

        var app = await applications.FindByClientIdAsync(entity.ClientId, ct).ConfigureAwait(false);
        if (app is not null)
        {
            await applications.UpdateAsync(app, descriptor, ct).ConfigureAwait(false);
            return Result<string>.Success(await applications.GetIdAsync(app, ct).ConfigureAwait(false) ?? string.Empty);
        }

        await applications.CreateAsync(descriptor, ct).ConfigureAwait(false);
        var created = await applications.FindByClientIdAsync(entity.ClientId, ct).ConfigureAwait(false);
        var id = created is null ? null : await applications.GetIdAsync(created, ct).ConfigureAwait(false);
        return string.IsNullOrEmpty(id)
            ? Result<string>.Failure(new Error("mcp.oauth.openiddict", "Failed to register client.", ErrorKind.Unavailable))
            : Result<string>.Success(id);
    }

    internal static OpenIddictApplicationDescriptor BuildDescriptor(McpOAuthClient entity)
    {
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = entity.ClientId,
            DisplayName = entity.DisplayName,
            ClientType = ClientTypes.Public,
            ConsentType = ConsentTypes.Implicit,
        };
        foreach (var uri in entity.RedirectUris())
        {
            descriptor.RedirectUris.Add(new Uri(uri, UriKind.Absolute));
        }

        descriptor.Permissions.Add(Permissions.Endpoints.Authorization);
        descriptor.Permissions.Add(Permissions.Endpoints.Token);
        descriptor.Permissions.Add(Permissions.GrantTypes.AuthorizationCode);
        descriptor.Permissions.Add(Permissions.GrantTypes.RefreshToken);
        descriptor.Permissions.Add(Permissions.ResponseTypes.Code);
        descriptor.Permissions.Add(Permissions.Prefixes.Scope + Scopes.OpenId);
        descriptor.Permissions.Add(Permissions.Prefixes.Scope + Scopes.OfflineAccess);
        foreach (var scope in entity.AllowedScopes())
        {
            descriptor.Permissions.Add(Permissions.Prefixes.Scope + scope);
        }

        return descriptor;
    }

    private Result EnsureTenantAdmin()
    {
        if (!tenantContext.IsResolved)
        {
            return Result.Failure(new Error("tenant.required", "Tenant is required.", ErrorKind.Forbidden));
        }

        return Result.Success();
    }

    private static void ValidateClientIdSlug(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug) || slug.Length > 64)
        {
            throw new DomainException("mcp.oauth.client_id_invalid", "Client id slug is required (max 64 chars).");
        }

        foreach (var ch in slug)
        {
            if (!char.IsAsciiLetterOrDigit(ch) && ch is not ('-' or '_' or '.'))
            {
                throw new DomainException("mcp.oauth.client_id_invalid", "Client id slug may only contain letters, digits, '-', '_', or '.'.");
            }
        }
    }

    private static void ValidateScopes(IReadOnlyList<string> scopes)
    {
        if (scopes.Count == 0)
        {
            throw new DomainException("mcp.oauth.scopes_invalid", "At least one MCP profile scope is required.");
        }

        foreach (var scope in scopes)
        {
            if (!McpOAuthScopes.SupportedProfileScopes.Contains(scope, StringComparer.Ordinal))
            {
                throw new DomainException("mcp.oauth.scopes_invalid", $"Scope '{scope}' is not supported.");
            }
        }
    }

    private static Error NotFound() => new("mcp.oauth.client_not_found", "OAuth client not found.", ErrorKind.NotFound);

    private static McpOAuthClientDto Map(McpOAuthClient c) => new(
        c.Id,
        c.ClientId,
        c.DisplayName,
        c.RedirectUris(),
        c.AllowedScopes(),
        c.Disabled,
        c.CreatedFromDynamicRegistration,
        c.CreatedAt,
        c.UpdatedAt);
}

public sealed record McpOAuthClientDto(
    Guid Id,
    string ClientId,
    string DisplayName,
    IReadOnlyList<string> RedirectUris,
    IReadOnlyList<string> AllowedScopes,
    bool Disabled,
    bool CreatedFromDynamicRegistration,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CreateMcpOAuthClientRequest(string ClientIdSlug, string DisplayName, IReadOnlyList<string> RedirectUris, IReadOnlyList<string> AllowedScopes);

public sealed record UpdateMcpOAuthClientRequest(string DisplayName, IReadOnlyList<string> RedirectUris, IReadOnlyList<string> AllowedScopes);