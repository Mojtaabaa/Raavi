namespace Raavi.Application.Abstractions.Integrations;

public sealed record ConfluenceJiraRemoteScanResult(int IssuesScanned, int RemoteLinksMatched, int Linked, int Skipped, int Failed);

/// <summary>During Confluence migration: scan Jira remote links pointing at Confluence pageIds and import PageIssueLinks.</summary>
public interface IConfluenceJiraRemoteLinkScanner
{
    Task<ConfluenceJiraRemoteScanResult> ScanAndImportAsync(
        Guid actorUserId,
        Guid jiraConnectorId,
        Uri confluenceBaseUrl,
        string sourceSystem,
        IReadOnlyDictionary<string, Guid> confluencePageIdToContentId,
        IReadOnlyList<string>? projectKeys,
        int maxIssues,
        CancellationToken cancellationToken);
}