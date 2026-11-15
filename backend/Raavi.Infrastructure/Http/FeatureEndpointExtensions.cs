using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Application.Abstractions.Features;

namespace Raavi.Infrastructure.Http;

public static class FeatureEndpointExtensions
{
    public static RouteGroupBuilder RequireRaaviFeature(this RouteGroupBuilder group, string featureKey)
    {
        ArgumentNullException.ThrowIfNull(group);
        group.AddEndpointFilter(async (context, next) =>
        {
            var gate = context.HttpContext.RequestServices.GetRequiredService<IRaaviFeatureGate>();
            if (!await gate.IsEnabledAsync(featureKey, context.HttpContext.RequestAborted).ConfigureAwait(false))
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status404NotFound,
                    title: "Feature not available",
                    extensions: new Dictionary<string, object?> { ["code"] = "feature.disabled" });
            }

            return await next(context).ConfigureAwait(false);
        });
        return group;
    }
}