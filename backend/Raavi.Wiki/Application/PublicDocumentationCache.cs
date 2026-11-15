namespace Raavi.Wiki.Application;

public static class PublicDocumentationCacheKeys
{
    public static string PortalConfig(string spaceKey, long portalRevision) => $"pub:portal:{spaceKey}:pr{portalRevision}";

    public static string Page(string spaceKey, string slug, Guid versionId, long portalRevision, int settingsRevision) =>
        $"pub:page:{spaceKey}:{slug}:v{versionId:N}:pr{portalRevision}:s{settingsRevision}";

    public static string Navigation(string spaceKey, long portalRevision) => $"pub:nav:{spaceKey}:pr{portalRevision}";
}
