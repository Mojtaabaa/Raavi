using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record RequestPlaybookDto(Guid Id, string Name, string[] Steps, int Revision);

public sealed record RequestPlaybookWrite(string Name, string[] Steps);

public sealed class RequestPlaybookService(WikiDbContext db, SpaceService spaces, IClock clock)
{
    public static readonly Error NotFound = new("request_playbook.not_found", "Playbook not found.");
    public static readonly Error Limit = new("request_playbook.limit", $"At most {SpaceRequestPlaybook.MaxPerSpace} playbooks per space.");

    public async Task<Result<IReadOnlyList<RequestPlaybookDto>>> ListAsync(string spaceKey, CancellationToken ct)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<IReadOnlyList<RequestPlaybookDto>>.Failure(WikiErrors.SpaceNotFound);
        }

        var rows = await db.SpaceRequestPlaybooks.AsNoTracking()
            .Where(p => p.SpaceId == space.Space.Id)
            .OrderBy(p => p.Name)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return Result<IReadOnlyList<RequestPlaybookDto>>.Success(rows.Select(ToDto).ToList());
    }

    public async Task<Result<RequestPlaybookDto>> CreateAsync(string spaceKey, RequestPlaybookWrite body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<RequestPlaybookDto>.Failure(WikiErrors.SpaceNotFound);
        }

        if (!space.CanAdminister)
        {
            return Result<RequestPlaybookDto>.Failure(WikiErrors.Forbidden);
        }

        var count = await db.SpaceRequestPlaybooks.CountAsync(p => p.SpaceId == space.Space.Id, ct).ConfigureAwait(false);
        if (count >= SpaceRequestPlaybook.MaxPerSpace)
        {
            return Result<RequestPlaybookDto>.Failure(Limit);
        }

        try
        {
            var row = SpaceRequestPlaybook.Create(space.Space.Id, body.Name, body.Steps, clock.UtcNow);
            db.SpaceRequestPlaybooks.Add(row);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<RequestPlaybookDto>.Success(ToDto(row));
        }
        catch (DomainException ex)
        {
            return Result<RequestPlaybookDto>.Failure(Map(ex));
        }
    }

    public async Task<Result<RequestPlaybookDto>> UpdateAsync(string spaceKey, Guid id, int expectedRevision, RequestPlaybookWrite body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<RequestPlaybookDto>.Failure(WikiErrors.SpaceNotFound);
        }

        if (!space.CanAdminister)
        {
            return Result<RequestPlaybookDto>.Failure(WikiErrors.Forbidden);
        }

        var row = await db.SpaceRequestPlaybooks.FirstOrDefaultAsync(p => p.Id == id && p.SpaceId == space.Space.Id, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result<RequestPlaybookDto>.Failure(NotFound);
        }

        if (row.Revision != expectedRevision)
        {
            return Result<RequestPlaybookDto>.Failure(ETags.PreconditionFailed);
        }

        try
        {
            row.Update(body.Name, body.Steps, clock.UtcNow);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<RequestPlaybookDto>.Success(ToDto(row));
        }
        catch (DomainException ex)
        {
            return Result<RequestPlaybookDto>.Failure(Map(ex));
        }
    }

    public async Task<Result> DeleteAsync(string spaceKey, Guid id, CancellationToken ct)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result.Failure(WikiErrors.SpaceNotFound);
        }

        if (!space.CanAdminister)
        {
            return Result.Failure(WikiErrors.Forbidden);
        }

        var row = await db.SpaceRequestPlaybooks.FirstOrDefaultAsync(p => p.Id == id && p.SpaceId == space.Space.Id, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result.Failure(NotFound);
        }

        var schema = await db.SpacePageFieldSchemas.FirstOrDefaultAsync(s => s.SpaceId == space.Space.Id, ct).ConfigureAwait(false);
        if (schema?.RequestFormPlaybookId == id)
        {
            schema.SetRequestFollowUp(
                schema.RequestFormRequestApproval,
                schema.RequestFormApprovalNote,
                schema.RequestFormApprovalUserIds,
                schema.RequestFormApprovalGroupIds,
                [],
                playbookId: null,
                clock.UtcNow);
        }

        db.SpaceRequestPlaybooks.Remove(row);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<IReadOnlyList<string>> ResolveStepsAsync(SpacePageFieldSchema schema, CancellationToken ct)
    {
        if (schema.RequestFormPlaybookId is { } pid)
        {
            var lib = await db.SpaceRequestPlaybooks.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == pid && p.SpaceId == schema.SpaceId, ct)
                .ConfigureAwait(false);
            return lib?.Steps.ToList() ?? [];
        }

        return schema.RequestFormPlaybookSteps.ToList();
    }

    private static RequestPlaybookDto ToDto(SpaceRequestPlaybook row) =>
        new(row.Id, row.Name, row.Steps.ToArray(), row.Revision);

    private static Error Map(DomainException ex) => new(ex.Code, ex.Message, ErrorKind.Validation);
}