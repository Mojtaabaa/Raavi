using System.Globalization;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml.Linq;

namespace Raavi.Migration.Confluence;

/// <summary>
/// Confluence XML backup (site export or space export) source adapter. Reads the ZIP file once at construction time,
/// parses <c>entities.xml</c>, and serves pages, attachments, and version bodies from memory / the ZIP stream.
/// Only the latest version of each page is returned. Personal Access Token is not needed; <see cref="DownloadExternalAsync"/>
/// uses a plain HTTP client for external images found in page bodies.
/// </summary>
public sealed class SiteXmlBackupSource : IConfluenceSourceProvider, IDisposable
{
    // ── Parsed entities ────────────────────────────────────────────────────────────────────────

    private sealed record XSpace(string Id, string Key, string Name, string? Description, string? HomePageId);

    private sealed record XPage(string Id, string SpaceId, string Title, string? ParentId, int Position, int Version, string BodyId, IReadOnlyList<string> Labels);

    private sealed record XBody(string Id, string Body, string ContentId);

    private sealed record XAttachment(string Id, string ContentId, string FileName, string? MediaType, long FileSize, int Version);

    private sealed record XComment(
        string Id, string PageId, string? ParentId, bool Inline, string? Selection, bool Resolved,
        string? AuthorKey, DateTimeOffset CreatedAtUtc);

    private readonly Dictionary<string, XSpace> _spaces = new(StringComparer.Ordinal);
    private readonly Dictionary<string, XPage> _pages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, XBody> _bodies = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<XAttachment>> _attachments = new(StringComparer.Ordinal);

    // spaceId → list of VIEWSPACE subjects (empty list = permissions exist but are open to everyone; null entry = no permission rows seen)
    private readonly Dictionary<string, List<SourceSubject>> _spaceViewPerms = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _commentBodies = new(StringComparer.Ordinal);
    private readonly Dictionary<string, XComment> _comments = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<SourceComment>> _commentsByPage = new(StringComparer.Ordinal);

    private readonly string _archivePath;
    private bool _loaded;
    private string? _version;
    private readonly ConfluenceRestOptions _options;

    public ConfluenceSourceKind Kind => ConfluenceSourceKind.SiteXmlBackup;

    public SiteXmlBackupSource(string archivePath, ConfluenceRestOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(archivePath);
        _archivePath = archivePath;
        _options = options ?? new ConfluenceRestOptions();
    }

    public void Dispose() { } // nothing to dispose (we re-open the archive on each attachment download)

    public Task<ConfluenceSourceInfo> DetectAsync(CancellationToken cancellationToken)
    {
        EnsureLoaded();
        return Task.FromResult(new ConfluenceSourceInfo(ConfluenceEdition.Server, _version ?? "unknown", null, Kind));
    }

    public Task<IReadOnlyList<SourceSpace>> ListSpacesAsync(CancellationToken cancellationToken)
    {
        EnsureLoaded();
        IReadOnlyList<SourceSpace> result = [.. _spaces.Values.Select(s => new SourceSpace(s.Key, s.Name, s.Description, null, s.HomePageId))];
        return Task.FromResult(result);
    }

