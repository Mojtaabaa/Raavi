using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Raavi.Identity;
using Raavi.Identity.Api;
using Raavi.Identity.Security;
using Raavi.AI;
using Raavi.Agents;
using Raavi.Integrations;
using Raavi.Migration;
using Raavi.Infrastructure;
using Raavi.Infrastructure.Configuration;
using Raavi.Infrastructure.Email;
using Raavi.Infrastructure.Http;
using Raavi.Infrastructure.Jobs;
using Raavi.Infrastructure.Logging;
using Raavi.Infrastructure.Observability;
using Raavi.Tenancy;
using Raavi.Tenancy.Api;
using Raavi.Search;
using Raavi.Wiki;
using Raavi.Wiki.Api;
using PublicDocsEndpoints = Raavi.Wiki.Api.PublicDocsEndpoints;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddRaaviSandboxConfiguration(builder.Environment, args);
builder.AddRaaviLogging();
builder.AddRaaviObservability("raavi-api");

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    // Only configured proxies may set X-Forwarded-*; with none configured, only loopback is trusted (ASP.NET default).
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    foreach (var proxy in builder.Configuration.GetSection("Raavi:Hosting:KnownProxies").Get<string[]>() ?? [])
    {
        o.KnownProxies.Add(IPAddress.Parse(proxy));
    }

    foreach (var network in builder.Configuration.GetSection("Raavi:Hosting:KnownNetworks").Get<string[]>() ?? [])
    {
        o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
    }
});

var publicDocsRateLimit = builder.Configuration.GetValue<int?>("Raavi:PublicDocumentation:RateLimitPerMinute") ?? 60;
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(TenancyEndpoints.ClientErrorRateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy(TenancyEndpoints.DiscoveryRateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy(PublicDocsEndpoints.RateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = publicDocsRateLimit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy(ShareLinkEndpoints.RateLimitPolicy, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

builder.Services.AddRaaviHttpFoundation();
// JSON answers (page trees, lists, status) shrink to a fraction on the wire; Brotli first, gzip as fallback. Responses that already are files (attachments, exports) are skipped by MIME type.
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.Providers.Add<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProvider>();
    o.Providers.Add<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProvider>();
    o.MimeTypes = ["application/json", "application/problem+json", "text/plain", "text/csv", "image/svg+xml"];
});
builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProviderOptions>(o => o.Level = System.IO.Compression.CompressionLevel.Fastest);
builder.Services.AddRaaviPlatformStatus();
builder.Services.AddRaaviInfrastructure(builder.Configuration);
builder.Services.AddRaaviJobs(builder.Configuration, runServer: false);
builder.Services.AddTenancyModule(builder.Configuration);
builder.Services.AddIdentityModule(builder.Configuration, builder.Environment);
builder.Services.AddWikiModule(builder.Configuration);
builder.Services.AddWikiRealtime();
builder.Services.AddSearchModule(builder.Configuration);
builder.Services.AddMigrationModule(builder.Configuration);
builder.Services.AddAiModule(builder.Configuration);
builder.Services.AddScoped<Raavi.Application.Abstractions.Wiki.ILegacyWikiAiPromptMigration, Raavi.Api.Orchestration.LegacyWikiAiPromptMigrationService>();
builder.Services.AddIntegrationsModule(builder.Configuration);
builder.Services.AddAgentsModule(builder.Configuration);
builder.Services.AddOpenApi("v1");

var app = builder.Build();
SandboxCommand.WarnIfDrifted(app.Environment.ContentRootPath, builder.Configuration["Raavi:SandboxPath"]!, app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Raavi.Sandbox"));

app.UseForwardedHeaders();
app.UseResponseCompression();
app.UseRaaviHttpFoundation();
app.UseRaaviRequestMetrics();
app.MapRaaviStatus();
app.UseTenantResolution();
app.UseCollaborationSignatures();
app.UseRouting();
app.UseRaaviHostKindEnforcement();
app.UseRateLimiter();
app.UseAuthentication();
app.UseRaaviAntiforgery();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

var api = app.MapRaaviApiV1();
api.MapTenancyEndpoints();
api.MapIdentityEndpoints();
api.MapWikiEndpoints();
api.MapShareLinkEndpoints();
api.MapPublicDocsEndpoints();
app.MapPublicDocsSsrEndpoints();
api.MapCollaborationEndpoints();
api.MapCommentEndpoints();
api.MapTaskEndpoints();
api.MapCalendarEndpoints();
api.MapDatabaseEndpoints();
api.MapSlideEndpoints();
api.MapWhiteboardEndpoints();
api.MapWorkflowEndpoints();
api.MapExportEndpoints();
api.MapWorkersStatus();
api.MapEmailSettingsEndpoints();
api.MapApprovalEndpoints();
api.MapMigrationEndpoints();
api.MapAiEndpoints();
api.MapIntegrationsEndpoints();
api.MapAgentOperationEndpoints();
app.MapMcpOAuthWellKnownEndpoints();
app.MapMcpOAuthConnectEndpoints();
app.MapCollaborationInternalEndpoints();
app.MapWikiRealtime();

await app.RunAsync().ConfigureAwait(false);

/// <summary>Entry point; public for WebApplicationFactory-based integration tests.</summary>
public partial class Program;
