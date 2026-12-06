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

    public IReadOnlyList<DbColumn> Fields => JsonSerializer.Deserialize<List<DbColumn>>(FieldsJson, DbJson.Options) ?? [];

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