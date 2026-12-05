namespace Raavi.Application.Abstractions.Integrations;

public sealed record ConfluenceJiraLinkImportResult(int Linked, int Skipped, int Failed);

/// <summary>Creates <c>PageIssueLink</c> rows during Confluence migration (Jira macros on the page body).</summary>
public interface IConfluenceJiraLinkImporter
{
    Task<ConfluenceJiraLinkImportResult> ImportForPageAsync(
        Guid actorUserId,
        Guid contentId,
        Guid jiraConnectorId,
        IReadOnlyList<string> issueKeys,
        CancellationToken cancellationToken);
}