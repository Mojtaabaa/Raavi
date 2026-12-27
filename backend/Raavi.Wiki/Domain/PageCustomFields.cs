using System.Text.Json;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Per-space schema for wiki page custom fields (EKOS P2.03). Reuses <see cref="DbColumn"/> typing from databases.</summary>
public sealed class SpacePageFieldSchema : Entity, ITenantOwned
{
    public const int MaxFields = 20;

    private SpacePageFieldSchema() { }

    public Guid TenantId { get; private set; }

    public Guid SpaceId { get; private set; }

    /// <summary>JSON array of <see cref="DbColumn"/>.</summary>
    public string FieldsJson { get; private set; } = "[]";

    public DateTimeOffset UpdatedAt { get; private set; }

    public int Revision { get; private set; }

    /// <summary>When enabled, members can submit new pages via the request form (P3.05).</summary>
    public bool RequestFormEnabled { get; private set; }

    /// <summary>Optional parent for requests created without an explicit parent.</summary>
    public Guid? RequestFormParentId { get; private set; }

    /// <summary>After submit, open an approval (when the space does not use publish approval).</summary>
    public bool RequestFormRequestApproval { get; private set; }

    public string RequestFormApprovalNote { get; private set; } = string.Empty;

    public string RequestFormApprovalUserIdsJson { get; private set; } = "[]";

    public string RequestFormApprovalGroupIdsJson { get; private set; } = "[]";

    public string RequestFormPlaybookJson { get; private set; } = "[]";

    /// <summary>When set, follow-up uses steps from <see cref="SpaceRequestPlaybook"/> instead of <see cref="RequestFormPlaybookJson"/>.</summary>
    public Guid? RequestFormPlaybookId { get; private set; }

    public const int MaxPlaybookSteps = 15;

    public const int MaxPlaybookStepLength = 200;

    public IReadOnlyList<DbColumn> Fields => JsonSerializer.Deserialize<List<DbColumn>>(FieldsJson, DbJson.Options) ?? [];

    public IReadOnlyList<Guid> RequestFormApprovalUserIds => JsonSerializer.Deserialize<List<Guid>>(RequestFormApprovalUserIdsJson, DbJson.Options) ?? [];

    public IReadOnlyList<Guid> RequestFormApprovalGroupIds => JsonSerializer.Deserialize<List<Guid>>(RequestFormApprovalGroupIdsJson, DbJson.Options) ?? [];

    public IReadOnlyList<string> RequestFormPlaybookSteps => JsonSerializer.Deserialize<List<string>>(RequestFormPlaybookJson, DbJson.Options) ?? [];

    public static SpacePageFieldSchema Create(Guid spaceId, DateTimeOffset now) =>
        new() { SpaceId = spaceId, UpdatedAt = now };

    public void SetFields(IReadOnlyList<DbColumnInput> input, DateTimeOffset now)
    {
        FieldsJson = JsonSerializer.Serialize(
            DbColumnSchema.Build(input, Fields, MaxFields, "page_fields.too_many"),
            DbJson.Options);
        UpdatedAt = now;
        Revision++;
    }

    public void SetRequestForm(bool enabled, Guid? parentId, DateTimeOffset now)
    {
        RequestFormEnabled = enabled;
        RequestFormParentId = parentId;
        UpdatedAt = now;
        Revision++;
    }

    public void SetRequestFollowUp(
        bool requestApproval,
        string? approvalNote,
        IReadOnlyList<Guid>? approvalUserIds,
        IReadOnlyList<Guid>? approvalGroupIds,
        IReadOnlyList<string>? playbookSteps,
        Guid? playbookId,
        DateTimeOffset now)
    {
        RequestFormRequestApproval = requestApproval;
        var note = (approvalNote ?? string.Empty).Trim();
        if (note.Length > ApprovalRequest.MaxNoteLength)
        {
            throw new DomainException("page_fields.approval_note_invalid", $"Approval notes are limited to {ApprovalRequest.MaxNoteLength} characters.");
        }

        RequestFormApprovalNote = note;
        var users = approvalUserIds?.Where(id => id != Guid.Empty).Distinct().ToList() ?? [];
        var groups = approvalGroupIds?.Where(id => id != Guid.Empty).Distinct().ToList() ?? [];
        if (users.Count + groups.Count > ApprovalRequest.MaxApprovers)
        {
            throw new DomainException("page_fields.approval_invalid", $"Choose at most {ApprovalRequest.MaxApprovers} approvers.");
        }

        if (requestApproval && users.Count + groups.Count == 0)
        {
            throw new DomainException("page_fields.approval_invalid", "Choose at least one approver when request approval is enabled.");
        }

        var steps = (playbookSteps ?? [])
            .Select(s => (s ?? string.Empty).Trim())
            .Where(s => s.Length > 0)
            .Take(MaxPlaybookSteps)
            .ToList();
        if (steps.Any(s => s.Length > MaxPlaybookStepLength))
        {
            throw new DomainException("page_fields.playbook_invalid", $"Each playbook step is limited to {MaxPlaybookStepLength} characters.");
        }

        if ((playbookSteps ?? []).Any(s => !string.IsNullOrWhiteSpace(s)) && steps.Count == 0)
        {
            throw new DomainException("page_fields.playbook_invalid", "Playbook steps cannot be blank.");
        }

        RequestFormApprovalUserIdsJson = JsonSerializer.Serialize(users, DbJson.Options);
        RequestFormApprovalGroupIdsJson = JsonSerializer.Serialize(groups, DbJson.Options);
        RequestFormPlaybookId = playbookId is { } id && id != Guid.Empty ? id : null;
        if (RequestFormPlaybookId is null)
        {
            RequestFormPlaybookJson = JsonSerializer.Serialize(steps, DbJson.Options);
        }
        else
        {
            RequestFormPlaybookJson = JsonSerializer.Serialize(Array.Empty<string>(), DbJson.Options);
        }

        UpdatedAt = now;
        Revision++;
    }
}

/// <summary>Validated custom field values for one wiki page (1:1 with <see cref="ContentNode"/>).</summary>
public sealed class ContentPageCustomFields : Entity, ITenantOwned
{
    private ContentPageCustomFields() { }

    public Guid TenantId { get; private set; }

    public Guid ContentId { get; private set; }

    /// <summary>JSON object: field id → typed value (same shape as database rows).</summary>
    public string ValuesJson { get; private set; } = "{}";

    public DateTimeOffset UpdatedAt { get; private set; }

    public int Revision { get; private set; }

    public IReadOnlyDictionary<string, JsonElement> Values =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(ValuesJson, DbJson.Options) ?? [];

    public static ContentPageCustomFields Create(Guid contentId, IReadOnlyList<DbColumn> fields, IReadOnlyDictionary<string, JsonElement>? values, DateTimeOffset now)
    {
        var row = new ContentPageCustomFields { ContentId = contentId, UpdatedAt = now, Revision = 1 };
        row.ValuesJson = DatabaseRow.Normalise(fields, values);
        return row;
    }

    public void Update(IReadOnlyList<DbColumn> fields, IReadOnlyDictionary<string, JsonElement>? values, DateTimeOffset now)
    {
        ValuesJson = DatabaseRow.Normalise(fields, values);
        UpdatedAt = now;
        Revision++;
    }
}