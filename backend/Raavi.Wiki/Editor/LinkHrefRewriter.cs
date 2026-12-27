using Raavi.Application.Abstractions.Content;

namespace Raavi.Wiki.Editor;

public sealed class LinkHrefRewriter(LinkPathRewriteCatalog catalog) : ILinkHrefRewriter
{
    public async Task<string?> RewriteAsync(string? href, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(href))
        {
            return href;
        }

        var (matched, absolute) = await catalog.TryRewriteAsync(href, cancellationToken).ConfigureAwait(false);
        return matched ? absolute : href;
    }
}