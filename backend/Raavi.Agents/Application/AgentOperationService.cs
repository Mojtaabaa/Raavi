using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Raavi.Agents.Persistence;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Common;
using Raavi.Domain.Common;

namespace Raavi.Agents.Application;

public sealed class AgentOperationService(
    AgentsDbContext db,
    AgentOperationHandlerRegistry registry,
    ICurrentUser user,
    IHttpContextAccessor http,
    IOptions<AgentsOptions> options,
    TimeProvider clock,
    IAgentOperationNotifier notifier,
    ILogger<AgentOperationService> log)
{
    private readonly AgentsOptions _options = options.Value;

    public async Task<Result<PrepareAgentOperationResult>> PrepareAsync(PrepareAgentOperationRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!user.IsAuthenticated)
        {
            return Result<PrepareAgentOperationResult>.Failure(new Error("auth.required", "Authentication required.", ErrorKind.Forbidden));
        }

        if (string.IsNullOrWhiteSpace(request.OperationType) || string.IsNullOrWhiteSpace(request.Channel))
        {
            return Result<PrepareAgentOperationResult>.Failure(new Error("agent.invalid_request", "Operation type and channel are required."));
        }

        IAgentOperationHandler handler;
        try
        {
            handler = registry.Require(request.OperationType.Trim());
        }
        catch (InvalidOperationException)
        {
            return Result<PrepareAgentOperationResult>.Failure(new Error("agent.operation_unknown", "Unknown operation type."));
        }

        var normalized = await handler.NormalizeArgumentsAsync(request.Arguments, ct).ConfigureAwait(false);
        if (!normalized.IsSuccess)
        {
            return Result<PrepareAgentOperationResult>.Failure(normalized.Error!);
        }

        var preview = await handler.PreviewAsync(normalized.Value, ct).ConfigureAwait(false);
        if (!preview.IsSuccess)
        {
            return Result<PrepareAgentOperationResult>.Failure(preview.Error!);
        }

        var now = clock.GetUtcNow();
        var ttl = TimeSpan.FromMinutes(Math.Clamp(_options.DefaultTtlMinutes, 5, _options.MaxTtlMinutes));
        var expires = now.Add(ttl);
        var argsJson = normalized.Value.GetRawText();
        var hash = AgentArgumentsHash.Compute(normalized.Value);
        var previewJson = preview.Value.Preview.GetRawText();

        var op = AgentOperation.CreatePending(
            db.CurrentTenantId,
            user.UserId,
            request.Channel.Trim(),
            string.IsNullOrWhiteSpace(request.ClientId) ? null : request.ClientId.Trim(),
            request.OperationType.Trim(),
            preview.Value.Summary,
            argsJson,
            hash,
            previewJson,
            now,
            expires);

        db.Operations.Add(op);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        await NotifySafeAsync(op, AgentOperationNotificationPhases.PendingApproval, user.UserId, ct).ConfigureAwait(false);

        return Result<PrepareAgentOperationResult>.Success(new PrepareAgentOperationResult(
            op.Id,
            op.Summary,
            JsonDocument.Parse(op.PreviewJson).RootElement.Clone(),
            op.ExpiresAt));
    }

    public async Task<Result<AgentOperationListDto>> ListMineAsync(string? status, int skip, int take, CancellationToken ct)
    {
        if (!user.IsAuthenticated)
        {
            return Result<AgentOperationListDto>.Failure(new Error("auth.required", "Authentication required.", ErrorKind.Forbidden));
        }

        take = Math.Clamp(take, 1, 100);
        skip = Math.Max(0, skip);
        var now = clock.GetUtcNow();
        var q = db.Operations.AsNoTracking().Where(o => o.RequestedByUserId == user.UserId);
        if (!string.IsNullOrWhiteSpace(status))
        {
            q = q.Where(o => o.Status == status);
        }

        var total = await q.CountAsync(ct).ConfigureAwait(false);
        var rows = await q.OrderByDescending(o => o.CreatedAt).Skip(skip).Take(take).ToListAsync(ct).ConfigureAwait(false);
        foreach (var row in rows)
        {
            var before = row.Status;
            row.MarkExpiredIfNeeded(now);
            if (before != row.Status && row.Status == AgentOperationStatus.Expired)
            {
                await NotifySafeAsync(row, AgentOperationNotificationPhases.Expired, user.UserId, ct).ConfigureAwait(false);
            }
        }

        return Result<AgentOperationListDto>.Success(new AgentOperationListDto(rows.Select(ToDto).ToList(), total));
    }

  /// <summary>Aggregated agent-operation metrics for the current tenant (RLS-scoped).</summary>
    public async Task<Result<AgentOperationAnalyticsDto>> AnalyticsAsync(int days, CancellationToken ct)
    {
        if (!user.IsAuthenticated)
        {
            return Result<AgentOperationAnalyticsDto>.Failure(new Error("auth.required", "Authentication required.", ErrorKind.Forbidden));
        }

        days = Math.Clamp(days, 1, 365);
        var since = clock.GetUtcNow().AddDays(-days);
        var q = db.Operations.AsNoTracking().Where(o => o.CreatedAt >= since);

        var total = await q.CountAsync(ct).ConfigureAwait(false);
        var statusRows = await q.GroupBy(o => o.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct).ConfigureAwait(false);
        var channelRows = await q.GroupBy(o => o.Channel).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct).ConfigureAwait(false);
        var typeRows = await q.GroupBy(o => o.OperationType)
            .Select(g => new { g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(30)
            .ToListAsync(ct).ConfigureAwait(false);

        return Result<AgentOperationAnalyticsDto>.Success(new AgentOperationAnalyticsDto(
            days,
            total,
            statusRows.ToDictionary(x => x.Key, x => x.Count, StringComparer.Ordinal),
            channelRows.ToDictionary(x => x.Key, x => x.Count, StringComparer.Ordinal),
            typeRows.Select(x => new AgentOperationTypeCountDto(x.Key, x.Count)).ToList()));
    }

    public async Task<Result<AgentOperationDto>> GetAsync(Guid id, CancellationToken ct)
    {
        if (!user.IsAuthenticated)
        {
            return Result<AgentOperationDto>.Failure(new Error("auth.required", "Authentication required.", ErrorKind.Forbidden));
        }

        var op = await db.Operations.FirstOrDefaultAsync(o => o.Id == id, ct).ConfigureAwait(false);
        if (op is null || op.RequestedByUserId != user.UserId)
        {
            return Result<AgentOperationDto>.Failure(new Error("agent.not_found", "Operation not found.", ErrorKind.NotFound));
        }

        var before = op.Status;
        var now = clock.GetUtcNow();
        op.MarkExpiredIfNeeded(now);
        if (before != op.Status && op.Status == AgentOperationStatus.Expired)
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await NotifySafeAsync(op, AgentOperationNotificationPhases.Expired, user.UserId, ct).ConfigureAwait(false);
        }

        return Result<AgentOperationDto>.Success(ToDto(op));
    }

    public async Task<Result<AgentOperationDto>> ApproveAsync(Guid id, ApproveAgentOperationRequest request, CancellationToken ct)
    {
        if (!user.IsAuthenticated)
        {
            return Result<AgentOperationDto>.Failure(new Error("auth.required", "Authentication required.", ErrorKind.Forbidden));
        }

        if (AgentOperationAuth.IsPersonalAccessToken(http.HttpContext?.User))
        {
            return Result<AgentOperationDto>.Failure(new Error("agent.approval_requires_session", "Approval requires an interactive sign-in, not an API token.", ErrorKind.Forbidden));
        }

        var op = await db.Operations.FirstOrDefaultAsync(o => o.Id == id, ct).ConfigureAwait(false);
        if (op is null || op.RequestedByUserId != user.UserId)
        {
            return Result<AgentOperationDto>.Failure(new Error("agent.not_found", "Operation not found.", ErrorKind.NotFound));
        }

        var now = clock.GetUtcNow();
        op.MarkExpiredIfNeeded(now);
        if (op.Status == AgentOperationStatus.Expired)
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await NotifySafeAsync(op, AgentOperationNotificationPhases.Expired, user.UserId, ct).ConfigureAwait(false);
            return Result<AgentOperationDto>.Failure(new Error("agent.expired", "Operation has expired."));
        }

        try
        {
            op.MarkApproved(now);
        }
        catch (DomainException ex)
        {
            return Result<AgentOperationDto>.Failure(new Error(ex.Code, ex.Message));
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        await NotifySafeAsync(op, AgentOperationNotificationPhases.Approved, user.UserId, ct).ConfigureAwait(false);
        return Result<AgentOperationDto>.Success(ToDto(op));
    }

    public async Task<Result<AgentOperationDto>> RejectAsync(Guid id, RejectAgentOperationRequest request, CancellationToken ct)
    {
        if (!user.IsAuthenticated)
        {
            return Result<AgentOperationDto>.Failure(new Error("auth.required", "Authentication required.", ErrorKind.Forbidden));
        }

        if (AgentOperationAuth.IsPersonalAccessToken(http.HttpContext?.User))
        {
            return Result<AgentOperationDto>.Failure(new Error("agent.approval_requires_session", "Rejection requires an interactive sign-in, not an API token.", ErrorKind.Forbidden));
        }

        var op = await db.Operations.FirstOrDefaultAsync(o => o.Id == id, ct).ConfigureAwait(false);
        if (op is null || op.RequestedByUserId != user.UserId)
        {
            return Result<AgentOperationDto>.Failure(new Error("agent.not_found", "Operation not found.", ErrorKind.NotFound));
        }

        try
        {
            op.MarkRejected(clock.GetUtcNow());
        }
        catch (DomainException ex)
        {
            return Result<AgentOperationDto>.Failure(new Error(ex.Code, ex.Message));
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        await NotifySafeAsync(op, AgentOperationNotificationPhases.Rejected, user.UserId, ct).ConfigureAwait(false);
        return Result<AgentOperationDto>.Success(ToDto(op));
    }

    public async Task<Result<AgentOperationDto>> CancelAsync(Guid id, CancellationToken ct)
    {
        if (!user.IsAuthenticated)
        {
            return Result<AgentOperationDto>.Failure(new Error("auth.required", "Authentication required.", ErrorKind.Forbidden));
        }

        var op = await db.Operations.FirstOrDefaultAsync(o => o.Id == id, ct).ConfigureAwait(false);
        if (op is null || op.RequestedByUserId != user.UserId)
        {
            return Result<AgentOperationDto>.Failure(new Error("agent.not_found", "Operation not found.", ErrorKind.NotFound));
        }

        try
        {
            op.MarkCancelled(clock.GetUtcNow());
        }
        catch (DomainException ex)
        {
            return Result<AgentOperationDto>.Failure(new Error(ex.Code, ex.Message));
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        await NotifySafeAsync(op, AgentOperationNotificationPhases.Cancelled, user.UserId, ct).ConfigureAwait(false);
        return Result<AgentOperationDto>.Success(ToDto(op));
    }

    public async Task<Result<AgentOperationCommitResult>> CommitAsync(Guid id, CancellationToken ct)
    {
        if (!user.IsAuthenticated)
        {
            return Result<AgentOperationCommitResult>.Failure(new Error("auth.required", "Authentication required.", ErrorKind.Forbidden));
        }

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct).ConfigureAwait(false);
        var op = await db.Operations.FirstOrDefaultAsync(o => o.Id == id, ct).ConfigureAwait(false);
        if (op is null || op.RequestedByUserId != user.UserId)
        {
            await tx.RollbackAsync(ct).ConfigureAwait(false);
            return Result<AgentOperationCommitResult>.Failure(new Error("agent.not_found", "Operation not found.", ErrorKind.NotFound));
        }

        var now = clock.GetUtcNow();
        op.MarkExpiredIfNeeded(now);
        if (op.Status == AgentOperationStatus.Expired)
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await tx.CommitAsync(ct).ConfigureAwait(false);
            await NotifySafeAsync(op, AgentOperationNotificationPhases.Expired, user.UserId, ct).ConfigureAwait(false);
            return Result<AgentOperationCommitResult>.Failure(new Error("agent.expired", "Operation has expired.", ErrorKind.Conflict));
        }

        if (op.Status == AgentOperationStatus.Committed && op.ResultJson is not null)
        {
            await tx.CommitAsync(ct).ConfigureAwait(false);
            return Result<AgentOperationCommitResult>.Success(
                new AgentOperationCommitResult(JsonDocument.Parse(op.ResultJson).RootElement.Clone()));
        }

        if (op.Status == AgentOperationStatus.Failed)
        {
            await tx.CommitAsync(ct).ConfigureAwait(false);
            return Result<AgentOperationCommitResult>.Failure(new Error(op.ErrorCode ?? "agent.failed", "Operation already failed.", ErrorKind.Conflict));
        }

        if (op.Status is AgentOperationStatus.Rejected or AgentOperationStatus.Cancelled)
        {
            await tx.CommitAsync(ct).ConfigureAwait(false);
            return Result<AgentOperationCommitResult>.Failure(new Error("agent.not_approved", "Operation is not approved.", ErrorKind.Conflict));
        }

        if (op.Status != AgentOperationStatus.Approved)
        {
            await tx.CommitAsync(ct).ConfigureAwait(false);
            return Result<AgentOperationCommitResult>.Failure(new Error("agent.not_approved", "Operation is not approved.", ErrorKind.Conflict));
        }

        var args = JsonDocument.Parse(op.ArgumentsJson).RootElement;
        if (AgentArgumentsHash.Compute(args) != op.ArgumentsHash)
        {
            await tx.RollbackAsync(ct).ConfigureAwait(false);
            return Result<AgentOperationCommitResult>.Failure(new Error("agent.hash_mismatch", "Arguments were tampered with."));
        }

        IAgentOperationHandler handler;
        try
        {
            handler = registry.Require(op.OperationType);
        }
        catch (InvalidOperationException)
        {
            await tx.RollbackAsync(ct).ConfigureAwait(false);
            return Result<AgentOperationCommitResult>.Failure(new Error("agent.operation_unknown", "Unknown operation type."));
        }

        var commit = await handler.CommitAsync(args, ct).ConfigureAwait(false);
        if (!commit.IsSuccess)
        {
            op.MarkFailed(commit.Error!.Code, now);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            await tx.CommitAsync(ct).ConfigureAwait(false);
            await NotifySafeAsync(op, AgentOperationNotificationPhases.Failed, user.UserId, ct).ConfigureAwait(false);
            return Result<AgentOperationCommitResult>.Failure(commit.Error);
        }

        op.MarkCommitted(commit.Value.Result.GetRawText(), now);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        await NotifySafeAsync(op, AgentOperationNotificationPhases.Committed, user.UserId, ct).ConfigureAwait(false);
        return Result<AgentOperationCommitResult>.Success(commit.Value);
    }

    private async Task NotifySafeAsync(AgentOperation op, string phase, Guid actorUserId, CancellationToken ct)
    {
        try
        {
            await notifier.NotifyLifecycleAsync(
                new AgentOperationNotificationRequest(
                    op.Id,
                    op.RequestedByUserId,
                    actorUserId,
                    phase,
                    op.OperationType,
                    op.Status,
                    op.Summary,
                    JsonDocument.Parse(op.PreviewJson).RootElement.Clone(),
                    op.ErrorCode),
                ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
#pragma warning disable CA1848
            log.LogWarning(ex, "Agent operation notification failed for {OperationId}", op.Id);
#pragma warning restore CA1848
        }
    }

    private static AgentOperationDto ToDto(AgentOperation op)
    {
        JsonElement? result = null;
        if (!string.IsNullOrEmpty(op.ResultJson))
        {
            result = JsonDocument.Parse(op.ResultJson).RootElement.Clone();
        }

        return new AgentOperationDto(
            op.Id,
            op.Channel,
            op.ClientId,
            op.OperationType,
            op.Status,
            op.Summary,
            JsonDocument.Parse(op.PreviewJson).RootElement.Clone(),
            op.CreatedAt,
            op.ExpiresAt,
            op.ApprovedAt,
            op.RejectedAt,
            op.CommittedAt,
            op.CancelledAt,
            op.ErrorCode,
            result);
    }
}