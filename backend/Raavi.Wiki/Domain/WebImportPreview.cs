using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Server-side web import preview state (tenant + user scoped, expiring).</summary>
public sealed class WebImportPreview : Entity, ITenantOwned
{
    private WebImportPreview() { }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string RequestUrl { get; private set; } = string.Empty;

    public string FinalUrl { get; private set; } = string.Empty;

    public string? CanonicalUrl { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string SourceMetadataJson { get; private set; } = "{}";

    public string BaselineBodyJson { get; private set; } = string.Empty;

    public string CurrentBodyJson { get; private set; } = string.Empty;

    public string WarningsJson { get; private set; } = "[]";

    public string StagedImagesJson { get; private set; } = "[]";

    public int Revision { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public Guid? CommittedContentId { get; private set; }

    public string? IdempotencyKey { get; private set; }

    public static WebImportPreview Create(
        Guid tenantId,
        Guid userId,
        string requestUrl,
        string finalUrl,
        string? canonicalUrl,
        string title,
        string sourceMetadataJson,
        string baselineBodyJson,
        string warningsJson,
        string stagedImagesJson,
        DateTimeOffset now,
        TimeSpan ttl)
    {
        return new WebImportPreview
        {
            TenantId = tenantId,
            UserId = userId,
            RequestUrl = Trim(requestUrl, 2000),
            FinalUrl = Trim(finalUrl, 2000),
            CanonicalUrl = Trim(canonicalUrl, 2000),
            Title = Trim(title, 500),
            SourceMetadataJson = sourceMetadataJson,
            BaselineBodyJson = baselineBodyJson,
            CurrentBodyJson = baselineBodyJson,
            WarningsJson = warningsJson,
            StagedImagesJson = stagedImagesJson,
            Revision = 1,
            CreatedAt = now,
            ExpiresAt = now.Add(ttl),
        };
    }

    public void ApplyAiBody(string bodyJson, string updatedMetadataJson)
    {
        CurrentBodyJson = bodyJson;
        SourceMetadataJson = updatedMetadataJson;
        Revision++;
    }

    public void UpdateDraft(string? title, string? bodyJson)
    {
        if (!string.IsNullOrWhiteSpace(title))
        {
            Title = Trim(title, 500);
        }

        if (bodyJson is not null)
        {
            CurrentBodyJson = bodyJson;
        }

        Revision++;
    }

    public void BumpRevision() => Revision++;

    public void Commit(Guid contentId, string? idempotencyKey)
    {
        CommittedContentId = contentId;
        IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        Revision++;
    }

    private static string Trim(string? s, int max) =>
        string.IsNullOrEmpty(s) ? string.Empty : s.Length <= max ? s : s[..max];
}