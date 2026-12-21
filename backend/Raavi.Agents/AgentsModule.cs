using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Raavi.Agents.Api;
using Raavi.Agents.Application;
using Raavi.Application.Abstractions.Agents;
using Raavi.Agents.Persistence;
using Raavi.Infrastructure.Persistence;

namespace Raavi.Agents;

public static class AgentsModule
{
    public const string Name = "agents";

    public static IServiceCollection AddAgentsModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddRaaviDbContext<AgentsDbContext>(configuration, AgentsDbContext.HistorySchema);
        services.AddOptions<AgentsOptions>().Bind(configuration.GetSection(AgentsOptions.Section));
        services.AddOptions<McpOptions>().Bind(configuration.GetSection(McpOptions.Section));
        services.AddMcpGatewayHealthClient();
        services.AddScoped<McpGatewayStatusService>();
        services.AddScoped<McpOAuthMetadataService>();
        services.AddScoped<AgentOperationHandlerRegistry>();
        services.AddScoped<AgentOperationService>();
        services.TryAddScoped<IAgentOperationNotifier, NoOpAgentOperationNotifier>();
        return services;
    }

    public static void MapAgentOperationEndpoints(this RouteGroupBuilder api)
    {
        AgentOperationEndpoints.MapAgentOperationEndpoints(api);
        AgentOperationEndpoints.MapAgentAdminEndpoints(api);
        AgentOperationEndpoints.MapMcpAdminEndpoints(api);
        McpOAuthEndpoints.MapMcpOAuthApiEndpoints(api);
    }

    public static void MapMcpOAuthWellKnownEndpoints(this WebApplication app) =>
        McpOAuthEndpoints.MapMcpOAuthWellKnownEndpoints(app);
}