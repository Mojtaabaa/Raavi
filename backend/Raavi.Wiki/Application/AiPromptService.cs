using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record AiPromptDto(
    Guid Id,
    string Name,
    string? Description,
    string? Icon,
    string? Category,
    string? SystemPrompt,
    string UserPromptTemplate,
    string InputScope,
    string OutputType,
    string? AiModel,
    double? Temperature,
    int? MaxOutputTokens,
    bool IsEnabled,
    int SortOrder,
    string AccessLevel,
    bool AllowOnSelection,
    bool AllowOnPage,
    bool RequiresApplyConfirmation,
    int Revision,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record AiPromptWriteRequest(
    string Name,
    string? Description,
    string? Icon,
    string? Category,
    string? SystemPrompt,
    string UserPromptTemplate,
    string InputScope,
    string OutputType,
    string? AiModel,
    double? Temperature,
    int? MaxOutputTokens,
    string AccessLevel,
    bool AllowOnSelection,
    bool AllowOnPage,
    bool RequiresApplyConfirmation,
    int SortOrder);

public sealed class AiPromptService(
    WikiDbContext db,
    WikiAuthorizer authz,
    ICurrentUser current,
    IClock clock)
{
    private static readonly Error NotFound = new("ai_prompt.not_found", "AI prompt not found.", ErrorKind.NotFound);
    private static readonly Error Forbidden = new("ai_prompt.forbidden", "Not allowed.", ErrorKind.Forbidden);
    private static readonly Error BadInputScope = new("ai_prompt.invalid_input_scope", "Invalid InputScope value.", ErrorKind.Validation);
    private static readonly Error BadOutputType = new("ai_prompt.invalid_output_type", "Invalid OutputType value.", ErrorKind.Validation);
    private static readonly Error BadAccessLevel = new("ai_prompt.invalid_access_level", "Invalid AccessLevel value.", ErrorKind.Validation);

    // ── Admin CRUD ────────────────────────────────────────────────────────

    public async Task<Result<IReadOnlyList<AiPromptDto>>> AdminListAsync(
        string? q, bool? enabled, string? category, int skip, int take, CancellationToken ct)
    {
        if (!await IsAdminAsync(ct).ConfigureAwait(false))
        {
            return Result<IReadOnlyList<AiPromptDto>>.Failure(Forbidden);
        }

        take = Math.Clamp(take, 1, 200);
        skip = Math.Max(0, skip);

        var query = db.AiPrompts.AsNoTracking().AsQueryable();

        if (enabled.HasValue)
        {
            query = query.Where(p => p.IsEnabled == enabled.Value);
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            query = query.Where(p => p.Category == category.Trim());
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(p => p.Name.Contains(term) || (p.Description != null && p.Description.Contains(term)));
        }

        var items = await query
            .OrderBy(p => p.SortOrder).ThenBy(p => p.Name)
            .Skip(skip).Take(take)
            .Select(p => ToDto(p))
            .ToListAsync(ct).ConfigureAwait(false);

        return Result<IReadOnlyList<AiPromptDto>>.Success(items);
    }

    public async Task<Result<AiPromptDto>> AdminGetAsync(Guid id, CancellationToken ct)
    {
        if (!await IsAdminAsync(ct).ConfigureAwait(false))
        {
            return Result<AiPromptDto>.Failure(Forbidden);
        }

        var p = await db.AiPrompts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false);
        return p is null ? Result<AiPromptDto>.Failure(NotFound) : Result<AiPromptDto>.Success(ToDto(p));
    }

    public async Task<Result<AiPromptDto>> CreateAsync(AiPromptWriteRequest req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        if (!await IsAdminAsync(ct).ConfigureAwait(false))
        {
            return Result<AiPromptDto>.Failure(Forbidden);
        }

        if (!TryParseScope(req.InputScope, out var scope))
        {
            return Result<AiPromptDto>.Failure(BadInputScope);
        }

        if (!TryParseOutputType(req.OutputType, out var outputType))
        {
            return Result<AiPromptDto>.Failure(BadOutputType);
        }

        if (!TryParseAccessLevel(req.AccessLevel, out var accessLevel))
        {
            return Result<AiPromptDto>.Failure(BadAccessLevel);
        }

        var entity = WikiAiPrompt.Create(
            req.Name, req.Description, req.Icon, req.Category,
            req.SystemPrompt, req.UserPromptTemplate,
            scope, outputType, req.AiModel, req.Temperature, req.MaxOutputTokens,
            accessLevel, req.AllowOnSelection, req.AllowOnPage, req.RequiresApplyConfirmation,
            req.SortOrder, current.UserId, clock.UtcNow);

        db.AiPrompts.Add(entity);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<AiPromptDto>.Success(ToDto(entity));
    }

    public async Task<Result<AiPromptDto>> UpdateAsync(Guid id, int expectedRevision, AiPromptWriteRequest req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        if (!await IsAdminAsync(ct).ConfigureAwait(false))
        {
            return Result<AiPromptDto>.Failure(Forbidden);
        }

        if (!TryParseScope(req.InputScope, out var scope))
        {
            return Result<AiPromptDto>.Failure(BadInputScope);
        }

        if (!TryParseOutputType(req.OutputType, out var outputType))
        {
            return Result<AiPromptDto>.Failure(BadOutputType);
        }

        if (!TryParseAccessLevel(req.AccessLevel, out var accessLevel))
        {
            return Result<AiPromptDto>.Failure(BadAccessLevel);
        }

        var entity = await db.AiPrompts.FirstOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false);
        if (entity is null)
        {
            return Result<AiPromptDto>.Failure(NotFound);
        }

        if (entity.Revision != expectedRevision)
        {
            return Result<AiPromptDto>.Failure(ETags.PreconditionFailed);
        }

        entity.Update(
            req.Name, req.Description, req.Icon, req.Category,
            req.SystemPrompt, req.UserPromptTemplate,
            scope, outputType, req.AiModel, req.Temperature, req.MaxOutputTokens,
            accessLevel, req.AllowOnSelection, req.AllowOnPage, req.RequiresApplyConfirmation,
            req.SortOrder, current.UserId, clock.UtcNow);

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<AiPromptDto>.Success(ToDto(entity));
    }

    public async Task<Result<AiPromptDto>> SetEnabledAsync(Guid id, bool enabled, CancellationToken ct)
    {
        if (!await IsAdminAsync(ct).ConfigureAwait(false))
        {
            return Result<AiPromptDto>.Failure(Forbidden);
        }

        var entity = await db.AiPrompts.FirstOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false);
        if (entity is null)
        {
            return Result<AiPromptDto>.Failure(NotFound);
        }

        entity.SetEnabled(enabled, current.UserId, clock.UtcNow);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<AiPromptDto>.Success(ToDto(entity));
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        if (!await IsAdminAsync(ct).ConfigureAwait(false))
        {
            return Result.Failure(Forbidden);
        }

        var entity = await db.AiPrompts.FirstOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false);
        if (entity is null)
        {
            return Result.Failure(NotFound);
        }

        db.AiPrompts.Remove(entity);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    // ── User-facing (non-admin): list enabled prompts ─────────────────────

    public async Task<Result<IReadOnlyList<AiPromptDto>>> ListEnabledAsync(CancellationToken ct)
    {
        var items = await db.AiPrompts.AsNoTracking()
            .Where(p => p.IsEnabled)
            .OrderBy(p => p.SortOrder).ThenBy(p => p.Name)
            .Select(p => ToDto(p))
            .ToListAsync(ct).ConfigureAwait(false);

        return Result<IReadOnlyList<AiPromptDto>>.Success(items);
    }

    // ── Helpers ───────────────────────────────────────────────────────────

    private async Task<bool> IsAdminAsync(CancellationToken ct) =>
        (await authz.PrincipalAsync(ct).ConfigureAwait(false)).IsTenantAdministrator;

    private static AiPromptDto ToDto(WikiAiPrompt p) => new(
        p.Id, p.Name, p.Description, p.Icon, p.Category,
        p.SystemPrompt, p.UserPromptTemplate,
        p.InputScope.ToString(), p.OutputType.ToString(),
        p.AiModel, p.Temperature, p.MaxOutputTokens,
        p.IsEnabled, p.SortOrder, p.AccessLevel.ToString(),
        p.AllowOnSelection, p.AllowOnPage, p.RequiresApplyConfirmation,
        p.Revision, p.CreatedAt, p.UpdatedAt);

    private static bool TryParseScope(string? s, out AiPromptInputScope result) =>
        Enum.TryParse(s, ignoreCase: true, out result);

    private static bool TryParseOutputType(string? s, out AiPromptOutputType result) =>
        Enum.TryParse(s, ignoreCase: true, out result);

    private static bool TryParseAccessLevel(string? s, out AiPromptAccessLevel result) =>
        Enum.TryParse(s, ignoreCase: true, out result);
}
