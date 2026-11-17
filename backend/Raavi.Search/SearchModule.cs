using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Application.Abstractions.Search;
using Raavi.Search.OpenSearch;

namespace Raavi.Search;

public static class SearchModule
{
    /// <summary>
    /// Registers full-text search services. When Raavi:Search:OpenSearch:Url is configured, registers <see cref="OpenSearchIndex"/>;
    /// otherwise no <see cref="IFullTextIndex"/> is registered and callers fall back to SQL search.
    /// </summary>
    public static IServiceCollection AddSearchModule(this IServiceCollection services, IConfiguration configuration)
    {
        if (!string.IsNullOrWhiteSpace(configuration["Raavi:Search:OpenSearch:Url"]))
        {
            services.AddScoped<IFullTextIndex, OpenSearchIndex>();
        }

        services.AddHttpClient("opensearch").ConfigureHttpClient(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(10);
        });
        return services;
    }
}
