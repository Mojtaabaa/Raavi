using System.Text.Json;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Migration;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;

namespace Raavi.Wiki.Application;

/// <summary>Imports one Confluence page body for page creation (same create permission as <see cref="PageService.CreateAsync"/>).</summary>
public sealed class ConfluencePageImportService(SpaceService spaces, PageService pages, IConfluencePageReader reader)
{
    public async Task<Result<ConfluenceConnectionInfo?>> OptionsAsync(string spaceKey, CancellationToken ct)
    {
        if (!await CanCreateInSpaceAsync(spaceKey, parentId: null, ct).ConfigureAwait(false))
        {
            return Result<ConfluenceConnectionInfo?>.Failure(WikiErrors.Forbidden);
        }

        return Result<ConfluenceConnectionInfo?>.Success(await reader.GetConnectionAsync(ct).ConfigureAwait(false));
    }

    public async Task<Result<ConfluencePageImportDto>> ImportAsync(string spaceKey, Guid? parentId, ConfluenceImportPageRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await CanCreateInSpaceAsync(spaceKey, parentId, ct).ConfigureAwait(false))
        {
            return Result<ConfluencePageImportDto>.Failure(WikiErrors.Forbidden);
        }

        var fetched = await reader.FetchPageAsync(request.PageUrl, request.Token, ct).ConfigureAwait(false);
        if (!fetched.IsSuccess)
        {
            return Result<ConfluencePageImportDto>.Failure(fetched.Error!);
        }

        var envelope = $$"""{"schema":"raavi.doc","schemaVersion":{{RaaviDocument.CurrentSchemaVersion}},"doc":{{fetched.Value!.BodyDocJson}}}""";
        var doc = RaaviDocument.Parse(envelope);
        var body = JsonDocument.Parse(doc.Json).RootElement;
        return Result<ConfluencePageImportDto>.Success(new ConfluencePageImportDto(fetched.Value.Title, body, fetched.Value.Warnings));
    }

    private async Task<bool> CanCreateInSpaceAsync(string spaceKey, Guid? parentId, CancellationToken ct)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return false;
        }

        if (parentId is { } p)
        {
            var parent = await pages.LoadAsync(p, track: false, ct).ConfigureAwait(false);
            if (!parent.IsSuccess || parent.Value!.Node.SpaceId != space.Space.Id)
            {
                return false;
            }

            return parent.Value.Rights.CanCreateChild;
        }

        return space.Space.Status == SpaceStatus.Active && space.CanWrite(PermissionAction.Create);
    }
}