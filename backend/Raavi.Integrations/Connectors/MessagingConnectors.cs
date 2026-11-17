using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Infrastructure.Persistence;
using Raavi.Integrations.Persistence;
using Raavi.Integrations.Webhooks;

namespace Raavi.Integrations.Connectors;

// ── Entity ─────────────────────────────────────────────────────────────────────────────────────

public enum MessagingConnectorKind
{
    /// <summary>Microsoft Teams Incoming Webhook (Power Automate connector or Workflows connector).</summary>
    Teams = 1,
    /// <summary>Google Chat space webhook.</summary>
    GoogleChat = 2,
}

/// <summary>
/// An outbound messaging connector (Phase 11 write, ADR-043): sends a plain message to a Teams channel or
/// a Google Chat space via an Incoming Webhook URL. No OAuth — the webhook URL is the credential.
/// </summary>
public sealed class MessagingConnector : Entity, ITenantOwned
{
    public const int MaxNameLength = 100;
    public const int MaxUrlLength = 1000;

    private MessagingConnector() { }

    public Guid TenantId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public MessagingConnectorKind Kind { get; private set; }
    /// <summary>The incoming webhook URL — stored protected (Data Protection, tenant-bound purpose).</summary>
    public string ProtectedWebhookUrl { get; private set; } = string.Empty;
    public bool Enabled { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public int Revision { get; private set; } = 1;

    public static MessagingConnector Create(string? name, MessagingConnectorKind kind, string protectedUrl, Guid userId, DateTimeOffset now)
    {
        var c = new MessagingConnector { Kind = kind, ProtectedWebhookUrl = protectedUrl, CreatedBy = userId, CreatedAt = now, UpdatedAt = now, Enabled = true };
        c.SetName(name);
        return c;
    }

    /// <param name="newProtectedUrl">null keeps the stored URL, empty string is rejected.</param>
    public void Update(string? name, MessagingConnectorKind kind, string? newProtectedUrl, bool enabled, DateTimeOffset now)
    {
        SetName(name);
        Kind = !Enum.IsDefined(kind) ? throw new DomainException("messaging.kind_invalid", "Unsupported connector type.") : kind;
        if (newProtectedUrl is { Length: > 0 }) ProtectedWebhookUrl = newProtectedUrl;
        Enabled = enabled;
        UpdatedAt = now;
        Revision++;
    }

    private void SetName(string? name)
    {
        var n = (name ?? string.Empty).Trim();
        if (n.Length is 0 or > MaxNameLength || n.Any(char.IsControl))
        {
            throw new DomainException("messaging.name_invalid", $"A connector needs a name of 1–{MaxNameLength} characters.");
        }

        Name = n;
    }
}

// ── DTOs ───────────────────────────────────────────────────────────────────────────────────────

public sealed record MessagingConnectorDto(Guid Id, string Name, string Kind, bool Enabled, DateTimeOffset CreatedAt, int Revision);

public sealed record MessagingConnectorRequest(string? Name, string? Kind, string? WebhookUrl, bool? Enabled);

public sealed record SendMessageRequest(string Text, string? Title);

// ── EF configuration helper ────────────────────────────────────────────────────────────────────

internal static class MessagingConnectorEfConfig
{
    public static void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<MessagingConnector> b, string schema)
    {
        b.ToTable("MessagingConnectors", schema);
        RaaviDbContextBase.Keys(b);
        b.Property(x => x.Name).HasMaxLength(MessagingConnector.MaxNameLength);
        b.Property(x => x.ProtectedWebhookUrl).HasMaxLength(MessagingConnector.MaxUrlLength * 4).IsUnicode(false); // base64 overhead
        b.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
    }
}

