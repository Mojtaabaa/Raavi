using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Domain.Common;
using Raavi.Infrastructure.Persistence;

namespace Raavi.Agents.Persistence;

public sealed class AgentOperation : Entity, ITenantOwned
{
    public const int MaxChannelLength = 32;
    public const int MaxClientIdLength = 128;
    public const int MaxOperationTypeLength = 64;
    public const int MaxStatusLength = 32;
    public const int MaxSummaryLength = 500;
    public const int MaxHashLength = 64;
    public const int MaxErrorCodeLength = 64;

    private AgentOperation() { }

    public Guid TenantId { get; private set; }

    public Guid RequestedByUserId { get; private set; }

    public string Channel { get; private set; } = string.Empty;

    public string? ClientId { get; private set; }

    public string OperationType { get; private set; } = string.Empty;

    public string Status { get; private set; } = AgentOperationStatus.PendingApproval;

    public string Summary { get; private set; } = string.Empty;

    public string ArgumentsJson { get; private set; } = "{}";

    public string ArgumentsHash { get; private set; } = string.Empty;

    public string PreviewJson { get; private set; } = "{}";

    public string? ResultJson { get; private set; }

    public string? ErrorCode { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public DateTimeOffset? RejectedAt { get; private set; }

    public DateTimeOffset? CommittedAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public static AgentOperation CreatePending(
        Guid tenantId,
        Guid userId,
        string channel,
        string? clientId,
        string operationType,
        string summary,
        string argumentsJson,
        string argumentsHash,
        string previewJson,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt) =>
        new()
        {
            TenantId = tenantId,
            RequestedByUserId = userId,
            Channel = channel,
            ClientId = clientId,
            OperationType = operationType,
            Summary = summary,
            ArgumentsJson = argumentsJson,
            ArgumentsHash = argumentsHash,
            PreviewJson = previewJson,
            CreatedAt = createdAt,
            ExpiresAt = expiresAt,
        };

    public void MarkApproved(DateTimeOffset now)
    {
        if (Status != AgentOperationStatus.PendingApproval)
        {
            throw new DomainException("agent.invalid_state", "Operation is not awaiting approval.");
        }

        Status = AgentOperationStatus.Approved;
        ApprovedAt = now;
    }

    public void MarkRejected(DateTimeOffset now)
    {
        if (Status != AgentOperationStatus.PendingApproval)
        {
            throw new DomainException("agent.invalid_state", "Operation is not awaiting approval.");
        }

        Status = AgentOperationStatus.Rejected;
        RejectedAt = now;
    }

    public void MarkCancelled(DateTimeOffset now)
    {
        if (Status is not (AgentOperationStatus.PendingApproval or AgentOperationStatus.Approved))
        {
            throw new DomainException("agent.invalid_state", "Operation cannot be cancelled.");
        }

        Status = AgentOperationStatus.Cancelled;
        CancelledAt = now;
    }

    public void MarkCommitted(string resultJson, DateTimeOffset now)
    {
        if (Status != AgentOperationStatus.Approved)
        {
            throw new DomainException("agent.invalid_state", "Operation is not approved.");
        }

        Status = AgentOperationStatus.Committed;
        ResultJson = resultJson;
        CommittedAt = now;
    }

    public void MarkFailed(string errorCode, DateTimeOffset now)
    {
        Status = AgentOperationStatus.Failed;
        ErrorCode = errorCode;
        CommittedAt = now;
    }

    public void MarkExpiredIfNeeded(DateTimeOffset now)
    {
        if (now < ExpiresAt)
        {
            return;
        }

        if (Status is AgentOperationStatus.PendingApproval or AgentOperationStatus.Approved)
        {
            Status = AgentOperationStatus.Expired;
        }
    }
}

public sealed class AgentsDbContext(DbContextOptions<AgentsDbContext> options, ITenantContext tenant)
    : RaaviDbContextBase(options, tenant)
{
    public const string HistorySchema = "agent";

    public DbSet<AgentOperation> Operations => Set<AgentOperation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new AgentOperationConfiguration());
        base.OnModelCreating(modelBuilder);
    }
}

internal sealed class AgentOperationConfiguration : IEntityTypeConfiguration<AgentOperation>
{
    public void Configure(EntityTypeBuilder<AgentOperation> b)
    {
        b.ToTable("Operations", AgentsDbContext.HistorySchema);
        b.HasKey(x => x.Id).IsClustered(false);
        b.HasAlternateKey(x => new { x.TenantId, x.Id }).IsClustered();
        b.Property(x => x.Channel).HasMaxLength(AgentOperation.MaxChannelLength).IsUnicode(false);
        b.Property(x => x.ClientId).HasMaxLength(AgentOperation.MaxClientIdLength);
        b.Property(x => x.OperationType).HasMaxLength(AgentOperation.MaxOperationTypeLength).IsUnicode(false);
        b.Property(x => x.Status).HasMaxLength(AgentOperation.MaxStatusLength).IsUnicode(false);
        b.Property(x => x.Summary).HasMaxLength(AgentOperation.MaxSummaryLength);
        b.Property(x => x.ArgumentsHash).HasMaxLength(AgentOperation.MaxHashLength).IsUnicode(false);
        b.Property(x => x.ErrorCode).HasMaxLength(AgentOperation.MaxErrorCodeLength).IsUnicode(false);
        b.Property(x => x.ArgumentsJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.PreviewJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.ResultJson).HasColumnType("nvarchar(max)");
        b.HasIndex(x => x.TenantId);
        b.HasIndex(x => new { x.TenantId, x.RequestedByUserId, x.Status, x.CreatedAt });
    }
}

public static class AgentsMigrations
{
    public static async Task ApplyAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        var scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateAsyncScope(services);
        await using (scope.ConfigureAwait(false))
        {
            var db = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<AgentsDbContext>(scope.ServiceProvider);
            await db.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}