using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Per-user archive/snooze for unified inbox rows (stable client row keys).</summary>
public sealed class InboxRowDisposition : Entity, ITenantOwned
{
    public const int MaxRowKeyLength = 160;

    private InboxRowDisposition() { }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string RowKey { get; private set; } = "";

    public DateTimeOffset? ArchivedAt { get; private set; }

    public DateTimeOffset? SnoozeUntil { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static InboxRowDisposition Create(Guid userId, string rowKey, DateTimeOffset? archivedAt, DateTimeOffset? snoozeUntil, DateTimeOffset now) =>
        new()
        {
            UserId = userId,
            RowKey = NormalizeKey(rowKey),
            ArchivedAt = archivedAt,
            SnoozeUntil = snoozeUntil,
            UpdatedAt = now,
        };

    public void Apply(DateTimeOffset? archivedAt, DateTimeOffset? snoozeUntil, DateTimeOffset now)
    {
        ArchivedAt = archivedAt;
        SnoozeUntil = snoozeUntil;
        UpdatedAt = now;
    }

    public static string NormalizeKey(string rowKey)
    {
        if (string.IsNullOrWhiteSpace(rowKey) || rowKey.Length > MaxRowKeyLength)
        {
            throw new DomainException("inbox.row_key_invalid", "Inbox row key is invalid.");
        }

        return rowKey.Trim();
    }
}