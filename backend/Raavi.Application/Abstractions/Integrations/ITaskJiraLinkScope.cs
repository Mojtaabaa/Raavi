using Raavi.Application.Common;
using Raavi.Domain.Common;

namespace Raavi.Application.Abstractions.Integrations;

/// <summary>Read-only task context for Integrations (Jira task links). Implemented by Wiki; no cross-module DbContext access.</summary>
public sealed record TaskJiraLinkTarget(Guid TaskId, Guid SpaceId, string SpaceKey, string Title);

public interface ITaskJiraLinkScope
{
    Task<Result<TaskJiraLinkTarget>> ResolveAsync(Guid taskId, bool requireEdit, CancellationToken ct);
}