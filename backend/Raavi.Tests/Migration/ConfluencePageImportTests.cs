using System.Globalization;
using System.Text.Json;
using Raavi.Migration.Confluence;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Migration;

[Collection(SqlTestGroup.Name)]
public sealed class ConfluencePageImportTests(SqlServerFixture fx)
{
    private const string Token = "tok-very-secret-123";
    private const string Url = "https://wiki.example.test/confluence";
    private readonly IdentityTestKit _identity = new(fx);

    [Fact]
    public async Task Admin_saves_connection_and_author_imports_confluence_body_into_new_page()
    {
        fx.Confluence.Reset();
        fx.Confluence.Spaces.Add(new SourceSpace("ENG", "Engineering", null, null, null));
        fx.Confluence.Pages["ENG"] =
        [
            new FakeConfluence.FakePage(
                new SourcePage("42", "ENG", "Runbook", null, 0, 1, []),
                [new SourceVersion("42", 1, "Runbook", "<p>Hello from Confluence</p>", null, null, DateTimeOffset.Parse("2024-01-01T00:00:00Z", CultureInfo.InvariantCulture), null, true)]),
        ];

        var (_, admin, _) = await _identity.TenantWithAdminAsync();
        using (var saveConn = await admin.PutAsync("api/v1/migrations/confluence/connection", new { url = Url, token = Token }))
        {
            Assert.True(saveConn.IsSuccessStatusCode);
        }

        var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;
        var pageUrl = $"{Url}/pages/viewpage.action?pageId=42";
        using var imported = await admin.PostAsync($"api/v1/spaces/{key}/confluence-import", new { pageUrl });
        var body = await ReadAsync(imported);
        Assert.Equal("Runbook", body.GetProperty("title").GetString());
        Assert.Equal("raavi.doc", body.GetProperty("body").GetProperty("schema").GetString());
        Assert.Contains("Hello from Confluence", body.GetProperty("body").GetRawText(), StringComparison.Ordinal);
    }
}