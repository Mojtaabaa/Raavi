using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Raavi.Agents;

internal static class AgentArgumentsHash
{
    private static readonly JsonSerializerOptions Compact = new() { WriteIndented = false };

    public static string Compute(JsonElement arguments)
    {
        var canonical = Canonicalize(arguments);
        var bytes = Encoding.UTF8.GetBytes(canonical);
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    private static string Canonicalize(JsonElement element) => JsonSerializer.Serialize(element, Compact);
}