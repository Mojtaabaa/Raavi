namespace Raavi.Integrations.Connectors;

public sealed record TemplarPageIssueLinkRequest(Guid ActorUserId, Guid ContentId, Guid ConnectorId, string IssueKey);