namespace Raavi.Application.Abstractions.Content;

/// <summary>Rewrites stored hrefs using installation and tenant path/URL mappings (Wiki-owned rules).</summary>
public interface ILinkHrefRewriter
{
    Task<string?> RewriteAsync(string? href, CancellationToken cancellationToken = default);
}