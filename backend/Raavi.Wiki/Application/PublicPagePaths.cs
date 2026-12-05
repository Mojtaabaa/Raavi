namespace Raavi.Wiki.Application;

public static class PublicPagePaths
{
    /// <summary>Short anonymous URL path (SPA route <c>/p/{spaceKey}/{slug}</c>).</summary>
    public static string ShortPath(string spaceKey, string slug) => $"/p/{spaceKey.Trim()}/{slug.Trim()}";
}