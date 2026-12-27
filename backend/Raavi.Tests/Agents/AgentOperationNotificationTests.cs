using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Application.Abstractions.Agents;
using Raavi.Infrastructure.Tenancy;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using Raavi.Wiki.Application.AgentOperations;
using Raavi.Wiki.Persistence;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class AgentOperationNotificationTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Prepare_creates_in_app_notification_for_requester()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var prepare = await admin.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.WikiPageCreate,
            channel = AgentChannels.Mcp,
            clientId = "notify-test",
            arguments = new { spaceKey = key, title = "Notify", parentId = (Guid?)null, publish = false },
        });
        var opId = prepare.GetProperty("operationId").GetGuid();
        var me = await admin.GetJsonAsync("api/v1/auth/me");
        var userId = me.GetProperty("id").GetGuid();

        await using var scope = fx.Services.GetRequiredService<ITenantScopeFactory>()
            .CreateScope(new Raavi.Application.Abstractions.Tenancy.ResolvedTenant(tenant.Id, tenant.Code, tenant.Slug, Raavi.Application.Abstractions.Tenancy.TenantResolutionSource.BackgroundJob, null));
        var wiki = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{opId:N}:{AgentOperationNotificationPhases.PendingApproval}"));
        var eventId = new Guid(hash.AsSpan(0, 16));
        Assert.True(await wiki.Notifications.AnyAsync(n => n.EventId == eventId && n.RecipientId == userId && n.Kind == AgentNotificationKinds.Pending));
    }
}