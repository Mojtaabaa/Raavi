using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Jobs;
using Raavi.Application.Abstractions.Migration;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Infrastructure.Http;
using Raavi.Migration.Confluence;
using Raavi.Migration.Persistence;

namespace Raavi.Migration;

public sealed record CreateMigrationRequest(
    string? Url, string? Token, IReadOnlyList<string>? Spaces, IReadOnlyDictionary<string, string>? KeyMap, bool? DryRun, bool? Reconvert = null, bool? MapUsersByEmail = null,
    IReadOnlyDictionary<string, string>? UserMap = null, Guid? JiraConnectorId = null, bool? ImportJiraLinks = null, IReadOnlyList<string>? JiraRemoteLinkProjectKeys = null,
    string? SpacePermissionsXmlArchivePath = null);

public sealed record StartMigrationRequest(string? Token);

public sealed record UpdateMigrationRequest(
    IReadOnlyList<string>? Spaces,
    IReadOnlyDictionary<string, string>? KeyMap,
    bool? Reconvert,
    bool? MapUsersByEmail,
    IReadOnlyDictionary<string, string>? UserMap,
    Guid? JiraConnectorId,
    bool? ImportJiraLinks,
    IReadOnlyList<string>? JiraRemoteLinkProjectKeys,
    string? SpacePermissionsXmlArchivePath);

public sealed record MigrationFailedPageDto(
    DateTimeOffset At,
    string Code,
    string SourceRef,
    string Message,
    string? SpaceKey,
    string? ConfluenceUrl,
    Guid? RaaviContentId,
    string? Title);

public sealed record MigrationJobOptionsDto(
    IReadOnlyList<string>? Spaces,
    IReadOnlyDictionary<string, string>? KeyMap,
    bool Reconvert,
    bool MapUsersByEmail,
    IReadOnlyDictionary<string, string>? UserMap,
    Guid? JiraConnectorId,
    bool ImportJiraLinks,
    IReadOnlyList<string>? JiraRemoteLinkProjectKeys,
    string? SpacePermissionsXmlArchivePath,
    DateTimeOffset? DeltaSinceUtc);

public sealed record ConfluenceSyncSettingsRequest(IReadOnlyList<string>? Spaces, IReadOnlyDictionary<string, string>? KeyMap);

public sealed record ConfluenceDeltaSyncRequest(string? Token, IReadOnlyList<string>? Spaces, IReadOnlyDictionary<string, string>? KeyMap);

public sealed record MigrationJobDto(
    Guid Id, string SourceUrl, string? SourceVersion, string Mode, string Status, string? Control, DateTimeOffset CreatedAt, DateTimeOffset? StartedAt, DateTimeOffset? FinishedAt,
    string? CurrentOperation, int SpacesTotal, int SpacesDone, int PagesTotal, int PagesDone, int PagesFailed, int VersionsDone, int Warnings, bool HasReport, bool CanResume,
    MigrationJobOptionsDto Options);

public sealed record MigrationEventDto(DateTimeOffset At, string Level, string Code, string? SourceRef, string Message);

