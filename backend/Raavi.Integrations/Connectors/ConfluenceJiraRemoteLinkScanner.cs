using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Integrations;
using Raavi.Application.Integrations;
using Raavi.Integrations.Persistence;

namespace Raavi.Integrations.Connectors;

public sealed class ConfluenceJiraRemoteLinkScanner(
    IntegrationsDbContext db,
    JiraIssueClient jira,
    PageIssueLinkService links) : IConfluenceJiraRemoteLinkScanner
{
    public async Task<ConfluenceJiraRemoteScanResult> ScanAndImportAsync(
        Guid actorUserId,
        Guid jiraConnectorId,
        Uri confluenceBaseUrl,
        string sourceSystem,
        IReadOnlyDictionary<string, Guid> confluencePageIdToContentId,
        IReadOnlyList<string>? projectKeys,
        int maxIssues,
        CancellationToken cancellationToken)
    {
        if (confluencePageIdToContentId.Count == 0 || maxIssues <= 0)
        {
            return new ConfluenceJiraRemoteScanResult(0, 0, 0, 0, 0);
        }

        var connector = await db.IssueConnectors.AsNoTracking().FirstOrDefaultAsync(c => c.Id == jiraConnectorId && c.Kind == IssueConnectorKind.Jira, cancellationToken).ConfigureAwait(false);
        if (connector is null || !connector.Enabled)
        {
            return new ConfluenceJiraRemoteScanResult(0, 0, 0, 0, 0);
        }

        var jql = BuildJql(projectKeys);
        var pageMap = confluencePageIdToContentId;
        var issuesScanned = 0;
        var matched = 0;
        var linked = 0;
        var skipped = 0;
        var failed = 0;
        var startAt = 0;
        const int pageSize = 50;
        var pending = new Dictionary<Guid, HashSet<string>>(capacity: 64);

        while (issuesScanned < maxIssues)
        {
            var take = Math.Min(pageSize, maxIssues - issuesScanned);
            var page = await jira.SearchJqlAsync(connector, jql, startAt, take, cancellationToken).ConfigureAwait(false);
            if (!page.IsSuccess || page.Value.Issues.Count == 0)
            {
                break;
            }

            foreach (var hit in page.Value.Issues)
            {
                issuesScanned++;
                var remotes = await jira.ListRemoteLinksAsync(connector, hit.Key, cancellationToken).ConfigureAwait(false);
                if (!remotes.IsSuccess)
                {
                    continue;
                }

                foreach (var remote in remotes.Value)
                {
                    if (!ConfluencePageIdParser.UrlMatchesConfluenceHost(remote.Url, confluenceBaseUrl))
                    {
                        continue;
                    }

                    var pageId = ConfluencePageIdParser.FromUrl(remote.Url, remote.GlobalId);
                    if (string.IsNullOrWhiteSpace(pageId) || !pageMap.TryGetValue(pageId, out var contentId))
                    {
                        continue;
                    }

                    matched++;
                    if (!pending.TryGetValue(contentId, out var keys))
                    {
                        keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        pending[contentId] = keys;
                    }

                    keys.Add(hit.Key);
                }
            }

            startAt += page.Value.Issues.Count;
            if (startAt >= page.Value.Total || page.Value.Issues.Count < take)
            {
                break;
            }
        }

        foreach (var (contentId, keys) in pending)
        {
            var import = await links.ImportFromMigrationAsync(actorUserId, contentId, jiraConnectorId, [.. keys], cancellationToken).ConfigureAwait(false);
            linked += import.Linked;
            skipped += import.Skipped;
            failed += import.Failed;
        }

        _ = sourceSystem; // reserved for future Confluence REST outgoing-links pass
        return new ConfluenceJiraRemoteScanResult(issuesScanned, matched, linked, skipped, failed);
    }

    private static string BuildJql(IReadOnlyList<string>? projectKeys)
    {
        if (projectKeys is { Count: > 0 })
        {
            var keys = string.Join(", ", projectKeys.Select(k => $"\"{k.Replace("\"", string.Empty, StringComparison.Ordinal)}\""));
            return $"project in ({keys}) ORDER BY updated DESC";
        }

        return "updated >= -730d ORDER BY updated DESC";
    }
}