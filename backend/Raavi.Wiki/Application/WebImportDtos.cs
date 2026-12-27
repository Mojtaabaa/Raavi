using System.Text.Json;

namespace Raavi.Wiki.Application;

public sealed record WebImportPreviewUrlRequest(string Url);

public sealed record WebImportSourceDto(
    string RequestUrl,
    string FinalUrl,
    string? CanonicalUrl,
    string? SiteName,
    string? Author,
    string? PublishedAt,
    string? ModifiedAt,
    string? Description,
    string ImportMethod,
    string ExtractorVersion,
    IReadOnlyList<string>? AiOperations);

public sealed record WebImportStagedImageDto(int OrderIndex, string? Alt, bool Imported, string? PreviewPath);

public sealed record WebImportPreviewDto(
    Guid PreviewId,
    int Revision,
    string Title,
    JsonElement Body,
    JsonElement? BaselineBody,
    WebImportSourceDto Source,
    IReadOnlyList<string> Warnings,
    bool LowConfidence,
    IReadOnlyList<WebImportStagedImageDto> Images,
    DateTimeOffset ExpiresAt);

[Flags]
public enum WebImportAiOperation
{
    None = 0,
    Summarize = 1,
    TranslateFa = 2,
    TranslateEn = 4,
    KeyPoints = 8,
    SuggestLabels = 16,
    Cleanup = 32,
}

public sealed record WebImportAiRequest(IReadOnlyList<string> Operations);

public sealed record WebImportAiResultDto(
    Guid PreviewId,
    int Revision,
    string Title,
    JsonElement Body,
    IReadOnlyList<string>? SuggestedLabels);

public sealed record WebImportCreateRequest(
    Guid PreviewId,
    int Revision,
    string? Title,
    JsonElement? Body,
    Guid? ParentId,
    IReadOnlyList<string>? Labels,
    string? IdempotencyKey);