using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Editor;

/// <summary>Merges installation <c>Raavi:Links:PathRewrites</c> with per-tenant rows for the current request.</summary>
public sealed class LinkPathRewriteCatalog(WikiDbContext db, IConfiguration configuration)
{
    private Task<IReadOnlyList<LinkPathRewrites.Rule>>? _rules;

    public Task<IReadOnlyList<LinkPathRewrites.Rule>> RulesAsync(CancellationToken cancellationToken = default) =>
        _rules ??= LoadAsync(cancellationToken);

    public async Task<(bool Matched, string Absolute)> TryRewriteAsync(string href, CancellationToken cancellationToken = default)
    {
        var rules = await RulesAsync(cancellationToken).ConfigureAwait(false);
        var ok = LinkPathRewrites.TryRewrite(rules, href, out var absolute);
        return (ok, absolute);
    }

    public async Task<bool> IsConfiguredPathAsync(string href, CancellationToken cancellationToken = default)
    {
        var rules = await RulesAsync(cancellationToken).ConfigureAwait(false);
        return LinkPathRewrites.TryRewrite(rules, href, out _);
    }

    private async Task<IReadOnlyList<LinkPathRewrites.Rule>> LoadAsync(CancellationToken cancellationToken)
    {
        var globals = LinkPathRewrites.RulesFromConfiguration(configuration);
        var tenant = await db.TenantPathLinkRewrites.AsNoTracking()
            .OrderBy(r => r.SortOrder)
            .ThenBy(r => r.Prefix)
            .Select(r => new LinkPathRewrites.Rule(r.Prefix, r.BaseUrl))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return LinkPathRewrites.MergeAndSort(globals, tenant);
    }
}