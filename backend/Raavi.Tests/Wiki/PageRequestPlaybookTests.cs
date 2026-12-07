using System.Net;
using System.Text.Json;
using Raavi.Tests.Infrastructure;
using Raavi.Tests.Wiki;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class PageRequestPlaybookTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Library_playbook_runs_on_page_request_submit()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

        var (_, schemaEtag) = await GetWithETagAsync(admin, $"api/v1/spaces/{key}/page-fields");
        using var putSchema = await admin.SendAsync(HttpMethod.Put, $"api/v1/spaces/{key}/page-fields", new
        {
            fields = new object[] { new { name = "Topic", type = "Text", onRequestForm = true } },
            requestForm = new { enabled = true },
        }, withXsrf: true, ifMatch: schemaEtag);
        await ReadAsync(putSchema);

        var created = await admin.PostOkAsync($"api/v1/spaces/{key}/request-playbooks", new
        {
            name = "Intake",
            steps = new[] { "Triage", "Assign owner" },
        });
        var playbookId = created.GetProperty("id").GetGuid();

        var (_, etag2) = await GetWithETagAsync(admin, $"api/v1/spaces/{key}/page-fields");
        using var link = await admin.SendAsync(HttpMethod.Put, $"api/v1/spaces/{key}/page-fields", new
        {
            fields = new object[] { new { name = "Topic", type = "Text", onRequestForm = true } },
            requestForm = new { enabled = true, playbookId },
        }, withXsrf: true, ifMatch: etag2);
        Assert.Equal(HttpStatusCode.OK, link.StatusCode);

        var submit = await admin.PostOkAsync($"api/v1/spaces/{key}/page-requests", new { title = "Need access", values = new Dictionary<string, string>() });
        Assert.Contains("playbook:task:", string.Join(',', submit.GetProperty("followUp").EnumerateArray().Select(e => e.GetString())));

        var followUp = submit.GetProperty("followUp").EnumerateArray().Select(e => e.GetString()!).ToList();
        var taskNote = followUp.FirstOrDefault(n => n.StartsWith("playbook:task:", StringComparison.Ordinal));
        Assert.NotNull(taskNote);
        var taskId = Guid.Parse(taskNote["playbook:task:".Length..]);
        var lists = await admin.GetJsonAsync($"api/v1/tasks/{taskId}/checklists");
        var labels = lists.EnumerateArray().SelectMany(c => c.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString())).ToList();
        Assert.Contains("Triage", labels);
        Assert.Contains("Assign owner", labels);
    }
}