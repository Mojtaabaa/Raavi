using System.Net;
using System.Text.Json;
using Raavi.Application.Abstractions.Agents;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Agents;

[Collection(SqlTestGroup.Name)]
public sealed class TaskAgentOperationTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    private static async Task<JsonElement> CreateTaskAsync(Browser b, string key, object body)
    {
        using var r = await b.PostAsync($"api/v1/spaces/{key}/tasks", body);
        return await ReadAsync(r);
    }

    private static Guid Id(JsonElement t) => t.GetProperty("id").GetGuid();

    private static async Task<Guid> PrepareAsync(Browser b, string operationType, object arguments)
    {
        var prepare = await b.PostOkAsync("api/v1/agent-operations/prepare", new
        {
            operationType,
            channel = AgentChannels.Mcp,
            clientId = "task-agent-test",
            arguments,
        });
        return prepare.GetProperty("operationId").GetGuid();
    }

    private static async Task<JsonElement> CommitRoundTripAsync(Browser b, Guid opId)
    {
        await b.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        return await b.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
    }

    [Fact]
    public async Task Prepare_approve_commit_create_task()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

        var opId = await PrepareAsync(admin, AgentOperationTypes.TaskCreate, new { spaceKey = key, title = "Agent task", assigneeId = adminId });
        var commit = await CommitRoundTripAsync(admin, opId);
        Assert.True(commit.TryGetProperty("result", out var result) && result.TryGetProperty("taskId", out _));

        var listed = (await admin.GetJsonAsync($"api/v1/spaces/{key}/tasks")).EnumerateArray().ToList();
        Assert.Contains(listed, t => t.GetProperty("title").GetString() == "Agent task");
    }

    [Fact]
    public async Task Update_assign_comment_time_round_trips()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var task = await CreateTaskAsync(admin, key, new { title = "Mutable" });
        var taskId = Id(task);

        var updateOp = await PrepareAsync(admin, AgentOperationTypes.TaskUpdate, new { taskId, title = "Mutable v2", notes = "from agent" });
        await CommitRoundTripAsync(admin, updateOp);
        var loaded = await admin.GetJsonAsync($"api/v1/tasks/{taskId}");
        Assert.Equal("Mutable v2", loaded.GetProperty("title").GetString());

        var assignOp = await PrepareAsync(admin, AgentOperationTypes.TaskAssign, new { taskId, assigneeId = adminId });
        await CommitRoundTripAsync(admin, assignOp);

        var commentOp = await PrepareAsync(admin, AgentOperationTypes.TaskCommentAdd, new { taskId, text = "Agent note" });
        await CommitRoundTripAsync(admin, commentOp);
        var comments = await admin.GetJsonAsync($"api/v1/tasks/{taskId}/comments");
        Assert.True(comments.GetProperty("items").GetArrayLength() >= 1);

        var timeOp = await PrepareAsync(admin, AgentOperationTypes.TaskTimeLog, new { taskId, durationMinutes = 30, description = "agent" });
        await CommitRoundTripAsync(admin, timeOp);
        var time = await admin.GetJsonAsync($"api/v1/tasks/{taskId}/time");
        Assert.True(time.GetProperty("items").GetArrayLength() >= 1);
    }

    [Fact]
    public async Task Transition_uses_workflow()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var task = await CreateTaskAsync(admin, key, new { title = "Workflow" });
        var taskId = Id(task);
        var transitions = await admin.GetJsonAsync($"api/v1/tasks/{taskId}/transitions");
        var first = transitions.GetProperty("allowed").EnumerateArray().FirstOrDefault();
        Assert.Equal(JsonValueKind.Object, first.ValueKind);

        var opId = await PrepareAsync(admin, AgentOperationTypes.TaskTransition, new
        {
            taskId,
            transitionKey = first.GetProperty("key").GetString(),
            toStatusId = first.GetProperty("toStatusId").GetGuid(),
        });
        await CommitRoundTripAsync(admin, opId);
    }

    [Fact]
    public async Task Stale_revision_blocks_commit()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var task = await CreateTaskAsync(admin, key, new { title = "Race" });
        var taskId = Id(task);

        var opId = await PrepareAsync(admin, AgentOperationTypes.TaskUpdate, new { taskId, title = "Stale" });
        var rev = task.GetProperty("revision").GetInt32();
        using var direct = await admin.SendAsync(HttpMethod.Put, $"api/v1/tasks/{taskId}", new { title = "Direct" }, withXsrf: true, ifMatch: $"\"r{rev}\"");
        await ReadAsync(direct);

        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        using var commit = await admin.PostAsync($"api/v1/agent-operations/{opId}/commit", new { });
        await Browser.AssertStatusAsync(commit, HttpStatusCode.PreconditionFailed, "precondition.failed");
    }

    [Fact]
    public async Task Duplicate_commit_is_idempotent()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var opId = await PrepareAsync(admin, AgentOperationTypes.TaskCreate, new { spaceKey = key, title = "Once" });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/approve", new { });
        await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        var again = await admin.PostOkAsync($"api/v1/agent-operations/{opId}/commit", new { });
        Assert.True(again.TryGetProperty("result", out var r) && r.TryGetProperty("taskId", out _));
        var status = (await admin.GetJsonAsync($"api/v1/agent-operations/{opId}")).GetProperty("status").GetString();
        Assert.Equal(AgentOperationStatus.Committed, status);
    }

    [Fact]
    public async Task Invalid_transition_rejected_at_prepare()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var task = await CreateTaskAsync(admin, key, new { title = "No transition" });
        using var prep = await admin.PostAsync("api/v1/agent-operations/prepare", new
        {
            operationType = AgentOperationTypes.TaskTransition,
            channel = AgentChannels.Mcp,
            clientId = "x",
            arguments = new { taskId = Id(task), transitionKey = "not-real", toStatusId = Guid.NewGuid() },
        });
        Assert.NotEqual(HttpStatusCode.OK, prep.StatusCode);
    }
}