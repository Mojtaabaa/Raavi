using System.Net;
using System.Text.Json;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

/// <summary>Task analytics dashboard and export (Stage G).</summary>
[Collection(SqlTestGroup.Name)]
public sealed class TaskGTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Analytics_summary_reflects_open_overdue_and_priority_buckets()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        using (var a = await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Open normal", priority = "Normal" }))
        {
            await ReadAsync(a);
        }

        using (var b = await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Late", priority = "High", dueDate = "2020-01-01" }))
        {
            await ReadAsync(b);
        }

        using (var c = await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Done", priority = "Low" }))
        {
            var done = await ReadAsync(c);
            using var complete = await admin.PostAsync(
                $"api/v1/tasks/{done.GetProperty("id").GetGuid()}/complete",
                new
                {
                    body = new
                    {
                        schema = "raavi.doc",
                        schemaVersion = 2,
                        doc = new
                        {
                            type = "doc",
                            content = new[] { new { type = "paragraph", content = new[] { new { type = "text", text = "Done" } } } },
                        },
                    },
                });
            Assert.True(complete.IsSuccessStatusCode);
        }

        var summary = await admin.GetJsonAsync($"api/v1/spaces/{key}/tasks/analytics");
        Assert.Equal(2, summary.GetProperty("openCount").GetInt32());
        Assert.Equal(1, summary.GetProperty("doneCount").GetInt32());
        Assert.Equal(1, summary.GetProperty("overdueCount").GetInt32());
        Assert.Contains(summary.GetProperty("byPriority").EnumerateArray(), p => p.GetProperty("key").GetString() == "High" && p.GetProperty("count").GetInt32() == 1);
    }

    [Fact]
    public async Task Analytics_json_export_downloads_summary_for_viewers_only_in_their_space()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (outsider, _, _) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var adminId = (await admin.GetJsonAsync("api/v1/auth/me")).GetProperty("id").GetGuid();
        var key = (await CreateSpaceAsync(admin, visibility: "Private")).GetProperty("key").GetString()!;
        var grants = new[] { "View", "ManagePermissions", "Edit", "Create", "Publish", "Move", "Archive", "Delete", "Comment", "ManageTemplates" }
            .Select(a => (object)new { subjectType = "User", subjectId = (Guid?)adminId, action = a, effect = "Allow" }).ToList();
        using (var put = await admin.PutAsync($"api/v1/spaces/{key}/permissions", new { grants }))
        {
            await ReadAsync(put);
        }

        using var response = await admin.GetAsync($"api/v1/spaces/{key}/tasks/analytics/export");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(key, doc.RootElement.GetProperty("spaceKey").GetString());

        using var denied = await outsider.GetAsync($"api/v1/spaces/{key}/tasks/analytics");
        await Browser.AssertStatusAsync(denied, HttpStatusCode.NotFound, "space.not_found");
    }

    [Fact]
    public async Task Csv_export_includes_workflow_and_sla_columns()
    {
        var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        using (var created = await admin.PostAsync($"api/v1/spaces/{key}/tasks", new { title = "Export row" }))
        {
            await ReadAsync(created);
        }

        using var response = await admin.GetAsync($"api/v1/spaces/{key}/tasks/export");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var csv = System.Text.Encoding.UTF8.GetString(bytes, bytes.Length >= 3 && bytes[0] == 0xEF ? 3 : 0, bytes.Length - (bytes.Length >= 3 && bytes[0] == 0xEF ? 3 : 0));
        Assert.StartsWith("Number,Title,Category,Visibility,Status,Workflow status", csv, StringComparison.Ordinal);
        Assert.Contains("Export row", csv, StringComparison.Ordinal);
    }
}