/// <summary>Administration of Confluence migrations for the current workspace. Callers are tenant administrators (endpoint policy).</summary>
public sealed class MigrationService(
    MigrationDbContext db,
    SourceHostPolicy hostPolicy,
    IConfluenceSourceFactory sources,
    ITenantJobScheduler scheduler,
    ICurrentUser current,
    ITenantContext tenant,
    IDataProtectionProvider protection,
    IClock clock,
    IMigrationImportedContentLookup contentLookup)
{
    private static readonly Error NotFound = new("migration.not_found", "Migration not found.", ErrorKind.NotFound);
    private static readonly Error Running = new("migration.running", "Stop the migration before changing or deleting it.", ErrorKind.Conflict);
    private static readonly Error SyncRunning = new("migration.sync_running", "Wait for the current migration or sync to finish before starting another.", ErrorKind.Conflict);
    private static readonly Error NoConfluence = new("confluence.not_configured", "Configure the Confluence connection (address and token) before syncing.", ErrorKind.Validation);

    private IDataProtector Protector => protection.CreateProtector(ConfluenceMigrationJob.TokenPurpose(tenant.Tenant.TenantId));

    public async Task<IReadOnlyList<MigrationJobDto>> ListAsync(CancellationToken ct) =>
        (await db.Jobs.AsNoTracking().OrderByDescending(j => j.CreatedAt).Take(50).ToListAsync(ct).ConfigureAwait(false)).Select(ToDto).ToList();

    public async Task<Result<MigrationJobDto>> GetAsync(Guid id, CancellationToken ct)
    {
        var job = await db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == id, ct).ConfigureAwait(false);
        return job is null ? Result<MigrationJobDto>.Failure(NotFound) : Result<MigrationJobDto>.Success(ToDto(job));
    }

    /// <summary>Validates the source address (allow-list), proves the token by reading the source version, and records the job. Nothing is read or written yet.</summary>
    public async Task<Result<MigrationJobDto>> CreateAsync(CreateMigrationRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return Result<MigrationJobDto>.Failure(new Error("migration.token_required", "An access token for the source is required."));
        }

        try
        {
            var baseUrl = hostPolicy.Validate(request.Url);
            using var source = sources.Create(baseUrl, request.Token);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(45));
            var info = await source.DetectAsync(timeout.Token).ConfigureAwait(false);

            var options = JsonSerializer.Serialize(new MigrationJobOptions(
                request.Spaces?.Where(s => !string.IsNullOrWhiteSpace(s)).Take(200).ToList(),
                request.KeyMap,
                request.Reconvert == true,
                request.MapUsersByEmail == true,
                request.UserMap,
                request.JiraConnectorId,
                request.ImportJiraLinks == true,
                request.JiraRemoteLinkProjectKeys?.Where(k => !string.IsNullOrWhiteSpace(k)).Select(k => k.Trim().ToUpperInvariant()).Take(50).ToList(),
                string.IsNullOrWhiteSpace(request.SpacePermissionsXmlArchivePath) ? null : request.SpacePermissionsXmlArchivePath.Trim()), MigrationJobOptions.Json);
            var job = MigrationJob.Create((int)ConfluenceSourceKind.RestApi, baseUrl.AbsoluteUri, SourceKeys.Of(baseUrl), request.DryRun == false ? MigrationMode.Execute : MigrationMode.DryRun,
                options, Protector.Protect(request.Token), current.UserId, clock.UtcNow);
            db.Jobs.Add(job);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<MigrationJobDto>.Success(ToDto(job) with { SourceVersion = $"{info.Version}" });
        }
        catch (ConfluenceSourceException ex)
        {
            return Result<MigrationJobDto>.Failure(new Error(ex.Code, ex.Message));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Result<MigrationJobDto>.Failure(new Error("source.timeout", "The source did not answer in time."));
        }
    }

    public async Task<Result<MigrationJobDto>> StartAsync(Guid id, StartMigrationRequest? request, CancellationToken ct)
    {
        var job = await db.Jobs.FirstOrDefaultAsync(j => j.Id == id, ct).ConfigureAwait(false);
        if (job is null)
        {
            return Result<MigrationJobDto>.Failure(NotFound);
        }

        try
        {
            if (!string.IsNullOrWhiteSpace(request?.Token))
            {
                job.SetToken(Protector.Protect(request.Token));
            }

            if (job.ProtectedToken is null)
            {
                return Result<MigrationJobDto>.Failure(new Error("migration.token_required", "Provide the source access token to start this migration."));
            }

            job.Queue();
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await db.Jobs.Where(j => j.Id == id).ExecuteUpdateAsync(s => s.SetProperty(j => j.Control, MigrationControl.None), ct).ConfigureAwait(false);
            scheduler.Enqueue<ConfluenceMigrationJob, MigrationJobArgs>(new MigrationJobArgs(job.Id));
            return Result<MigrationJobDto>.Success(ToDto(job));
        }
        catch (Raavi.Domain.Common.DomainException ex)
        {
            return Result<MigrationJobDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Conflict));
        }
    }

    public Task<Result<MigrationJobDto>> PauseAsync(Guid id, CancellationToken ct) => RequestAsync(id, MigrationControl.Pause, ct);

    public Task<Result<MigrationJobDto>> CancelAsync(Guid id, CancellationToken ct) => RequestAsync(id, MigrationControl.Cancel, ct);

    public async Task<Result<MigrationJobDto>> UpdateAsync(Guid id, UpdateMigrationRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var job = await db.Jobs.FirstOrDefaultAsync(j => j.Id == id, ct).ConfigureAwait(false);
        if (job is null)
        {
            return Result<MigrationJobDto>.Failure(NotFound);
        }

        if (job.IsActive)
        {
            return Result<MigrationJobDto>.Failure(Running);
        }

        var current = JsonSerializer.Deserialize<MigrationJobOptions>(job.OptionsJson, MigrationJobOptions.Json) ?? new MigrationJobOptions(null, null);
        var options = JsonSerializer.Serialize(new MigrationJobOptions(
            request.Spaces?.Where(s => !string.IsNullOrWhiteSpace(s)).Take(200).ToList() ?? current.Spaces,
            request.KeyMap ?? current.KeyMap,
            request.Reconvert ?? current.Reconvert,
            request.MapUsersByEmail ?? current.MapUsersByEmail,
            request.UserMap ?? current.UserMap,
            request.JiraConnectorId ?? current.JiraConnectorId,
            request.ImportJiraLinks ?? current.ImportJiraLinks,
            request.JiraRemoteLinkProjectKeys?.Where(k => !string.IsNullOrWhiteSpace(k)).Select(k => k.Trim().ToUpperInvariant()).Take(50).ToList()
                ?? current.JiraRemoteLinkProjectKeys,
            request.SpacePermissionsXmlArchivePath is null ? current.SpacePermissionsXmlArchivePath : (string.IsNullOrWhiteSpace(request.SpacePermissionsXmlArchivePath) ? null : request.SpacePermissionsXmlArchivePath.Trim()),
            current.ScheduleSearchReindex,
            current.DeltaSinceUtc), MigrationJobOptions.Json);
        job.PatchOptions(options);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<MigrationJobDto>.Success(ToDto(job));
    }

    public async Task<Result<ConfluenceConnectionAdmin>> UpdateSyncSettingsAsync(ConfluenceSyncSettingsRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var row = await db.ConfluenceConnections.FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result<ConfluenceConnectionAdmin>.Failure(NoConfluence);
        }

        var spaces = request.Spaces?.Where(s => !string.IsNullOrWhiteSpace(s)).Take(200).ToList();
        row.UpdateSyncSettings(spaces, request.KeyMap);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<ConfluenceConnectionAdmin>.Success(new ConfluenceConnectionAdmin(row.BaseUrl, row.ProtectedToken is not null, row.LastDeltaSyncAt, row.ReadSyncSpaces(), row.ReadSyncKeyMap()));
    }

    public async Task<Result<MigrationJobDto>> SyncDeltaAsync(ConfluenceDeltaSyncRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await db.Jobs.AnyAsync(j => j.Status == MigrationStatus.Queued || j.Status == MigrationStatus.Running, ct).ConfigureAwait(false))
        {
            return Result<MigrationJobDto>.Failure(SyncRunning);
        }

        var conn = await db.ConfluenceConnections.FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (conn is null || conn.ProtectedToken is null)
        {
            return Result<MigrationJobDto>.Failure(NoConfluence);
        }

        string token;
        if (!string.IsNullOrWhiteSpace(request.Token))
        {
            token = request.Token.Trim();
        }
        else
        {
            try
            {
                token = protection.CreateProtector(ConfluenceConnectionTokens.Purpose(tenant.Tenant.TenantId)).Unprotect(conn.ProtectedToken);
            }
            catch (System.Security.Cryptography.CryptographicException)
            {
                return Result<MigrationJobDto>.Failure(new Error("confluence.token_unreadable", "The stored token could not be read; provide a new one."));
            }
        }

        Uri baseUrl;
        try
        {
            baseUrl = hostPolicy.Validate(conn.BaseUrl);
        }
        catch (ConfluenceSourceException ex)
        {
            return Result<MigrationJobDto>.Failure(new Error(ex.Code, ex.Message));
        }

        var spaces = request.Spaces is { Count: > 0 } ? request.Spaces : conn.ReadSyncSpaces();
        var keyMap = request.KeyMap ?? conn.ReadSyncKeyMap();
        if (request.Spaces is not null || request.KeyMap is not null)
        {
            conn.UpdateSyncSettings(spaces, keyMap);
        }

        var overlap = TimeSpan.FromMinutes(5);
        var since = conn.LastDeltaSyncAt?.Subtract(overlap) ?? clock.UtcNow.AddDays(-90);
        var options = JsonSerializer.Serialize(new MigrationJobOptions(
            spaces?.Where(s => !string.IsNullOrWhiteSpace(s)).Take(200).ToList(),
            keyMap,
            DeltaSinceUtc: since,
            ScheduleSearchReindex: true), MigrationJobOptions.Json);

        var job = MigrationJob.Create(
            (int)ConfluenceSourceKind.RestApi,
            baseUrl.AbsoluteUri,
            SourceKeys.Of(baseUrl),
            MigrationMode.DeltaExecute,
            options,
            Protector.Protect(token),
            current.UserId,
            clock.UtcNow);
        db.Jobs.Add(job);
        job.Queue();
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        scheduler.Enqueue<ConfluenceMigrationJob, MigrationJobArgs>(new MigrationJobArgs(job.Id));
        return Result<MigrationJobDto>.Success(ToDto(job));
    }

    public async Task<Result<bool>> DeleteAsync(Guid id, CancellationToken ct)
    {
        var job = await db.Jobs.FirstOrDefaultAsync(j => j.Id == id, ct).ConfigureAwait(false);
        if (job is null)
        {
            return Result<bool>.Failure(NotFound);
        }

        if (job.IsActive)
        {
            return Result<bool>.Failure(Running);
        }

        await db.Events.Where(e => e.JobId == id).ExecuteDeleteAsync(ct).ConfigureAwait(false);
        db.Jobs.Remove(job);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<bool>.Success(true);
    }

    public async Task<Result<IReadOnlyList<MigrationFailedPageDto>>> FailedPagesAsync(Guid id, CancellationToken ct)
    {
        var job = await db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == id, ct).ConfigureAwait(false);
        if (job is null)
        {
            return Result<IReadOnlyList<MigrationFailedPageDto>>.Failure(NotFound);
        }

        var sourceSystem = SourceKeys.System(job.SourceKey);
        var errors = await db.Events.AsNoTracking()
            .Where(e => e.JobId == id && e.Level == MigrationEventLevel.Error)
            .OrderBy(e => e.At)
            .Take(500)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        var list = new List<MigrationFailedPageDto>(errors.Count);
        foreach (var e in errors)
        {
            string? confluenceUrl = null;
            Guid? raaviId = null;
            string? title = null;
            string? spaceKey = null;
            if (MigrationSourceRef.TryParsePageRef(e.SourceRef, out var sk, out var pageId, out title))
            {
                spaceKey = sk;
                confluenceUrl = MigrationSourceRef.ConfluenceViewUrl(job.SourceUrl, pageId);
                raaviId = await contentLookup.FindContentIdBySourceAsync(sourceSystem, pageId, ct).ConfigureAwait(false);
            }

            list.Add(new MigrationFailedPageDto(e.At, e.Code, e.SourceRef ?? string.Empty, e.Message, spaceKey, confluenceUrl, raaviId, title));
        }

        return Result<IReadOnlyList<MigrationFailedPageDto>>.Success(list);
    }

    private async Task<Result<MigrationJobDto>> RequestAsync(Guid id, MigrationControl control, CancellationToken ct)
    {
        var job = await db.Jobs.FirstOrDefaultAsync(j => j.Id == id, ct).ConfigureAwait(false);
        if (job is null)
        {
            return Result<MigrationJobDto>.Failure(NotFound);
        }

        if (job.IsActive)
        {
            // The runner honours it between pages.
            await db.Jobs.Where(j => j.Id == id).ExecuteUpdateAsync(s => s.SetProperty(j => j.Control, control), ct).ConfigureAwait(false);
            job = await db.Jobs.AsNoTracking().FirstAsync(j => j.Id == id, ct).ConfigureAwait(false);
        }
        else if (control == MigrationControl.Cancel && !job.IsFinished)
        {
            job.Finish(MigrationStatus.Cancelled, null, clock.UtcNow);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        else
        {
            return Result<MigrationJobDto>.Failure(new Error("migration.not_running", "This migration is not running.", ErrorKind.Conflict));
        }

        return Result<MigrationJobDto>.Success(ToDto(job));
    }

    public async Task<Result<IReadOnlyList<MigrationEventDto>>> EventsAsync(Guid id, string? level, int take, CancellationToken ct)
    {
        if (!await db.Jobs.AnyAsync(j => j.Id == id, ct).ConfigureAwait(false))
        {
            return Result<IReadOnlyList<MigrationEventDto>>.Failure(NotFound);
        }

        var query = db.Events.AsNoTracking().Where(e => e.JobId == id);
        if (Enum.TryParse<MigrationEventLevel>(level, true, out var lv))
        {
            query = query.Where(e => e.Level == lv);
        }

        var rows = await query.OrderBy(e => e.At).Take(Math.Clamp(take, 1, 500)).ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<MigrationEventDto>>.Success(rows.Select(e => new MigrationEventDto(e.At, e.Level.ToString(), e.Code, e.SourceRef, e.Message)).ToList());
    }

    public async Task<Result<JsonElement>> ReportAsync(Guid id, CancellationToken ct)
    {
        var job = await db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == id, ct).ConfigureAwait(false);
        if (job is null)
        {
            return Result<JsonElement>.Failure(NotFound);
        }

        return job.ReportJson is null
            ? Result<JsonElement>.Failure(new Error("migration.no_report", "The migration has not produced a report yet.", ErrorKind.NotFound))
            : Result<JsonElement>.Success(JsonDocument.Parse(job.ReportJson).RootElement.Clone());
    }

    private static MigrationJobDto ToDto(MigrationJob j)
    {
        var o = JsonSerializer.Deserialize<MigrationJobOptions>(j.OptionsJson, MigrationJobOptions.Json) ?? new MigrationJobOptions(null, null);
        var opts = new MigrationJobOptionsDto(
            o.Spaces,
            o.KeyMap,
            o.Reconvert,
            o.MapUsersByEmail,
            o.UserMap,
            o.JiraConnectorId,
            o.ImportJiraLinks,
            o.JiraRemoteLinkProjectKeys,
            o.SpacePermissionsXmlArchivePath,
            o.DeltaSinceUtc);
        return new(
            j.Id, j.SourceUrl, j.SourceVersion, j.Mode.ToString(), j.Status.ToString(), j.Control == MigrationControl.None ? null : j.Control.ToString(), j.CreatedAt, j.StartedAt, j.FinishedAt,
            j.CurrentOperation, j.SpacesTotal, j.SpacesDone, j.PagesTotal, j.PagesDone, j.PagesFailed, j.VersionsDone, j.WarningCount, j.ReportJson is not null,
            j.Status is MigrationStatus.Paused or MigrationStatus.Failed or MigrationStatus.Cancelled or MigrationStatus.CompletedWithErrors,
            opts);
    }
}

