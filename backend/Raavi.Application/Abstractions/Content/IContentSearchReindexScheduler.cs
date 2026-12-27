namespace Raavi.Application.Abstractions.Content;

/// <summary>
/// Schedules a full smart-search / RAG reindex for the current tenant after bulk content changes (e.g. Confluence import).
/// Implemented by the AI module; optional where AI is not registered.
/// </summary>
public interface IContentSearchReindexScheduler
{
    void ScheduleTenantReindex();
}