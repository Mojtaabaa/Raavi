using Raavi.Domain.Common;

namespace Raavi.Migration.Persistence;

/// <summary>Workspace Confluence source used for single-page import and migration jobs (token protected, tenant-scoped RLS).</summary>
public sealed class TenantConfluenceConnection : Entity, ITenantOwned
{
    public const int MaxUrlLength = 500;
    public const int MaxProtectedTokenLength = 2000;

    private TenantConfluenceConnection() { }

    public Guid TenantId { get; private set; }

    public string BaseUrl { get; private set; } = string.Empty;

    public string? ProtectedToken { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public static TenantConfluenceConnection Create(string baseUrl, string protectedToken) => new()
    {
        BaseUrl = baseUrl,
        ProtectedToken = protectedToken,
    };

    public void Update(string baseUrl, string? protectedToken)
    {
        BaseUrl = baseUrl;
        if (!string.IsNullOrWhiteSpace(protectedToken))
        {
            ProtectedToken = protectedToken;
        }
    }

    public void ClearToken() => ProtectedToken = null;
}