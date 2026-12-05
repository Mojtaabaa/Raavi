using System.Security.Claims;

namespace Raavi.Agents.Application;

/// <summary>PAT requests carry <c>raavi:pat_id</c> (Identity PAT handler). Approval must use an interactive session.</summary>
internal static class AgentOperationAuth
{
    public const string PatIdClaim = "raavi:pat_id";

    public static bool IsPersonalAccessToken(ClaimsPrincipal? user) =>
        user?.HasClaim(c => c.Type == PatIdClaim) == true;
}