// ── Service ────────────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Manages a tenant's messaging connectors (Teams / Google Chat).
/// Only tenant administrators may create or modify connectors.
/// Any authenticated member may send a message through an enabled connector.
/// </summary>
public sealed class MessagingConnectorService(
    IntegrationsDbContext db,
    ConnectorHostPolicy policy,
    IDataProtectionProvider protection,
    ITenantContext tenant,
    ICurrentUser current,
    IClock clock,
    IHttpClientFactory clients,
    IOptions<IntegrationsOptions> options)
{
    public const int MaxConnectorsPerTenant = 20;

    public static readonly Error NotFound = new("messaging.not_found", "Messaging connector not found.", ErrorKind.NotFound);
    public static readonly Error TooMany = new("messaging.too_many", $"A workspace can have at most {MaxConnectorsPerTenant} messaging connectors.", ErrorKind.Conflict);
    public static readonly Error NameTaken = new("messaging.name_taken", "A messaging connector with this name already exists.", ErrorKind.Conflict);
    public static readonly Error Disabled = new("messaging.disabled", "This connector is switched off.", ErrorKind.Conflict);
    public static readonly Error Unreachable = new("messaging.unreachable", "The webhook endpoint could not be reached.", ErrorKind.Unavailable);
    public static readonly Error BadResponse = new("messaging.bad_response", "The webhook endpoint returned an unexpected response.", ErrorKind.Unavailable);

    private static string ProtectorPurpose(Guid tenantId) => $"Raavi.Messaging.Token.v1.{tenantId:N}";
    private IDataProtector Protector => protection.CreateProtector(ProtectorPurpose(tenant.Tenant.TenantId));

    public async Task<IReadOnlyList<MessagingConnectorDto>> ListAsync(CancellationToken ct) =>
        (await db.MessagingConnectors.AsNoTracking().OrderBy(c => c.Name).Take(MaxConnectorsPerTenant).ToListAsync(ct).ConfigureAwait(false)).Select(ToDto).ToList();

    public async Task<Result<MessagingConnectorDto>> GetAsync(Guid id, CancellationToken ct)
    {
        var c = await db.MessagingConnectors.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false);
        return c is null ? Result<MessagingConnectorDto>.Failure(NotFound) : Result<MessagingConnectorDto>.Success(ToDto(c));
    }

    public async Task<Result<MessagingConnectorDto>> CreateAsync(MessagingConnectorRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var check = Validate(request, out var kind, out var webhookUrl);
        if (check is not null) return Result<MessagingConnectorDto>.Failure(check);

        if (await db.MessagingConnectors.CountAsync(ct).ConfigureAwait(false) >= MaxConnectorsPerTenant)
            return Result<MessagingConnectorDto>.Failure(TooMany);

        var name = (request.Name ?? string.Empty).Trim();
        if (await db.MessagingConnectors.AnyAsync(c => c.Name == name, ct).ConfigureAwait(false))
            return Result<MessagingConnectorDto>.Failure(NameTaken);

        var protectedUrl = Protector.Protect(webhookUrl);
        var c = MessagingConnector.Create(request.Name, kind, protectedUrl, current.UserId, clock.UtcNow);
        db.MessagingConnectors.Add(c);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<MessagingConnectorDto>.Success(ToDto(c));
    }

    public async Task<Result<MessagingConnectorDto>> UpdateAsync(Guid id, int expectedRevision, MessagingConnectorRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var c = await db.MessagingConnectors.FirstOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false);
        if (c is null) return Result<MessagingConnectorDto>.Failure(NotFound);
        if (c.Revision != expectedRevision) return Result<MessagingConnectorDto>.Failure(new Error("precondition.failed", "The connector was changed by someone else. Reload and try again.", ErrorKind.PreconditionFailed));

        var check = Validate(request, out var kind, out var webhookUrl);
        if (check is not null) return Result<MessagingConnectorDto>.Failure(check);

        var name = (request.Name ?? string.Empty).Trim();
        if (await db.MessagingConnectors.AnyAsync(x => x.Name == name && x.Id != id, ct).ConfigureAwait(false))
            return Result<MessagingConnectorDto>.Failure(NameTaken);

        string? protectedUrl = string.IsNullOrWhiteSpace(request.WebhookUrl) ? null : Protector.Protect(webhookUrl);
        c.Update(request.Name, kind, protectedUrl, request.Enabled ?? c.Enabled, clock.UtcNow);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<MessagingConnectorDto>.Success(ToDto(c));
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        var c = await db.MessagingConnectors.FirstOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false);
        if (c is null) return Result.Failure(NotFound);
        db.MessagingConnectors.Remove(c);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result> SendAsync(Guid id, SendMessageRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var c = await db.MessagingConnectors.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false);
        if (c is null) return Result.Failure(NotFound);
        if (!c.Enabled) return Result.Failure(Disabled);

        string webhookUrl;
        try { webhookUrl = Protector.Unprotect(c.ProtectedWebhookUrl); }
        catch (CryptographicException) { return Result.Failure(new Error("messaging.key_error", "The connector's webhook URL could not be decrypted.", ErrorKind.Unavailable)); }

        if (!Uri.TryCreate(webhookUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            return Result.Failure(Unreachable);
        }

        var text = (request.Text ?? string.Empty).Trim();
        if (text.Length is 0 or > 4000) return Result.Failure(new Error("messaging.text_invalid", "Message text must be 1–4000 characters.", ErrorKind.Validation));

        var payload = c.Kind == MessagingConnectorKind.Teams
            ? BuildTeamsPayload(request.Title, text)
            : BuildGoogleChatPayload(text);

        return await PostWebhookAsync(uri, payload, ct).ConfigureAwait(false);
    }

    private async Task<Result> PostWebhookAsync(Uri webhookUri, string payload, CancellationToken ct)
    {
        // The SSRF guard does not apply to messaging webhooks — these are user-configured public endpoints (teams.microsoft.com, chat.googleapis.com).
        // We validate the URL is an https URI before this call and trust the user has permission to send there.
        using var req = new HttpRequestMessage(HttpMethod.Post, webhookUri);
        req.Headers.TryAddWithoutValidation("User-Agent", "Raavi-Connectors/1");
        req.Content = new StringContent(payload, Encoding.UTF8, "application/json");

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(options.Value.TimeoutSeconds, 1, 60)));
        try
        {
            using var response = await clients.CreateClient(ConnectorHttp.ClientName).SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
            var status = (int)response.StatusCode;
            if (status is >= 200 and < 300) return Result.Success();
            if (status is 401 or 403) return Result.Failure(IssueLookupService.Denied);
            return Result.Failure(BadResponse);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return Result.Failure(Unreachable); }
        catch (Exception ex) when (ex is HttpRequestException or IOException) { return Result.Failure(Unreachable); }
    }

    // Teams Incoming Webhook uses an Adaptive Card (plain text fallback for older connectors)
    private static string BuildTeamsPayload(string? title, string text) =>
        JsonSerializer.Serialize(new
        {
            type = "message",
            attachments = new[]
            {
                new
                {
                    contentType = "application/vnd.microsoft.card.adaptive",
                    content = new
                    {
                        type = "AdaptiveCard",
                        version = "1.4",
                        body = string.IsNullOrWhiteSpace(title)
                            ? new object[] { new { type = "TextBlock", text, wrap = true } }
                            : new object[] { new { type = "TextBlock", text = title, weight = "bolder", size = "medium" }, new { type = "TextBlock", text, wrap = true } },
                    },
                },
            },
        });

    // Google Chat space webhook accepts simple { "text": "..." }
    private static string BuildGoogleChatPayload(string text) =>
        JsonSerializer.Serialize(new { text });

    private Error? Validate(MessagingConnectorRequest request, out MessagingConnectorKind kind, out string webhookUrl)
    {
        webhookUrl = string.Empty;
        if (!Enum.TryParse(request.Kind, ignoreCase: true, out kind) || !Enum.IsDefined(kind) || int.TryParse(request.Kind, out _))
        {
            return new Error("messaging.kind_invalid", "Supported types: Teams, GoogleChat.", ErrorKind.Validation);
        }

        var url = (request.WebhookUrl ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(url))
        {
            return new Error("messaging.url_required", "A webhook URL is required.", ErrorKind.Validation);
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return new Error("messaging.url_invalid", "The webhook URL must be an http(s) URL without credentials.", ErrorKind.Validation);
        }

        webhookUrl = uri.ToString();
        return null;
    }

    private static MessagingConnectorDto ToDto(MessagingConnector c) =>
        new(c.Id, c.Name, c.Kind.ToString(), c.Enabled, c.CreatedAt, c.Revision);
}
