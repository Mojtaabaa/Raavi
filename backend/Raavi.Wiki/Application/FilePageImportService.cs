using System.Text.Json;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Editor;

namespace Raavi.Wiki.Application;

/// <summary>Imports PDF / Word bodies when creating a page (same create permission as <see cref="ConfluencePageImportService"/>).</summary>
public sealed class FilePageImportService(SpaceService spaces, PageService pages)
{
    public async Task<Result<ConfluencePageImportDto>> ImportAsync(
        string spaceKey,
        Guid? parentId,
        string fileName,
        Stream stream,
        long declaredLength,
        CancellationToken ct)
    {
        if (!await CanCreateInSpaceAsync(spaceKey, parentId, ct).ConfigureAwait(false))
        {
            return Result<ConfluencePageImportDto>.Failure(WikiErrors.Forbidden);
        }

        if (stream is null)
        {
            return Result<ConfluencePageImportDto>.Failure(new Error("import.empty_file", "The file is empty.", ErrorKind.Validation));
        }

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, ct).ConfigureAwait(false);
        if (buffer.Length == 0)
        {
            return Result<ConfluencePageImportDto>.Failure(new Error("import.empty_file", "The file is empty.", ErrorKind.Validation));
        }

        buffer.Position = 0;
        var converted = DocumentFileImporter.Import(buffer, fileName ?? "document", buffer.Length);
        if (!converted.IsSuccess)
        {
            return Result<ConfluencePageImportDto>.Failure(converted.Error!);
        }

        var doc = RaaviDocument.Parse(JsonDocument.Parse(converted.Value!.BodyEnvelope.ToJsonString()).RootElement);
        var body = JsonDocument.Parse(doc.Json).RootElement;
        return Result<ConfluencePageImportDto>.Success(new ConfluencePageImportDto(converted.Value.Title, body, converted.Value.Warnings));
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