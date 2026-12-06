using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Infrastructure.Http;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

internal static class DbColumnDtoMapper
{
    public static DbColumnDto ToDto(DbColumn c) =>
        new(c.Id, c.Name, c.Type.ToString(), c.Options.Select(o => new DbOptionDto(o.Id, o.Label)).ToArray(), c.Required);
}

public sealed record SpacePageFieldSchemaDto(string SpaceKey, DbColumnDto[] Fields, int Revision, bool CanManage);

public sealed record ContentCustomFieldsDto(
    Guid ContentId,
    DbColumnDto[] Fields,
    IReadOnlyDictionary<string, JsonElement> Values,
    int Revision,
    bool CanEdit);

public sealed record SpacePageFieldSchemaRequest(DbColumnRequest[]? Fields);

public sealed record ContentCustomFieldsRequest(Dictionary<string, JsonElement>? Values);

/// <summary>Space-level page metadata schema and per-page values (P2.03).</summary>
public sealed class PageCustomFieldService(WikiDbContext db, SpaceService spaces, PageService pages, IClock clock)
{
    public static readonly Error RequiredMissing = new(
        "page_fields.required_missing",
        "Fill in all required page fields before publishing.",
        ErrorKind.Validation);

    /// <summary>Returns an error when required fields are empty (publish / approval).</summary>
    public async Task<Error?> PublishValidationErrorAsync(Guid contentId, CancellationToken ct)
    {
        var loaded = await LoadPageAsync(contentId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return null;
        }

        var (_, _, _, schema, values) = loaded.Value;
        if (schema is null)
        {
            return null;
        }

        var missing = PageCustomFieldRules.MissingRequiredNames(schema.Fields, values?.Values);
        return missing.Count == 0
            ? null
            : new Error(RequiredMissing.Code, $"{RequiredMissing.Message} ({string.Join(", ", missing)})", ErrorKind.Validation);
    }
    public async Task<Result<SpacePageFieldSchemaDto>> GetSchemaAsync(string spaceKey, CancellationToken ct)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<SpacePageFieldSchemaDto>.Failure(WikiErrors.SpaceNotFound);
        }

        var schema = await db.SpacePageFieldSchemas.AsNoTracking().FirstOrDefaultAsync(s => s.SpaceId == space.Space.Id, ct).ConfigureAwait(false);
        return Result<SpacePageFieldSchemaDto>.Success(ToSchemaDto(space, schema));
    }

    public async Task<Result<SpacePageFieldSchemaDto>> UpdateSchemaAsync(string spaceKey, int expectedRevision, SpacePageFieldSchemaRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return Result<SpacePageFieldSchemaDto>.Failure(WikiErrors.SpaceNotFound);
        }

        if (!space.CanAdminister)
        {
            return Result<SpacePageFieldSchemaDto>.Failure(WikiErrors.Forbidden);
        }

        var inputs = DbColumnRequestMapper.ToInputs(request.Fields);
        if (!inputs.IsSuccess)
        {
            return Result<SpacePageFieldSchemaDto>.Failure(inputs.Error!);
        }

        var schema = await db.SpacePageFieldSchemas.FirstOrDefaultAsync(s => s.SpaceId == space.Space.Id, ct).ConfigureAwait(false);
        if (schema is null)
        {
            if (expectedRevision != 0)
            {
                return Result<SpacePageFieldSchemaDto>.Failure(ETags.PreconditionFailed);
            }

            schema = SpacePageFieldSchema.Create(space.Space.Id, clock.UtcNow);
            try
            {
                schema.SetFields(inputs.Value!, clock.UtcNow);
            }
            catch (DomainException ex)
            {
                return Result<SpacePageFieldSchemaDto>.Failure(MapDomain(ex));
            }

            db.SpacePageFieldSchemas.Add(schema);
        }
        else
        {
            if (schema.Revision != expectedRevision)
            {
                return Result<SpacePageFieldSchemaDto>.Failure(ETags.PreconditionFailed);
            }

            try
            {
                schema.SetFields(inputs.Value!, clock.UtcNow);
            }
            catch (DomainException ex)
            {
                return Result<SpacePageFieldSchemaDto>.Failure(MapDomain(ex));
            }
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<SpacePageFieldSchemaDto>.Success(ToSchemaDto(space, schema));
    }

    public async Task<Result<ContentCustomFieldsDto>> GetValuesAsync(Guid contentId, CancellationToken ct)
    {
        var loaded = await LoadPageAsync(contentId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<ContentCustomFieldsDto>.Failure(loaded.Error!);
        }

        var (node, space, rights, schema, values) = loaded.Value;
        return Result<ContentCustomFieldsDto>.Success(ToValuesDto(node.Id, space, schema, values, rights.CanEdit));
    }

    public async Task<Result<ContentCustomFieldsDto>> UpdateValuesAsync(Guid contentId, int expectedRevision, ContentCustomFieldsRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var loaded = await LoadPageAsync(contentId, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<ContentCustomFieldsDto>.Failure(loaded.Error!);
        }

        var (node, space, rights, schema, values) = loaded.Value;
        if (!rights.CanEdit)
        {
            return Result<ContentCustomFieldsDto>.Failure(WikiErrors.Forbidden);
        }

        var fields = schema?.Fields ?? [];
        ContentPageCustomFields row;
        if (values is null)
        {
            if (expectedRevision != 0)
            {
                return Result<ContentCustomFieldsDto>.Failure(ETags.PreconditionFailed);
            }

            try
            {
                row = ContentPageCustomFields.Create(contentId, fields, request.Values, clock.UtcNow);
            }
            catch (DomainException ex)
            {
                return Result<ContentCustomFieldsDto>.Failure(MapDomain(ex));
            }

            db.ContentPageCustomFields.Add(row);
            values = row;
        }
        else
        {
            if (values.Revision != expectedRevision)
            {
                return Result<ContentCustomFieldsDto>.Failure(ETags.PreconditionFailed);
            }

            try
            {
                values.Update(fields, request.Values, clock.UtcNow);
            }
            catch (DomainException ex)
            {
                return Result<ContentCustomFieldsDto>.Failure(MapDomain(ex));
            }

            row = values;
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<ContentCustomFieldsDto>.Success(ToValuesDto(node.Id, space, schema, row, true));
    }

    private async Task<Result<(ContentNode Node, SpaceRights Space, ContentRights Rights, SpacePageFieldSchema? Schema, ContentPageCustomFields? Values)>> LoadPageAsync(
        Guid contentId,
        bool track,
        CancellationToken ct)
    {
        var page = await pages.LoadAsync(contentId, track: track, ct).ConfigureAwait(false);
        if (!page.IsSuccess)
        {
            return Result<(ContentNode, SpaceRights, ContentRights, SpacePageFieldSchema?, ContentPageCustomFields?)>.Failure(page.Error!);
        }

        if (page.Value.Node.ContentType != PageContentProvider.Type)
        {
            return Result<(ContentNode, SpaceRights, ContentRights, SpacePageFieldSchema?, ContentPageCustomFields?)>.Failure(WikiErrors.ContentNotFound);
        }

        var schemaQuery = track ? db.SpacePageFieldSchemas : db.SpacePageFieldSchemas.AsNoTracking();
        var schema = await schemaQuery.FirstOrDefaultAsync(s => s.SpaceId == page.Value.Node.SpaceId, ct).ConfigureAwait(false);
        var valuesQuery = track ? db.ContentPageCustomFields : db.ContentPageCustomFields.AsNoTracking();
        var values = await valuesQuery.FirstOrDefaultAsync(v => v.ContentId == contentId, ct).ConfigureAwait(false);
        return Result<(ContentNode, SpaceRights, ContentRights, SpacePageFieldSchema?, ContentPageCustomFields?)>.Success(
            (page.Value.Node, page.Value.Space, page.Value.Rights, schema, values));
    }

    private Task<Result<(ContentNode Node, SpaceRights Space, ContentRights Rights, SpacePageFieldSchema? Schema, ContentPageCustomFields? Values)>> LoadPageAsync(
        Guid contentId,
        CancellationToken ct) => LoadPageAsync(contentId, track: false, ct);

    private static SpacePageFieldSchemaDto ToSchemaDto(SpaceRights space, SpacePageFieldSchema? schema) =>
        new(
            space.Space.Key,
            (schema?.Fields ?? []).Select(DbColumnDtoMapper.ToDto).ToArray(),
            schema?.Revision ?? 0,
            space.CanAdminister);

    private static ContentCustomFieldsDto ToValuesDto(
        Guid contentId,
        SpaceRights space,
        SpacePageFieldSchema? schema,
        ContentPageCustomFields? values,
        bool canEdit) =>
        new(
            contentId,
            (schema?.Fields ?? []).Select(DbColumnDtoMapper.ToDto).ToArray(),
            values?.Values ?? new Dictionary<string, JsonElement>(),
            values?.Revision ?? 0,
            canEdit);

    private static Error MapDomain(DomainException ex) =>
        ex.Code.StartsWith("page_fields.", StringComparison.Ordinal)
            ? new Error(ex.Code, ex.Message, ErrorKind.Validation)
            : new Error(ex.Code, ex.Message, ErrorKind.Validation);
}