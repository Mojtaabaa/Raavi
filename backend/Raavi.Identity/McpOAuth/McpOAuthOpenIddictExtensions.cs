using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Configuration;
using Raavi.Identity.Persistence;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Raavi.Identity.McpOAuth;

public static class McpOAuthOpenIddictExtensions
{
    public const string McpOAuthAccessTokenScheme = "McpOAuthAccessToken";

    public static IServiceCollection AddMcpOAuthOpenIddict(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.Configure<McpOAuthOptions>(configuration.GetSection(McpOAuthOptions.Section));
        services.AddHttpContextAccessor();
        services.AddScoped<McpOAuthIssuerResolver>();

        var openIddict = services.AddOpenIddict()
            .AddCore(options => options.UseEntityFrameworkCore().UseDbContext<IdentityDbContext>());

        if (!configuration.GetValue("Raavi:Mcp:OAuth:Enabled", false))
        {
            return services;
        }

        openIddict
            .AddServer(options =>
            {
                options
                    .SetConfigurationEndpointUris("/.well-known/openid-configuration")
                    .SetAuthorizationEndpointUris("/connect/authorize")
                    .SetTokenEndpointUris("/connect/token")
                    .AllowAuthorizationCodeFlow()
                    .AllowRefreshTokenFlow()
                    .RequireProofKeyForCodeExchange()
                    .RegisterScopes(McpOAuthScopes.SupportedProfileScopes)
                    .RegisterScopes(Scopes.OpenId, Scopes.OfflineAccess)
                    .RegisterClaims(Claims.Subject, "raavi:mcp_oauth_client_id")
                    .DisableAccessTokenEncryption();

                options.AddEventHandler<OpenIddictServerEvents.HandleConfigurationRequestContext>(builder =>
                    builder.UseScopedHandler<McpOAuthConfigurationHandler>());

                var accessMinutes = configuration.GetValue("Raavi:Mcp:OAuth:AccessTokenLifetimeMinutes", 60);
                var refreshDays = configuration.GetValue("Raavi:Mcp:OAuth:RefreshTokenLifetimeDays", 30);
                options.SetAccessTokenLifetime(TimeSpan.FromMinutes(accessMinutes));
                options.SetRefreshTokenLifetime(TimeSpan.FromDays(refreshDays));

                if (!environment.IsProduction())
                {
                    options.AddDevelopmentEncryptionCertificate().AddDevelopmentSigningCertificate();
                }
                else
                {
                    options.AddEphemeralEncryptionKey().AddEphemeralSigningKey();
                }

                options.UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .DisableTransportSecurityRequirement();
            })
            .AddValidation(options =>
            {
                options.UseLocalServer();
                options.UseAspNetCore();
            });

        return services;
    }
}

internal sealed class McpOAuthIssuerResolver(ITenantContext tenantContext, ITenantUrlResolver urls)
{
    public async Task<Uri?> GetIssuerAsync(CancellationToken ct)
    {
        if (!tenantContext.IsResolved)
        {
            return null;
        }

        return await urls.GetCanonicalUrlAsync(tenantContext.Tenant.TenantId, ct).ConfigureAwait(false);
    }
}

internal sealed class McpOAuthConfigurationHandler(McpOAuthIssuerResolver issuerResolver) : IOpenIddictServerHandler<OpenIddictServerEvents.HandleConfigurationRequestContext>
{
    public async ValueTask HandleAsync(OpenIddictServerEvents.HandleConfigurationRequestContext context)
    {
        var issuer = await issuerResolver.GetIssuerAsync(context.CancellationToken).ConfigureAwait(false);
        if (issuer is not null)
        {
            context.Issuer = issuer;
        }
    }
}