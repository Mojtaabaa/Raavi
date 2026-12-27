using System.Net;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;

namespace Raavi.Tests.Tenancy;

[Collection(SqlTestGroup.Name)]
public sealed class PresentationSettingsTests(SqlServerFixture fx)
{
    [Fact]
    public async Task Tenant_administrators_update_presentation_and_public_context_reflects_it()
    {
        var kit = new IdentityTestKit(fx);
        var (tenant, admin, _) = await kit.TenantWithAdminAsync();
        var (member, _, _) = await kit.AddMemberAsync(tenant, admin);

        using (var denied = await member.PutAsync(
                   "api/v1/tenant/presentation",
                   new { pageBodyExtraClass = (string?)null, pageBodyDirection = "rtl", pageBodyExtraCss = (string?)null, googleAnalyticsMeasurementId = (string?)null }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        }

        using (var bad = await admin.PutAsync(
                   "api/v1/tenant/presentation",
                   new { pageBodyExtraClass = "bad!", pageBodyDirection = "rtl", pageBodyExtraCss = (string?)null, googleAnalyticsMeasurementId = (string?)null }))
        {
            Assert.True(bad.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity);
        }

        using var ok = await admin.PutAsync(
            "api/v1/tenant/presentation",
            new
            {
                pageBodyExtraClass = "migrated-rtl",
                pageBodyDirection = "rtl",
                pageBodyExtraCss = ".raavi-doc { line-height: 1.9; }",
                googleAnalyticsMeasurementId = "G-TESTMEASURE12",
            });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        var ctx = await admin.GetJsonAsync("api/v1/host/context");
        var p = ctx.GetProperty("tenant").GetProperty("presentation");
        Assert.Equal("rtl", p.GetProperty("pageBodyDirection").GetString());
        Assert.Equal("migrated-rtl", p.GetProperty("pageBodyExtraClass").GetString());
        Assert.Equal("G-TESTMEASURE12", p.GetProperty("googleAnalyticsMeasurementId").GetString());
    }
}