using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record SavedSearchQueryDto(
    string Mode = "search",
    string Q = "",
    string? Space = null,
    string? Tags = null,
    string TagMode = "any",
    bool IncludeDescendants = false,
    string? Classification = null,
    string? Lifecycle = null,
    bool ReviewDue = false,
    string? RelationshipType = null,
    bool OwnedByMe = false,
    bool ReviewOwnerMe = false);

public sealed record SavedSearchDto(Guid Id, string Name, SavedSearchQueryDto Query, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record PutSavedSearchRequest(Guid? Id, string Name, SavedSearchQueryDto? Query);

/// <summary>User-owned saved discovery queries; run on the client reuses normal search (ACL at query time).</summary>
public sealed class SavedSearchService(WikiDbContext db, ICurrentUser current, IClock clock)
{
    public const int MaxPerUser = 30;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    public async Task<IReadOnlyList<SavedSearchDto>> ListMineAsync(CancellationToken ct)
    {
        var me = current.UserId;
        var rows = await db.SavedSearches.AsNoTracking()
            .Where(s => s.UserId == me)
            .OrderBy(s => s.Name)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return rows.Select(ToDto).ToList();
    }

    public async Task<Result<SavedSearchDto>> PutAsync(PutSavedSearchRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var name = Trim(request.Name, SavedSearch.MaxNameLength);
        if (name.Length == 0)
        {
            return Result<SavedSearchDto>.Failure(new Error("savedSearch.name", "Name is required.", ErrorKind.Validation));
        }

        if (request.Query is null)
        {
            return Result<SavedSearchDto>.Failure(new Error("savedSearch.query", "Query is required.", ErrorKind.Validation));
        }

        var normalized = NormalizeQuery(request.Query);
        if (normalized is null)
        {
            return Result<SavedSearchDto>.Failure(new Error("savedSearch.query", "Query is not valid.", ErrorKind.Validation));
        }

        var queryJson = JsonSerializer.Serialize(normalized, JsonOptions);
        if (queryJson.Length > SavedSearch.MaxQueryJsonLength)
        {
            return Result<SavedSearchDto>.Failure(new Error("savedSearch.query", "Query is too large.", ErrorKind.Validation));
        }

        var now = clock.UtcNow;
        var me = current.UserId;
        var id = request.Id ?? Guid.NewGuid();
        var row = await db.SavedSearches.FirstOrDefaultAsync(s => s.Id == id && s.UserId == me, ct).ConfigureAwait(false);
        if (row is null)
        {
            var count = await db.SavedSearches.CountAsync(s => s.UserId == me, ct).ConfigureAwait(false);
            if (count >= MaxPerUser)
            {
                return Result<SavedSearchDto>.Failure(
                    new Error("savedSearch.limit", "Saved search limit reached.", ErrorKind.Conflict));
            }

            var clash = await db.SavedSearches.AnyAsync(s => s.UserId == me && s.Name == name, ct).ConfigureAwait(false);
            if (clash)
            {
                return Result<SavedSearchDto>.Failure(
                    new Error("savedSearch.duplicate", "A saved search with this name already exists.", ErrorKind.Conflict));
            }

            row = SavedSearch.Create(id, me, name, queryJson, now);
            db.SavedSearches.Add(row);
        }
        else
        {
            var clash = await db.SavedSearches.AnyAsync(s => s.UserId == me && s.Id != id && s.Name == name, ct).ConfigureAwait(false);
            if (clash)
            {
                return Result<SavedSearchDto>.Failure(
                    new Error("savedSearch.duplicate", "A saved search with this name already exists.", ErrorKind.Conflict));
            }

            row.Update(name, queryJson, now);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<SavedSearchDto>.Success(ToDto(row));
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        var me = current.UserId;
        var row = await db.SavedSearches.FirstOrDefaultAsync(s => s.Id == id && s.UserId == me, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result.Success();
        }

        db.SavedSearches.Remove(row);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    public static bool TryParseQuery(string queryJson, out SavedSearchQueryDto query)
    {
        query = new SavedSearchQueryDto();
        try
        {
            var parsed = JsonSerializer.Deserialize<SavedSearchQueryDto>(queryJson, JsonOptions);
            if (parsed is null)
            {
                return false;
            }

            var normalized = NormalizeQuery(parsed);
            if (normalized is null)
            {
                return false;
            }

            query = normalized;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static SavedSearchDto ToDto(SavedSearch row)
    {
        if (!TryParseQuery(row.QueryJson, out var q))
        {
            q = new SavedSearchQueryDto();
        }

        return new SavedSearchDto(row.Id, row.Name, q, row.CreatedAt, row.UpdatedAt);
    }

    internal static SavedSearchQueryDto? NormalizeQuery(SavedSearchQueryDto raw)
    {
        var mode = raw.Mode?.Trim().Equals("ask", StringComparison.OrdinalIgnoreCase) == true ? "ask" : "search";
        var q = Trim(raw.Q, 200);
        var space = TrimNullable(raw.Space, 64)?.ToUpperInvariant();
        var tags = TrimNullable(raw.Tags, 200);
        var tagMode = raw.TagMode?.Trim().Equals("all", StringComparison.OrdinalIgnoreCase) == true ? "all" : "any";
        var classification = TrimNullable(raw.Classification, 32);
        var lifecycle = TrimNullable(raw.Lifecycle, 32);
        var relationship = TrimNullable(raw.RelationshipType, 32);

        var hasFilter = q.Length >= 2
            || !string.IsNullOrEmpty(space)
            || !string.IsNullOrEmpty(tags)
            || !string.IsNullOrEmpty(classification)
            || !string.IsNullOrEmpty(lifecycle)
            || !string.IsNullOrEmpty(relationship)
            || raw.ReviewDue
            || raw.OwnedByMe
            || raw.ReviewOwnerMe;

        if (!hasFilter)
        {
            return null;
        }

        if (mode == "ask" && q.Length < 2)
        {
            return null;
        }

        return new SavedSearchQueryDto(
            mode,
            q,
            space,
            tags,
            tagMode,
            raw.IncludeDescendants,
            classification,
            lifecycle,
            raw.ReviewDue,
            relationship,
            raw.OwnedByMe,
            raw.ReviewOwnerMe);
    }

    private static string Trim(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim()[..Math.Min(value.Trim().Length, max)];

    private static string? TrimNullable(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var t = value.Trim();
        return t.Length <= max ? t : t[..max];
    }
}