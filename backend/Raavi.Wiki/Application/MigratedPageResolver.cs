using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Integrations;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Common;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed class MigratedPageResolver(
    WikiDbContext db,
    IPermissionEvaluator authz,
    ITenantUrlResolver urls,
    ITenantContext tenant) : IMigratedPageResolver
{
    private static readonly Error NotFound = new("migrated_page.not_found", "No migrated page was found for that Confluence id.", ErrorKind.NotFound);

    public Task<Result<MigratedPageInfo>> ResolveBySourceAsync(string sourceSystem, string sourceContentId, CancellationToken cancellationToken) =>
        ResolveCoreAsync(sourceSystem, sourceContentId, requireView: true, cancellationToken);

    public Task<Result<MigratedPageInfo>> ResolveBySourceForIntegrationAsync(string sourceSystem, string sourceContentId, CancellationToken cancellationToken) =>
        ResolveCoreAsync(sourceSystem, sourceContentId, requireView: false, cancellationToken);

    private async Task<Result<MigratedPageInfo>> ResolveCoreAsync(string sourceSystem, string sourceContentId, bool requireView, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sourceSystem) || string.IsNullOrWhiteSpace(sourceContentId))
        {
            return Result<MigratedPageInfo>.Failure(new Error("migrated_page.invalid", "Source system and content id are required.", ErrorKind.Validation));
        }

        var row = await (
            from n in db.Nodes.AsNoTracking()
            join s in db.Spaces.AsNoTracking() on n.SpaceId equals s.Id
            where n.SourceSystem == sourceSystem && n.SourceId == sourceContentId && n.ContentType == "page"
            select new { n.Id, n.Title, s.Key }).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            return Result<MigratedPageInfo>.Failure(NotFound);
        }

        if (requireView)
        {
            var decision = await authz.AuthorizeAsync(new ResourceRef(PermissionScope.Content, ContentId: row.Id, ContentType: "page"), PermissionAction.View, cancellationToken).ConfigureAwait(false);
            if (!decision.IsAllowed)
            {
                return Result<MigratedPageInfo>.Failure(NotFound);
            }
        }

        var baseUrl = await urls.GetCanonicalUrlAsync(tenant.Tenant.TenantId, cancellationToken).ConfigureAwait(false);
        var canonical = baseUrl is null
            ? string.Empty
            : $"{baseUrl.ToString().TrimEnd('/')}/spaces/{row.Key}/pages/{row.Id:D}";
        return Result<MigratedPageInfo>.Success(new MigratedPageInfo(row.Id, row.Key, row.Title, canonical));
    }
}