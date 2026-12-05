using Raavi.Application.Abstractions.Integrations;

namespace Raavi.Integrations.Connectors;

public sealed class ConfluenceJiraLinkImporter(PageIssueLinkService links) : IConfluenceJiraLinkImporter
{
    public Task<ConfluenceJiraLinkImportResult> ImportForPageAsync(
        Guid actorUserId,
        Guid contentId,
        Guid jiraConnectorId,
        IReadOnlyList<string> issueKeys,
        CancellationToken cancellationToken) =>
        links.ImportFromMigrationAsync(actorUserId, contentId, jiraConnectorId, issueKeys, cancellationToken);
}