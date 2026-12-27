using Microsoft.Extensions.DependencyInjection;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Infrastructure.Tenancy;
using Raavi.Tests.Identity;
using Raavi.Tests.Infrastructure;
using Raavi.Wiki.Security;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class TaskCategoryPermissionEvaluatorTests(SqlServerFixture fx)
{
    private readonly WikiTestKit _kit = new(fx);

    [Fact]
    public async Task Evaluator_allows_category_manager_on_assigned_subtree()
    {
        var (tenant, admin, _) = await _kit.Identity.TenantWithAdminAsync();
        var (manager, _, managerId) = await _kit.Identity.AddMemberAsync(tenant, admin);
        var root = await PostCategoryAsync(admin, new { name = "Ops" });
        var rootId = root.GetProperty("id").GetGuid();

        await AssignBuiltinAsync(admin, managerId, "category_manager", "CategorySubtree", rootId);

        await using var scope = fx.Services.GetRequiredService<ITenantScopeFactory>()
            .CreateScope(new ResolvedTenant(tenant.Id, tenant.Code, tenant.Slug, TenantResolutionSource.BackgroundJob, null));
        scope.ServiceProvider.GetRequiredService<WikiActor>().ActAs(managerId);
        var eval = scope.ServiceProvider.GetRequiredService<IPermissionEvaluator>();
        var decision = await eval.AuthorizeAsync(
            new ResourceRef(PermissionScope.TaskCategory, TaskCategoryId: rootId),
            PermissionAction.ManageTaskCategories);
        Assert.True(decision.IsAllowed);

        var denied = await eval.AuthorizeAsync(
            new ResourceRef(PermissionScope.TaskCategory, TaskCategoryId: Guid.NewGuid()),
            PermissionAction.ManageTaskCategories);
        Assert.False(denied.IsAllowed);
    }

    private static async Task<System.Text.Json.JsonElement> PostCategoryAsync(Browser b, object body)
    {
        using var r = await b.PostAsync("api/v1/task-categories", body);
        Assert.Equal(System.Net.HttpStatusCode.Created, r.StatusCode);
        return await ReadAsync(r);
    }

    private static async Task AssignBuiltinAsync(Browser admin, Guid userId, string builtinKey, string scope, Guid? categoryId)
    {
        using var r = await admin.PostAsync("api/v1/task-security/assignments", new
        {
            userId,
            roleKind = "Builtin",
            builtinRoleKey = builtinKey,
            scope,
            categoryId,
        });
        Assert.Equal(System.Net.HttpStatusCode.Created, r.StatusCode);
    }
}