public static class MigrationEndpoints
{
    public static void MapMigrationEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var g = api.MapGroup("/migrations/confluence").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapGet("", async (MigrationService svc, CancellationToken ct) => Results.Ok(await svc.ListAsync(ct).ConfigureAwait(false)));
        g.MapPost("", async (CreateMigrationRequest body, MigrationService svc, CancellationToken ct) =>
            (await svc.CreateAsync(body, ct).ConfigureAwait(false)).ToHttp(j => Results.Created($"/api/v1/migrations/confluence/{j.Id}", j)));
        g.MapGet("/connection", async (IConfluencePageReader reader, CancellationToken ct) => (await reader.GetConnectionAdminAsync(ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPut("/connection", async (UpdateConfluenceConnectionRequest body, IConfluencePageReader reader, CancellationToken ct) =>
            (await reader.UpdateConnectionAdminAsync(body.Url, body.Token, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPut("/sync-settings", async (ConfluenceSyncSettingsRequest body, MigrationService svc, CancellationToken ct) =>
            (await svc.UpdateSyncSettingsAsync(body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/sync", async (ConfluenceDeltaSyncRequest body, MigrationService svc, CancellationToken ct) =>
            (await svc.SyncDeltaAsync(body, ct).ConfigureAwait(false)).ToHttp(j => Results.Created($"/api/v1/migrations/confluence/{j.Id}", j)));
        g.MapGet("/{id:guid}", async (Guid id, MigrationService svc, CancellationToken ct) => (await svc.GetAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/{id:guid}/start", async (Guid id, StartMigrationRequest? body, MigrationService svc, CancellationToken ct) => (await svc.StartAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/{id:guid}/pause", async (Guid id, MigrationService svc, CancellationToken ct) => (await svc.PauseAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPost("/{id:guid}/cancel", async (Guid id, MigrationService svc, CancellationToken ct) => (await svc.CancelAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapGet("/{id:guid}/events", async (Guid id, string? level, int? take, MigrationService svc, CancellationToken ct) =>
            (await svc.EventsAsync(id, level, take ?? 200, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapGet("/{id:guid}/report", async (Guid id, MigrationService svc, CancellationToken ct) => (await svc.ReportAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapPatch("/{id:guid}", async (Guid id, UpdateMigrationRequest body, MigrationService svc, CancellationToken ct) =>
            (await svc.UpdateAsync(id, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapDelete("/{id:guid}", async (Guid id, MigrationService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp(_ => Results.NoContent()));
        g.MapGet("/{id:guid}/failed-pages", async (Guid id, MigrationService svc, CancellationToken ct) =>
            (await svc.FailedPagesAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
    }
}
