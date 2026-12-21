using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Abstractions.Integrations;
using Raavi.Infrastructure.Http;
using Raavi.Infrastructure.Messaging;
using Raavi.Infrastructure.Persistence;
using Raavi.Integrations.Connectors;
using Raavi.Integrations.Persistence;
using Raavi.Integrations.Webhooks;

namespace Raavi.Integrations;

/// <summary>
/// Integrations module (Phase 11, 13): outbound webhooks (ADR-036), issue connectors (ADR-043) and Jira Page–Issue linking.
/// Outbound calls go through an SSRF-guarded HTTP client (SECURITY_ARCHITECTURE.md §5).
/// </summary>
public static class IntegrationsModule
{
    public const string Name = "integrations";

    /// <summary>Requires ASP.NET Data Protection. <paramref name="runOutboxPoller"/> only in the worker host (integrations outbox for Jira relationship events).</summary>
    public static IServiceCollection AddIntegrationsModule(this IServiceCollection services, IConfiguration configuration, bool runOutboxPoller = false)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddRaaviDbContext<IntegrationsDbContext>(configuration, IntegrationsDbContext.HistorySchema);
        services.AddRaaviOutbox<IntegrationsDbContext>(runOutboxPoller);
        services.AddOptions<IntegrationsOptions>().Bind(configuration.GetSection(IntegrationsOptions.Section));
        services.AddSingleton(sp => new WebhookHostPolicy(sp.GetRequiredService<IOptions<IntegrationsOptions>>().Value.AllowedWebhookHosts));
        services.AddHttpClient(WebhookHttp.ClientName).ConfigurePrimaryHttpMessageHandler(WebhookHostPolicy.CreateHandler).ConfigureHttpClient(c => c.Timeout = TimeSpan.FromSeconds(90));
        services.AddMemoryCache();
        services.AddSingleton(sp => new ConnectorHostPolicy(sp.GetRequiredService<IOptions<IntegrationsOptions>>().Value.AllowedConnectorHosts));
        services.AddHttpClient(ConnectorHttp.ClientName).ConfigurePrimaryHttpMessageHandler(WebhookHostPolicy.CreateHandler).ConfigureHttpClient(c => c.Timeout = TimeSpan.FromSeconds(90));
        services.AddScoped<IssueConnectorService>();
        services.AddScoped<IssueLookupService>();
        services.AddScoped<JiraIssueClient>();
        services.AddScoped<GitHubIssueClient>();
        services.AddScoped<GitLabIssueClient>();
        services.AddScoped<MessagingConnectorService>();
        services.AddScoped<Raavi.Application.Abstractions.Calendar.ICalendarOverlaySource, JiraCalendarOverlay>();
        services.AddScoped<PageIssueLinkService>();
        services.AddScoped<IAgentOperationHandler, JiraPageLinkAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, JiraPageUnlinkAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, JiraPageIssueCreateAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, JiraTaskLinkAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, JiraTaskUnlinkAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, JiraTaskIssueCreateAgentOperationHandler>();
        services.AddScoped<IConfluenceJiraLinkImporter, ConfluenceJiraLinkImporter>();
        services.AddScoped<IConfluenceJiraRemoteLinkScanner, ConfluenceJiraRemoteLinkScanner>();
        services.AddScoped<PageIssueRemoteLinkJob>();
        services.AddScoped<TaskIssueLinkService>();
        services.AddScoped<Raavi.Application.Abstractions.Integrations.ITaskExternalListReader, TaskExternalListReader>();
        services.AddScoped<TaskIssueRemoteLinkJob>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.IIssueContextReader, IssueContextReader>();
        services.AddScoped<WebhookSender>();
        services.AddScoped<WebhookService>();
        services.AddScoped<Raavi.Application.Abstractions.Integrations.IWorkflowWebhookInvoker, WorkflowWebhookInvoker>();
        services.AddScoped<IOutboxHandler, WebhookDispatcher>();
        services.AddScoped<IOutboxHandler, PageIssueLinkOutboxHandler>();
        return services;
    }

    public static void MapIntegrationsEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var g = api.MapGroup("/integrations/webhooks").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.TenantAdministrator);

        g.MapGet("/catalog", (WebhookService svc) => Results.Ok(svc.Catalog()));
        g.MapGet(string.Empty, async (WebhookService svc, CancellationToken ct) => Results.Ok(await svc.ListAsync(ct).ConfigureAwait(false)));
        g.MapPost(string.Empty, async (WebhookRequest body, WebhookService svc, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store"; // the response carries the signing secret
            return (await svc.CreateAsync(body, ct).ConfigureAwait(false)).ToHttp(d => Results.Created($"/api/v1/integrations/webhooks/{d.Webhook.Id}", d));
        });
        g.MapGet("/{id:guid}", async (Guid id, WebhookService svc, HttpContext http, CancellationToken ct) => (await svc.GetAsync(id, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision)));
        g.MapPut("/{id:guid}", async (Guid id, WebhookRequest body, WebhookService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.UpdateAsync(id, expected.Value, body, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision))
                : expected.Error!.ToProblem();
        });
        g.MapPost("/{id:guid}/rotate-secret", async (Guid id, WebhookService svc, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return (await svc.RotateSecretAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok);
        });
        g.MapPost("/{id:guid}/test", async (Guid id, WebhookService svc, CancellationToken ct) => (await svc.TestAsync(id, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapGet("/{id:guid}/deliveries", async (Guid id, int? take, WebhookService svc, CancellationToken ct) => (await svc.DeliveriesAsync(id, take ?? 50, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        g.MapDelete("/{id:guid}", async (Guid id, WebhookService svc, CancellationToken ct) => (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());

        var connectors = api.MapGroup("/integrations/connectors").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.TenantAdministrator);
        connectors.MapGet("/catalog", (IssueConnectorService svc) => Results.Ok(svc.Catalog()));
        connectors.MapGet(string.Empty, async (IssueConnectorService svc, CancellationToken ct) => Results.Ok(await svc.ListAsync(ct).ConfigureAwait(false)));
        connectors.MapPost(string.Empty, async (ConnectorRequest body, IssueConnectorService svc, CancellationToken ct) =>
            (await svc.CreateAsync(body, ct).ConfigureAwait(false)).ToHttp(d => Results.Created($"/api/v1/integrations/connectors/{d.Id}", d)));
        connectors.MapGet("/{id:guid}", async (Guid id, IssueConnectorService svc, HttpContext http, CancellationToken ct) => (await svc.GetAsync(id, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision)));
        connectors.MapPut("/{id:guid}", async (Guid id, ConnectorRequest body, IssueConnectorService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.UpdateAsync(id, expected.Value, body, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision))
                : expected.Error!.ToProblem();
        });
        connectors.MapDelete("/{id:guid}", async (Guid id, IssueConnectorService svc, CancellationToken ct) => (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());

        // Members: resolve an issue reference to title/status/link through an enabled connector.
        var lookup = api.MapGroup("/integrations/issues").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.AuthenticatedUser);
        lookup.MapGet("/connectors", async (IssueConnectorService svc, CancellationToken ct) =>
            Results.Ok((await svc.ListAsync(ct).ConfigureAwait(false)).Where(c => c.Enabled).Select(c => new { c.Id, c.Name, c.Kind })));
        lookup.MapGet("/lookup", async (Guid connector, string reference, IssueLookupService svc, CancellationToken ct) =>
            (await svc.LookupAsync(connector, reference, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        var jira = api.MapGroup("/integrations/jira").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.AuthenticatedUser);
        jira.MapGet("/connectors", async (IssueConnectorService svc, CancellationToken ct) =>
            Results.Ok((await svc.ListAsync(ct).ConfigureAwait(false)).Where(c => c.Enabled && c.Kind == "Jira").Select(c => new { c.Id, c.Name })));
        jira.MapGet("/connectors/{id:guid}/projects", async (Guid id, IssueConnectorService connectors, JiraIssueClient client, IntegrationsDbContext db, CancellationToken ct) =>
        {
            var c = await db.IssueConnectors.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false);
            return c is null
                ? IssueConnectorService.NotFound.ToProblem()
                : (await client.ProjectsAsync(c, ct).ConfigureAwait(false)).ToHttp(Results.Ok);
        });
        jira.MapGet("/connectors/{id:guid}/issuetypes", async (Guid id, string project, JiraIssueClient client, IntegrationsDbContext db, CancellationToken ct) =>
        {
            var c = await db.IssueConnectors.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false);
            return c is null
                ? IssueConnectorService.NotFound.ToProblem()
                : (await client.IssueTypesAsync(c, project, ct).ConfigureAwait(false)).ToHttp(Results.Ok);
        });
        jira.MapGet("/connectors/{id:guid}/createmeta", async (Guid id, string project, string issuetype, JiraIssueClient client, IntegrationsDbContext db, CancellationToken ct) =>
        {
            var c = await db.IssueConnectors.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false);
            return c is null
                ? IssueConnectorService.NotFound.ToProblem()
                : (await client.CreateMetaAsync(c, project, issuetype, ct).ConfigureAwait(false)).ToHttp(Results.Ok);
        });
        jira.MapGet("/connectors/{id:guid}/search", async (Guid id, string q, JiraIssueClient client, IntegrationsDbContext db, CancellationToken ct) =>
        {
            var c = await db.IssueConnectors.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct).ConfigureAwait(false);
            return c is null
                ? IssueConnectorService.NotFound.ToProblem()
                : (await client.SearchAsync(c, q, ct).ConfigureAwait(false)).ToHttp(Results.Ok);
        });
        jira.MapGet("/issues/{connectorId:guid}/{issueId}/pages", async (Guid connectorId, string issueId, PageIssueLinkService svc, CancellationToken ct) =>
            (await svc.PagesForIssueAsync(connectorId, issueId, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        jira.MapGet("/migrated-pages/resolve", async (string sourceSystem, string sourceContentId, IMigratedPageResolver resolver, CancellationToken ct) =>
            (await resolver.ResolveBySourceAsync(sourceSystem, sourceContentId, ct).ConfigureAwait(false)).ToHttp(Results.Ok));

        var pageLinks = api.MapGroup("/pages/{contentId:guid}/jira-links").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.AuthenticatedUser);
        pageLinks.MapGet(string.Empty, async (Guid contentId, PageIssueLinkService svc, CancellationToken ct) =>
            (await svc.ListForPageAsync(contentId, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        pageLinks.MapPost("/create", async (Guid contentId, CreateJiraIssueRequest body, PageIssueLinkService svc, CancellationToken ct) =>
            (await svc.CreateIssueAsync(contentId, body, ct).ConfigureAwait(false)).ToHttp(d => Results.Created($"/api/v1/pages/{contentId:D}/jira-links/{d.Id:D}", d)));
        pageLinks.MapPost(string.Empty, async (Guid contentId, LinkJiraIssueRequest body, PageIssueLinkService svc, CancellationToken ct) =>
            (await svc.LinkExistingAsync(contentId, body, ct).ConfigureAwait(false)).ToHttp(d => Results.Created($"/api/v1/pages/{contentId:D}/jira-links/{d.Id:D}", d)));
        pageLinks.MapPost("/{linkId:guid}/refresh", async (Guid contentId, Guid linkId, PageIssueLinkService svc, CancellationToken ct) =>
            (await svc.RefreshAsync(contentId, linkId, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        pageLinks.MapDelete("/{linkId:guid}", async (Guid contentId, Guid linkId, PageIssueLinkService svc, CancellationToken ct) =>
            (await svc.UnlinkAsync(contentId, linkId, ct).ConfigureAwait(false)).ToHttp());

        // ── GitHub write ───────────────────────────────────────────────────────────────────────────
        var gh = api.MapGroup("/integrations/github/{connectorId:guid}").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.AuthenticatedUser);
        gh.MapPost("/issues", async (Guid connectorId, GitHubCreateIssueRequest body, string owner, string repo, GitHubIssueClient client, IntegrationsDbContext db, CancellationToken ct) =>
        {
            var c = await db.IssueConnectors.AsNoTracking().FirstOrDefaultAsync(x => x.Id == connectorId, ct).ConfigureAwait(false);
            return c is null
                ? IssueConnectorService.NotFound.ToProblem()
                : (await client.CreateIssueAsync(c, owner, repo, body, ct).ConfigureAwait(false)).ToHttp(d => Results.Created(d.Url, d));
        });
        gh.MapPost("/issues/{owner}/{repo}/{number:int}/comments", async (Guid connectorId, string owner, string repo, int number, GitHubAddCommentRequest body, GitHubIssueClient client, IntegrationsDbContext db, CancellationToken ct) =>
        {
            var c = await db.IssueConnectors.AsNoTracking().FirstOrDefaultAsync(x => x.Id == connectorId, ct).ConfigureAwait(false);
            return c is null
                ? IssueConnectorService.NotFound.ToProblem()
                : (await client.AddCommentAsync(c, owner, repo, number, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok);
        });

        // ── GitLab write ───────────────────────────────────────────────────────────────────────────
        var gl = api.MapGroup("/integrations/gitlab/{connectorId:guid}").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.AuthenticatedUser);
        gl.MapPost("/issues", async (Guid connectorId, GitLabCreateIssueRequest body, string projectPath, GitLabIssueClient client, IntegrationsDbContext db, CancellationToken ct) =>
        {
            var c = await db.IssueConnectors.AsNoTracking().FirstOrDefaultAsync(x => x.Id == connectorId, ct).ConfigureAwait(false);
            return c is null
                ? IssueConnectorService.NotFound.ToProblem()
                : (await client.CreateIssueAsync(c, projectPath, body, ct).ConfigureAwait(false)).ToHttp(d => Results.Created(d.Url, d));
        });
        gl.MapPost("/issues/{projectPath}/{iid:int}/notes", async (Guid connectorId, string projectPath, int iid, GitLabAddNoteRequest body, GitLabIssueClient client, IntegrationsDbContext db, CancellationToken ct) =>
        {
            var c = await db.IssueConnectors.AsNoTracking().FirstOrDefaultAsync(x => x.Id == connectorId, ct).ConfigureAwait(false);
            return c is null
                ? IssueConnectorService.NotFound.ToProblem()
                : (await client.AddNoteAsync(c, projectPath, iid, body, ct).ConfigureAwait(false)).ToHttp(Results.Ok);
        });

        // ── Messaging connectors (Teams / Google Chat) ─────────────────────────────────────────────
        var messaging = api.MapGroup("/integrations/messaging").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.TenantAdministrator);
        messaging.MapGet("/catalog", () => Results.Ok(new { kinds = Enum.GetNames<MessagingConnectorKind>() }));
        messaging.MapGet(string.Empty, async (MessagingConnectorService svc, CancellationToken ct) => Results.Ok(await svc.ListAsync(ct).ConfigureAwait(false)));
        messaging.MapPost(string.Empty, async (MessagingConnectorRequest body, MessagingConnectorService svc, CancellationToken ct) =>
            (await svc.CreateAsync(body, ct).ConfigureAwait(false)).ToHttp(d => Results.Created($"/api/v1/integrations/messaging/{d.Id}", d)));
        messaging.MapGet("/{id:guid}", async (Guid id, MessagingConnectorService svc, HttpContext http, CancellationToken ct) =>
            (await svc.GetAsync(id, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision)));
        messaging.MapPut("/{id:guid}", async (Guid id, MessagingConnectorRequest body, MessagingConnectorService svc, HttpContext http, CancellationToken ct) =>
        {
            var expected = ETags.RequireIfMatch(http.Request);
            return expected.IsSuccess
                ? (await svc.UpdateAsync(id, expected.Value, body, ct).ConfigureAwait(false)).ToHttp(d => ETags.OkWithETag(http, d, d.Revision))
                : expected.Error!.ToProblem();
        });
        messaging.MapDelete("/{id:guid}", async (Guid id, MessagingConnectorService svc, CancellationToken ct) =>
            (await svc.DeleteAsync(id, ct).ConfigureAwait(false)).ToHttp());

        // Any authenticated member may send through an enabled connector.
        var messagingSend = api.MapGroup("/integrations/messaging").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.AuthenticatedUser);
        messagingSend.MapPost("/{id:guid}/send", async (Guid id, SendMessageRequest body, MessagingConnectorService svc, CancellationToken ct) =>
            (await svc.SendAsync(id, body, ct).ConfigureAwait(false)).ToHttp());

        var taskLinks = api.MapGroup("/tasks/{taskId:guid}/jira-links").RequireHostKind(RaaviHostKind.Tenant).RequireAuthorization(RaaviPolicies.AuthenticatedUser);
        taskLinks.MapGet(string.Empty, async (Guid taskId, TaskIssueLinkService svc, CancellationToken ct) =>
            (await svc.ListForTaskAsync(taskId, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        taskLinks.MapPost("/create", async (Guid taskId, CreateJiraIssueRequest body, TaskIssueLinkService svc, CancellationToken ct) =>
            (await svc.CreateIssueAsync(taskId, body, ct).ConfigureAwait(false)).ToHttp(d => Results.Created($"/api/v1/tasks/{taskId:D}/jira-links/{d.Id:D}", d)));
        taskLinks.MapPost(string.Empty, async (Guid taskId, LinkJiraIssueRequest body, TaskIssueLinkService svc, CancellationToken ct) =>
            (await svc.LinkExistingAsync(taskId, body, ct).ConfigureAwait(false)).ToHttp(d => Results.Created($"/api/v1/tasks/{taskId:D}/jira-links/{d.Id:D}", d)));
        taskLinks.MapPost("/{linkId:guid}/refresh", async (Guid taskId, Guid linkId, TaskIssueLinkService svc, CancellationToken ct) =>
            (await svc.RefreshAsync(taskId, linkId, ct).ConfigureAwait(false)).ToHttp(Results.Ok));
        taskLinks.MapDelete("/{linkId:guid}", async (Guid taskId, Guid linkId, TaskIssueLinkService svc, CancellationToken ct) =>
            (await svc.UnlinkAsync(taskId, linkId, ct).ConfigureAwait(false)).ToHttp());

        // Templar server-to-server (Confluence pageId → Raavi page, link issue after create in Jira).
        var templar = api.MapGroup("/integrations/templar").RequireHostKind(RaaviHostKind.Tenant);
        templar.MapGet("/migrated-pages/resolve", async (string sourceSystem, string sourceContentId, HttpContext http, IOptions<IntegrationsOptions> options, IMigratedPageResolver resolver, CancellationToken ct) =>
            TemplarInboundAuthorized(http, options.Value)
                ? (await resolver.ResolveBySourceForIntegrationAsync(sourceSystem, sourceContentId, ct).ConfigureAwait(false)).ToHttp(Results.Ok)
                : Results.Unauthorized());
        templar.MapGet("/migrated-pages/resolve-by-url", async (string url, string? sourceSystem, HttpContext http, IOptions<IntegrationsOptions> options, IMigratedPageResolver resolver, CancellationToken ct) =>
            TemplarInboundAuthorized(http, options.Value)
                ? string.IsNullOrWhiteSpace(url)
                    ? Results.BadRequest()
                    : (await resolver.ResolveByConfluenceUrlForIntegrationAsync(url, sourceSystem, ct).ConfigureAwait(false)).ToHttp(Results.Ok)
                : Results.Unauthorized());
        templar.MapPost("/page-issue-links", async (TemplarPageIssueLinkRequest body, HttpContext http, IOptions<IntegrationsOptions> options, PageIssueLinkService svc, CancellationToken ct) =>
            !TemplarInboundAuthorized(http, options.Value)
                ? Results.Unauthorized()
                : body.ActorUserId == Guid.Empty || body.ContentId == Guid.Empty || body.ConnectorId == Guid.Empty || string.IsNullOrWhiteSpace(body.IssueKey)
                    ? Results.BadRequest()
                    : Results.Ok(await svc.ImportFromMigrationAsync(body.ActorUserId, body.ContentId, body.ConnectorId, [body.IssueKey.Trim()], ct).ConfigureAwait(false)));
    }

    private const string TemplarInboundHeader = "X-Templar-Api-Key";

    private static bool TemplarInboundAuthorized(HttpContext http, IntegrationsOptions options)
    {
        var expected = options.TemplarInboundApiKey;
        if (string.IsNullOrEmpty(expected))
        {
            return false;
        }

        var provided = http.Request.Headers[TemplarInboundHeader].ToString();
        return provided.Length > 0
            && provided.Length == expected.Length
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected));
    }
}
