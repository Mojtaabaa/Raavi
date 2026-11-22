using System.Text.Json;
using Raavi.Application.Abstractions.Features;
using Raavi.Domain.Common;

namespace Raavi.Tenancy.Domain;

/// <summary>Workspace-level narrowing of installation feature flags (tenant can only disable).</summary>
public sealed class TenantFeatureFlags : Entity, ITenantOwned
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private TenantFeatureFlags() { }

    public Guid TenantId { get; private set; }

  public string DisabledJson { get; private set; } = "[]";

    public byte[] RowVersion { get; private set; } = [];

    public static TenantFeatureFlags CreateEmpty() => new();

    public IReadOnlySet<string> GetDisabled()
    {
        if (string.IsNullOrWhiteSpace(DisabledJson))
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        try
        {
            var list = JsonSerializer.Deserialize<List<string>>(DisabledJson, JsonOptions) ?? [];
            var allowed = RaaviFeatures.TenantManageable.ToHashSet(StringComparer.Ordinal);
            return list.Where(allowed.Contains).ToHashSet(StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }
    }

    public void SetDisabled(IEnumerable<string> disabled)
    {
        var allowed = RaaviFeatures.TenantManageable.ToHashSet(StringComparer.Ordinal);
        var set = (disabled ?? []).Where(allowed.Contains).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        DisabledJson = JsonSerializer.Serialize(set, JsonOptions);
    }
}