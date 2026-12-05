using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Migration;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Common;
using Raavi.Migration.Persistence;

namespace Raavi.Migration.Confluence;

public static class ConfluenceConnectionTokens
{
    public static string Purpose(Guid tenantId) => $"confluence-workspace:{tenantId:D}";
}

public sealed record UpdateConfluenceConnectionRequest(string? Url, string? Token);

/// <summary>Workspace Confluence connection + single-page fetch (read-only).</summary>
public sealed class ConfluencePageReader(
    MigrationDbContext db,
    SourceHostPolicy hostPolicy,
    IConfluenceSourceFactory sources,
    ITenantContext tenant,
    IDataProtectionProvider protection) : IConfluencePageReader
{
    private static readonly Error TokenRequired = new("confluence.token_required", "Provide an access token or configure Confluence under Administration → Migration.");
    private static readonly Error NotConfigured = new("confluence.not_configured", "Confluence is not configured for this workspace.");

    private IDataProtector Protector => protection.CreateProtector(ConfluenceConnectionTokens.Purpose(tenant.Tenant.TenantId));

    public async Task<ConfluenceConnectionInfo?> GetConnectionAsync(CancellationToken cancellationToken)
    {
        var row = await db.ConfluenceConnections.AsNoTracking().FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return row is null ? null : new ConfluenceConnectionInfo(row.BaseUrl, row.ProtectedToken is not null);
    }

    public async Task<Result<ConfluencePageImportResult>> FetchPageAsync(string pageUrl, string? accessToken, CancellationToken cancellationToken)
    {
        ConfluencePageUrlParser.Parsed parsed;
        try
        {
            parsed = ConfluencePageUrlParser.Parse(pageUrl);
        }
        catch (ConfluenceSourceException ex)
        {
            return Result<ConfluencePageImportResult>.Failure(new Error(ex.Code, ex.Message));
        }

        var connection = await db.ConfluenceConnections.AsNoTracking().FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var token = ResolveToken(accessToken, connection);
        if (token is null)
        {
            return Result<ConfluencePageImportResult>.Failure(TokenRequired);
        }

        Uri baseUrl;
        try
        {
            baseUrl = connection is not null && SameHost(connection.BaseUrl, parsed.BaseUrl)
                ? hostPolicy.Validate(connection.BaseUrl)
                : hostPolicy.Validate(parsed.BaseUrl.AbsoluteUri);
        }
        catch (ConfluenceSourceException ex)
        {
            return Result<ConfluencePageImportResult>.Failure(new Error(ex.Code, ex.Message));
        }

        try
        {
            using var source = sources.Create(baseUrl, token);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(45));
            _ = await source.DetectAsync(timeout.Token).ConfigureAwait(false);
            SourcePageContent content = parsed.ContentId is { } id
                ? await source.GetCurrentPageByIdAsync(id, timeout.Token).ConfigureAwait(false)
                : parsed.SpaceKey is { } sk && parsed.Title is { } title
                    ? await source.GetCurrentPageByTitleAsync(sk, title, timeout.Token).ConfigureAwait(false)
                    : throw new ConfluenceSourceException("confluence.url_unrecognized", "The page address is incomplete.");

            var system = SourceKeys.System(SourceKeys.Of(baseUrl));
            var converted = StorageFormatConverter.Convert(content.StorageFormatBody, new ConversionContext(tenant.Tenant.TenantId, system, content.SourceContentId, content.SpaceKey));
            var warnings = converted.Warnings.Select(w => w.Code).Distinct().ToList();
            return Result<ConfluencePageImportResult>.Success(new ConfluencePageImportResult(content.Title, converted.Doc.ToJsonString(), warnings));
        }
        catch (ConfluenceSourceException ex)
        {
            return Result<ConfluencePageImportResult>.Failure(new Error(ex.Code, ex.Message));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result<ConfluencePageImportResult>.Failure(new Error("source.timeout", "The source did not answer in time."));
        }
    }

    public async Task<Result<ConfluenceConnectionAdmin>> GetConnectionAdminAsync(CancellationToken cancellationToken)
    {
        var row = await db.ConfluenceConnections.AsNoTracking().FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return Result<ConfluenceConnectionAdmin>.Success(row is null ? new ConfluenceConnectionAdmin(string.Empty, false) : ToAdmin(row));
    }

    public async Task<Result<ConfluenceConnectionAdmin>> UpdateConnectionAdminAsync(string? url, string? token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return Result<ConfluenceConnectionAdmin>.Failure(new Error("confluence.url_required", "The Confluence base address is required."));
        }

        Uri baseUrl;
        try
        {
            baseUrl = hostPolicy.Validate(url);
        }
        catch (ConfluenceSourceException ex)
        {
            return Result<ConfluenceConnectionAdmin>.Failure(new Error(ex.Code, ex.Message));
        }

        var row = await db.ConfluenceConnections.FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return Result<ConfluenceConnectionAdmin>.Failure(TokenRequired);
            }

            row = TenantConfluenceConnection.Create(baseUrl.AbsoluteUri.TrimEnd('/') + "/", Protector.Protect(token.Trim()));
            db.ConfluenceConnections.Add(row);
        }
        else
        {
            var protectedToken = string.IsNullOrWhiteSpace(token) ? row.ProtectedToken : Protector.Protect(token.Trim());
            if (protectedToken is null)
            {
                return Result<ConfluenceConnectionAdmin>.Failure(TokenRequired);
            }

            row.Update(baseUrl.AbsoluteUri.TrimEnd('/') + "/", protectedToken);
        }

        if (!string.IsNullOrWhiteSpace(token))
        {
            try
            {
                using var source = sources.Create(baseUrl, token.Trim());
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(30));
                _ = await source.DetectAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (ConfluenceSourceException ex)
            {
                return Result<ConfluenceConnectionAdmin>.Failure(new Error(ex.Code, ex.Message));
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result<ConfluenceConnectionAdmin>.Success(ToAdmin(row));
    }

    private static ConfluenceConnectionAdmin ToAdmin(TenantConfluenceConnection row) =>
        new(row.BaseUrl, row.ProtectedToken is not null, row.LastDeltaSyncAt, row.ReadSyncSpaces(), row.ReadSyncKeyMap());

    private string? ResolveToken(string? accessToken, TenantConfluenceConnection? connection)
    {
        if (!string.IsNullOrWhiteSpace(accessToken))
        {
            return accessToken.Trim();
        }

        if (connection?.ProtectedToken is null)
        {
            return null;
        }

        try
        {
            return Protector.Unprotect(connection.ProtectedToken);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    private static bool SameHost(string configured, Uri parsed) =>
        Uri.TryCreate(configured, UriKind.Absolute, out var a) && string.Equals(a.Host, parsed.Host, StringComparison.OrdinalIgnoreCase);
}