using System.Net;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

/// <summary>P0.02: same prepare → approve → commit flow as <c>mcp/scripts/agent-write-e2e.mjs</c> (PAT prepare/commit; session approve).</summary>
[Collection(SqlTestGroup.Name)]
public sealed class AgentWriteE2EHarnessTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static async Task<Guid> PrepareAsync(Browser b, string operationType, object arguments, string? clientId = null) =>
        (await b.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType,
            channel = AgentChannels.Mcp,
            clientId = clientId ?? "agent-write-e2e-harness",
            arguments,
        })).GetProperty("operationId").GetGuid();

    private static async Task<JsonElement> PatPrepareSessionApprovePatCommitAsync(Browser session, BearerClient pat, string operationType, object arguments)
    {
        var opId = (await pat.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType,
            channel = AgentChannels.Mcp,
            clientId = "agent-write-e2e-harness",
            arguments,
        })).GetProperty("operationId").GetGuid();
        using (var forbidden = await pat.PostAsync($"api/v1/agent-operations/{opId}/approve", new { }))
        {
            await Browser.AssertStatusAsync(forbidden, HttpStatusCode.Forbidden, "agent.approval_requires_session");
        }

        await session.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        return await pat.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
    }

    [Fact]
    public async Task Mcp_harness_task_create_pat_prepare_session_approve_pat_commit()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, pat) = await _kit.Identity.CreatePatAsync(admin, "e2e-task");
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

        var commit = await PatPrepareSessionApprovePatCommitAsync(
            admin, pat, AgentOperationTypes.TaskCreate, new { spaceKey = key, title = "E2E MCP task" });
        Assert.True(commit.TryGetProperty("result", out var result) && result.TryGetProperty("taskId", out _));

        var listed = (await admin.GetJsonAsync($"api/v1/spaces/{key}/tasks")).EnumerateArray().ToList();
        Assert.Contains(listed, t => t.GetProperty("title").GetString() == "E2E MCP task");
    }

    [Fact]
    public async Task Mcp_harness_calendar_event_create_pat_prepare_session_approve_pat_commit()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, pat) = await _kit.Identity.CreatePatAsync(admin, "e2e-calendar");
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

        var commit = await PatPrepareSessionApprovePatCommitAsync(
            admin, pat, AgentOperationTypes.CalendarEventCreate, new
            {
                spaceKey = key,
                title = "E2E MCP meet",
                startDate = "2026-12-01",
                startTime = "09:00",
                endDate = "2026-12-01",
                endTime = "10:00",
                timeZone = "UTC",
                type = "Meeting",
            });
        var eventId = commit.GetProperty("result").GetProperty("eventId").GetGuid();
        var loaded = await admin.GetJsonAsync($"api/v1/calendar/events/{eventId}");
        Assert.Equal("E2E MCP meet", loaded.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Mcp_harness_wiki_page_create_pat_prepare_session_approve_pat_commit()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, pat) = await _kit.Identity.CreatePatAsync(admin, "e2e-wiki-create");
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

        var commit = await PatPrepareSessionApprovePatCommitAsync(
            admin, pat, AgentOperationTypes.WikiPageCreate, new { spaceKey = key, title = "E2E MCP page", parentId = (Guid?)null, publish = false });
        var pageId = commit.GetProperty("result").GetProperty("pageId").GetGuid();
        var loaded = await admin.GetJsonAsync($"api/v1/content/{pageId}");
        Assert.Equal("E2E MCP page", loaded.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Mcp_harness_wiki_page_label_add_pat_prepare_session_approve_pat_commit()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (_, pat) = await _kit.Identity.CreatePatAsync(admin, "e2e-label");
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageId = (await CreatePageAsync(admin, key, "E2E label page")).GetProperty("id").GetGuid();

        var commit = await PatPrepareSessionApprovePatCommitAsync(
            admin, pat, AgentOperationTypes.WikiPageLabelAdd, new { pageId, label = "e2e-mcp" });
        Assert.Contains(
            "e2e-mcp",
            commit.GetProperty("result").GetProperty("labels").EnumerateArray().Select(l => l.GetString()!));
    }
}