    public async IAsyncEnumerable<SourcePage> StreamPagesAsync(string spaceKey, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        EnsureLoaded();
        ArgumentException.ThrowIfNullOrWhiteSpace(spaceKey);
        var space = _spaces.Values.FirstOrDefault(s => string.Equals(s.Key, spaceKey, StringComparison.OrdinalIgnoreCase));
        if (space is null)
        {
            yield break;
        }

        var pagesInSpace = _pages.Values.Where(p => p.SpaceId == space.Id).ToList();
        foreach (var p in pagesInSpace)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return new SourcePage(p.Id, spaceKey, p.Title, p.ParentId, p.Position, p.Version, p.Labels);
        }
    }

    public async IAsyncEnumerable<SourcePage> StreamPagesModifiedSinceAsync(string spaceKey, DateTimeOffset sinceUtc, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        _ = spaceKey;
        _ = sinceUtc;
        cancellationToken.ThrowIfCancellationRequested();
        await Task.CompletedTask.ConfigureAwait(false);
        throw new ConfluenceSourceException("source.delta_unsupported", "Incremental sync requires the Confluence REST API, not an XML backup.");
#pragma warning disable CS0162
        yield break;
#pragma warning restore CS0162
    }

    public Task<SourcePageContent> GetCurrentPageByIdAsync(string sourceContentId, CancellationToken cancellationToken)
    {
        EnsureLoaded();
        if (!_pages.TryGetValue(sourceContentId, out var page))
        {
            throw new ConfluenceSourceException("source.not_found", $"Page {sourceContentId} was not found in the backup.");
        }

        var body = _bodies.TryGetValue(page.BodyId, out var b) ? b.Body : string.Empty;
        var spaceKey = _spaces.TryGetValue(page.SpaceId, out var s) ? s.Key : string.Empty;
        return Task.FromResult(new SourcePageContent(sourceContentId, spaceKey, page.Title, body, 1));
    }

    public Task<SourcePageContent> GetCurrentPageByTitleAsync(string spaceKey, string title, CancellationToken cancellationToken)
    {
        EnsureLoaded();
        var space = _spaces.Values.FirstOrDefault(s => string.Equals(s.Key, spaceKey, StringComparison.OrdinalIgnoreCase));
        var page = space is null ? null : _pages.Values.FirstOrDefault(p => p.SpaceId == space.Id && string.Equals(p.Title, title, StringComparison.OrdinalIgnoreCase));
        if (page is null)
        {
            throw new ConfluenceSourceException("source.not_found", $"No page '{title}' in space '{spaceKey}' was found in the backup.");
        }

        var body = _bodies.TryGetValue(page.BodyId, out var b) ? b.Body : string.Empty;
        return Task.FromResult(new SourcePageContent(page.Id, spaceKey, page.Title, body, 1));
    }

    public async IAsyncEnumerable<SourceVersion> StreamVersionsAsync(string sourceContentId, [EnumeratorCancellation] CancellationToken cancellationToken, IReadOnlySet<int>? skip = null)
    {
        EnsureLoaded();
        if (!_pages.TryGetValue(sourceContentId, out var page))
        {
            yield break;
        }

        if (skip?.Contains(page.Version) == true)
        {
            yield break;
        }

        var body = _bodies.TryGetValue(page.BodyId, out var b) ? b.Body : string.Empty;
        await Task.CompletedTask.ConfigureAwait(false);
        yield return new SourceVersion(sourceContentId, page.Version, page.Title, body, null, null, DateTimeOffset.UtcNow, null, true);
    }

    public Task<IReadOnlyList<SourceAttachment>> ListAttachmentsAsync(string sourceContentId, CancellationToken cancellationToken)
    {
        EnsureLoaded();
        IReadOnlyList<SourceAttachment> result = _attachments.TryGetValue(sourceContentId, out var list)
            ? [.. list.Select(a => new SourceAttachment(a.Id, a.FileName, a.MediaType, a.FileSize, a.Version, DateTimeOffset.UnixEpoch, null, $"attachments/{sourceContentId}/{a.Id}"))]
            : [];
        return Task.FromResult(result);
    }

    public async Task<byte[]> DownloadAttachmentAsync(SourceAttachment attachment, long maxBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attachment);
        using var archive = ZipFile.OpenRead(_archivePath);

        // Try multiple path patterns that Confluence uses in different versions/export types.
        string[] candidates =
        [
            attachment.DownloadPath,
            $"attachments/{attachment.Id}",
            $"attachments/{attachment.Id}/1",
        ];

        foreach (var candidate in candidates)
        {
            var entry = archive.GetEntry(candidate) ?? archive.GetEntry(candidate.Replace('/', Path.DirectorySeparatorChar));
            if (entry is null)
            {
                continue;
            }

            if (entry.Length > maxBytes)
            {
                throw new ConfluenceSourceException("attachment.too_large", "The attachment is larger than the allowed size.");
            }

            await using var stream = entry.Open();
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            return buffer.ToArray();
        }

        throw new ConfluenceSourceException("attachment.not_found", $"The attachment '{attachment.FileName}' was not found in the archive.");
    }

    public Task<IReadOnlyList<SourceComment>> ListCommentsAsync(string sourceContentId, CancellationToken cancellationToken)
    {
        EnsureLoaded();
        IReadOnlyList<SourceComment> result = _commentsByPage.TryGetValue(sourceContentId, out var list) ? list : [];
        return Task.FromResult(result);
    }

    public Task<SourceRestrictions> GetRestrictionsAsync(string sourceContentId, CancellationToken cancellationToken)
        => Task.FromResult(SourceRestrictions.None);

    public Task<SourceSpacePermissions> GetSpacePermissionsAsync(string spaceKey, CancellationToken cancellationToken)
    {
        EnsureLoaded();
        var space = _spaces.Values.FirstOrDefault(s => string.Equals(s.Key, spaceKey, StringComparison.OrdinalIgnoreCase));
        if (space is null || !_spaceViewPerms.TryGetValue(space.Id, out var subjects))
        {
            return Task.FromResult(SourceSpacePermissions.Unavailable);
        }

        return Task.FromResult(new SourceSpacePermissions(true, subjects));
    }

    public Task<SourceUser?> GetUserAsync(string keyOrUserName, CancellationToken cancellationToken)
        => Task.FromResult<SourceUser?>(null);

    public async Task<byte[]> DownloadExternalAsync(Uri url, long maxBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(url);
        if (url.Scheme is not ("http" or "https"))
        {
            throw new ConfluenceSourceException("attachment.external_failed", "Only http/https external images are supported.");
        }

        using var client = new HttpClient(SourceHostPolicy.CreateHandler(), disposeHandler: true)
        {
            Timeout = TimeSpan.FromSeconds(30),
        };
        client.DefaultRequestHeaders.Add("User-Agent", "Raavi/1.0 (migration image fetcher)");

        HttpResponseMessage response;
        try
        {
            response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        }
        catch (ConfluenceSourceException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new ConfluenceSourceException("attachment.external_failed", $"External image download failed: {ex.Message}");
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new ConfluenceSourceException("attachment.external_failed", $"External image returned HTTP {(int)response.StatusCode}.");
            }

            if (response.Content.Headers.ContentLength > maxBytes)
            {
                throw new ConfluenceSourceException("attachment.too_large", "The external image is larger than the allowed size.");
            }

            var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using (stream.ConfigureAwait(false))
            {
                using var buffer = new MemoryStream();
                var chunk = new byte[81920];
                int read;
                while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    if (buffer.Length + read > maxBytes)
                    {
                        throw new ConfluenceSourceException("attachment.too_large", "The external image is larger than the allowed size.");
                    }

                    buffer.Write(chunk, 0, read);
                }

                return buffer.ToArray();
            }
        }
    }

    // ── Parsing ────────────────────────────────────────────────────────────────────────────────

    private void EnsureLoaded()
    {
        if (_loaded)
        {
            return;
        }
        try
        {
            using var archive = ZipFile.OpenRead(_archivePath);
            var entry = archive.GetEntry("entities.xml")
                ?? throw new ConfluenceSourceException("source.format_invalid", "The archive does not contain entities.xml.");

            using var stream = entry.Open();
            using var reader = new System.IO.StreamReader(stream, Encoding.UTF8);
            var xml = XDocument.Load(reader);

            var exportProps = archive.GetEntry("exportDescriptor.properties");
            if (exportProps is not null)
            {
                using var ps = exportProps.Open();
                using var pr = new System.IO.StreamReader(ps);
                var props = pr.ReadToEnd();
                var versionLine = props.Split('\n').FirstOrDefault(l => l.StartsWith("exportedFromVersion", StringComparison.OrdinalIgnoreCase));
                _version = versionLine?.Split('=').ElementAtOrDefault(1)?.Trim();
            }

            ParseEntities(xml);
            _loaded = true;
        }
        catch (ConfluenceSourceException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new ConfluenceSourceException("source.format_invalid", $"Could not read the XML backup archive: {ex.Message}");
        }
    }

    private void ParseEntities(XDocument xml)
    {
        var root = xml.Root;
        if (root is null)
        {
            return;
        }

        // ── Spaces ────────────────────────────────────────────────────────────────────────────
        foreach (var obj in root.Elements("object").Where(o => ClassIs(o, "Space")))
        {
            var id = IdOf(obj);
            var key = Prop(obj, "key");
            var name = Prop(obj, "name") ?? key;
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(key))
            {
                continue;
            }

            var homeId = PropRef(obj, "homepage");
            var descId = PropRef(obj, "description");
            _spaces[id] = new XSpace(id, key, name ?? key, null, homeId);
        }

        // ── Pages (only current/latest versions) ──────────────────────────────────────────────
        foreach (var obj in root.Elements("object").Where(o => ClassIs(o, "Page")))
        {
            var id = IdOf(obj);
            var spaceId = PropRef(obj, "space");
            var title = Prop(obj, "title");
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(spaceId) || string.IsNullOrEmpty(title))
            {
                continue;
            }

            // Skip historical versions — only the row with no "originalVersion" is the current one.
            if (PropRef(obj, "originalVersion") is not null)
            {
                continue;
            }

            var parentId = PropRef(obj, "parent");
            var version = int.TryParse(Prop(obj, "version"), out var v) ? v : 1;
            var position = int.TryParse(Prop(obj, "position"), out var pos) ? pos : 0;

            // bodyContents is a collection; the first element's id is the body id.
            var bodyEl = obj.Elements("property")
                .FirstOrDefault(p => (p.Attribute("name")?.Value ?? string.Empty) == "bodyContents");
            var bodyId = bodyEl?.Element("element")?.Element("id")?.Value ?? bodyEl?.Element("id")?.Value ?? string.Empty;

            // Labels
            var labels = new List<string>();
            var labelsEl = obj.Elements("property").FirstOrDefault(p => (p.Attribute("name")?.Value ?? string.Empty) == "labels");
            if (labelsEl is not null)
            {
                foreach (var label in labelsEl.Elements("element"))
                {
                    var lname = label.Element("string")?.Value ?? label.Value;
                    if (!string.IsNullOrWhiteSpace(lname))
                    {
                        labels.Add(lname.Trim());
                    }
                }
            }

            _pages[id] = new XPage(id, spaceId, title, parentId, position, version, bodyId, labels);
        }

        // ── Bodies ────────────────────────────────────────────────────────────────────────────
        foreach (var obj in root.Elements("object").Where(o => ClassIs(o, "Body") || ClassIs(o, "BodyContent")))
        {
            var id = IdOf(obj);
            var body = NormalizeStorageBody(Prop(obj, "body") ?? string.Empty);
            var contentId = PropRef(obj, "content");
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(contentId))
            {
                continue;
            }

            if (ContentClassIs(obj, "Comment"))
            {
                _commentBodies[contentId] = body;
                continue;
            }

            _bodies[id] = new XBody(id, body, contentId);
        }

        // ── Comments (footer + inline; body text lives in BodyContent rows above) ──────────────
        foreach (var obj in root.Elements("object").Where(o => ClassIs(o, "Comment")))
        {
            var id = IdOf(obj);
            var pageId = PropRef(obj, "containerContent") ?? PropRef(obj, "container");
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(pageId))
            {
                continue;
            }

            var parentId = PropRef(obj, "parent");
            var inline = string.Equals(Prop(obj, "inlineComment"), "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(Prop(obj, "location"), "inline", StringComparison.OrdinalIgnoreCase);
            var status = Prop(obj, "status") ?? Prop(obj, "contentStatus");
            var resolved = string.Equals(status, "resolved", StringComparison.OrdinalIgnoreCase);
            var author = Prop(obj, "creatorName") ?? Prop(obj, "lastModifierName");
            var created = ParseConfluenceDate(Prop(obj, "creationDate") ?? Prop(obj, "lastModificationDate"));

            _comments[id] = new XComment(id, pageId, parentId, inline, Prop(obj, "originalSelection"), resolved, author, created);
        }

        foreach (var c in _comments.Values)
        {
            var body = _commentBodies.GetValueOrDefault(c.Id) ?? string.Empty;
            var item = new SourceComment(c.Id, c.ParentId, c.Inline, c.Selection, body, c.AuthorKey, c.AuthorKey, c.CreatedAtUtc, c.Resolved);
            if (!_commentsByPage.TryGetValue(c.PageId, out var list))
            {
                list = [];
                _commentsByPage[c.PageId] = list;
            }

            list.Add(item);
        }

        // ── Space permissions (VIEWSPACE) ────────────────────────────────────────────────────
        // A space that has no SpacePermission rows at all is treated as unknown (Unavailable).
        // A space that has VIEWSPACE rows with explicit subjects is treated as restricted to those subjects.
        // A space that has VIEWSPACE rows with no userSubject/groupSubject (i.e., anonymous read) is treated as open.
        foreach (var obj in root.Elements("object").Where(o => ClassIs(o, "SpacePermission")))
        {
            var permType = Prop(obj, "type");
            if (!string.Equals(permType, "VIEWSPACE", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var spaceId = PropRef(obj, "space");
            if (string.IsNullOrEmpty(spaceId))
            {
                continue;
            }

            if (!_spaceViewPerms.TryGetValue(spaceId, out var list))
            {
                list = [];
                _spaceViewPerms[spaceId] = list;
            }

            var userKey = obj.Elements("property").FirstOrDefault(p => (p.Attribute("name")?.Value ?? string.Empty) == "userSubject")?.Element("id")?.Value?.Trim();
            var groupName = obj.Elements("property").FirstOrDefault(p => (p.Attribute("name")?.Value ?? string.Empty) == "groupSubject")?.Element("id")?.Value?.Trim();
            if (!string.IsNullOrEmpty(userKey))
            {
                list.Add(new SourceSubject(SourceSubjectKind.User, userKey, null));
            }
            else if (!string.IsNullOrEmpty(groupName))
            {
                list.Add(new SourceSubject(SourceSubjectKind.Group, groupName, null));
            }
            // A VIEWSPACE row with no subject means anonymous read; don't add a subject but mark the space as "open/readable".
        }

        // ── Attachments ───────────────────────────────────────────────────────────────────────
        foreach (var obj in root.Elements("object").Where(o => ClassIs(o, "Attachment")))
        {
            var id = IdOf(obj);
            var contentId = PropRef(obj, "content");
            var fileName = Prop(obj, "title") ?? Prop(obj, "fileName");
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(contentId) || string.IsNullOrEmpty(fileName))
            {
                continue;
            }
            var mediaType = Prop(obj, "contentType") ?? Prop(obj, "mediaType");
            var fileSize = long.TryParse(Prop(obj, "fileSize"), out var fs) ? fs : 0;
            var version = int.TryParse(Prop(obj, "version"), out var av) ? av : 1;

            if (!_attachments.TryGetValue(contentId, out var list))
            {
                list = [];
                _attachments[contentId] = list;
            }

            list.Add(new XAttachment(id, contentId, fileName, mediaType, fileSize, version));
        }
    }

    // ── Entity XML helpers ─────────────────────────────────────────────────────────────────────

    private static bool ClassIs(XElement obj, string className)
    {
        var cls = obj.Attribute("class")?.Value ?? string.Empty;
        return string.Equals(cls, className, StringComparison.OrdinalIgnoreCase)
            || cls.EndsWith("." + className, StringComparison.OrdinalIgnoreCase);
    }

    private static string? IdOf(XElement obj) => obj.Element("id")?.Value?.Trim();

    private static string? Prop(XElement obj, string name)
    {
        var el = obj.Elements("property").FirstOrDefault(p => (p.Attribute("name")?.Value ?? string.Empty) == name);
        return el?.Value?.Trim().NullIfEmpty();
    }

    private static string? PropRef(XElement obj, string name)
    {
        var el = obj.Elements("property").FirstOrDefault(p => (p.Attribute("name")?.Value ?? string.Empty) == name);
        return el?.Element("id")?.Value?.Trim().NullIfEmpty();
    }

    private static bool ContentClassIs(XElement bodyContent, string className)
    {
        var el = bodyContent.Elements("property").FirstOrDefault(p => (p.Attribute("name")?.Value ?? string.Empty) == "content");
        var cls = el?.Attribute("class")?.Value ?? string.Empty;
        return string.Equals(cls, className, StringComparison.OrdinalIgnoreCase)
            || cls.EndsWith("." + className, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeStorageBody(string body) => body.Replace("]] >", "]]>", StringComparison.Ordinal);

    private static DateTimeOffset ParseConfluenceDate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return DateTimeOffset.UnixEpoch;
        }

        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dt))
        {
            return new DateTimeOffset(dt, TimeSpan.Zero);
        }

        return DateTimeOffset.UnixEpoch;
    }
}

file static class StringExtensions
{
    public static string? NullIfEmpty(this string? s) => string.IsNullOrEmpty(s) ? null : s;
}
