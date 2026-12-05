namespace Raavi.Application.Abstractions.Integrations;

/// <summary>Minimal page metadata for Confluence migration Jira linking (background job has no interactive user).</summary>
public sealed record PageIssueMigrationPage(Guid ContentId, string Title, string SpaceKey, Guid SpaceId);

public interface IPageIssueMigrationPageLookup
{
    Task<PageIssueMigrationPage?> TryGetAsync(Guid contentId, CancellationToken cancellationToken);
}