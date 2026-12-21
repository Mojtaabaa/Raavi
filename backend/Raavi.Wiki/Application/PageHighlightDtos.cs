namespace Raavi.Wiki.Application;

public sealed record PageHighlightItemDto(
    Guid Id,
    string Color,
    string Exact,
    string Prefix,
    string Suffix,
    Guid? SavedAtVersionId,
    DateTimeOffset CreatedAt);

public sealed record PageHighlightsDto(
    IReadOnlyList<PageHighlightItemDto> Items,
    Guid? ContentVersionId);

public sealed record PutPageHighlightsRequest(IReadOnlyList<PageHighlightItemDto> Items);

public sealed record MergeGuestHighlightsResultDto(int PagesMerged, int HighlightsAdded);