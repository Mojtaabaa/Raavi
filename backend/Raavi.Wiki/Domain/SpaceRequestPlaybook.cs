using System.Text.Json;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Reusable request-follow-up checklist template per space (EKOS P3.06–P3.07).</summary>
public sealed class SpaceRequestPlaybook : Entity, ITenantOwned
{
    public const int MaxPerSpace = 30;
    public const int MaxNameLength = 120;

    private SpaceRequestPlaybook() { }

    public Guid TenantId { get; private set; }

    public Guid SpaceId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string StepsJson { get; private set; } = "[]";

    public DateTimeOffset UpdatedAt { get; private set; }

    public int Revision { get; private set; }

    public IReadOnlyList<string> Steps => JsonSerializer.Deserialize<List<string>>(StepsJson, DbJson.Options) ?? [];

    public static SpaceRequestPlaybook Create(Guid spaceId, string name, IReadOnlyList<string> steps, DateTimeOffset now)
    {
        var row = new SpaceRequestPlaybook { SpaceId = spaceId, UpdatedAt = now, Revision = 1 };
        row.Apply(name, steps);
        return row;
    }

    public void Update(string name, IReadOnlyList<string> steps, DateTimeOffset now)
    {
        Apply(name, steps);
        UpdatedAt = now;
        Revision++;
    }

    private void Apply(string name, IReadOnlyList<string> steps)
    {
        var n = (name ?? string.Empty).Trim();
        if (n.Length is 0 or > MaxNameLength)
        {
            throw new DomainException("request_playbook.name_invalid", $"Playbook name must be 1–{MaxNameLength} characters.");
        }

        var list = (steps ?? [])
            .Select(s => (s ?? string.Empty).Trim())
            .Where(s => s.Length > 0)
            .Take(SpacePageFieldSchema.MaxPlaybookSteps)
            .ToList();
        if (list.Count == 0)
        {
            throw new DomainException("request_playbook.steps_invalid", "Add at least one playbook step.");
        }

        if (list.Any(s => s.Length > SpacePageFieldSchema.MaxPlaybookStepLength))
        {
            throw new DomainException(
                "request_playbook.steps_invalid",
                $"Each step is limited to {SpacePageFieldSchema.MaxPlaybookStepLength} characters.");
        }

        Name = n;
        StepsJson = JsonSerializer.Serialize(list, DbJson.Options);
    }
}