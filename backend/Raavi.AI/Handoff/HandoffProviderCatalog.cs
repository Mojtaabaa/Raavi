using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Raavi.AI.Persistence;

namespace Raavi.AI.Handoff;

public sealed record HandoffProviderDto(
    Guid Id,
    string Name,
    string DisplayName,
    string? Description,
    string BaseUrl,
    string? Icon,
    bool IsEnabled,
    int SortOrder,
    bool IsDefault,
    string OpenMode,
    bool IsInstallationDefault);

public sealed class HandoffProviderCatalog(
    AiDbContext db,
    IConfiguration configuration,
    IOptions<HandoffOptions> options)
{
    private static readonly Guid InstallNamespace = Guid.Parse("c4c8e8d9-8e2f-4c5a-b6c3-0f12a6a9e3d1");

    public int MaxContentLength => options.Value.MaxContentLength > 0 ? options.Value.MaxContentLength : 200_000;

    public IReadOnlyList<HandoffProviderDto> InstallationDefaults()
    {
        var seeds = HandoffOptionsFromConfiguration(configuration);
        if (seeds.Count == 0)
        {
            seeds = DefaultSeedList();
        }

        return seeds.Select(s => ToDto(InstallationId(s.Name), s.Name, s.DisplayName, s.Description, s.BaseUrl, s.Icon, s.IsEnabled, s.SortOrder, s.IsDefault, s.OpenMode, true)).ToList();
    }

    public async Task<IReadOnlyList<HandoffProviderDto>> ListEnabledForUserAsync(CancellationToken ct)
    {
        var merged = await MergeAsync(includeDisabled: false, ct).ConfigureAwait(false);
        return merged.Where(p => p.IsEnabled).OrderBy(p => p.SortOrder).ThenBy(p => p.DisplayName).ToList();
    }

    public async Task<IReadOnlyList<HandoffProviderDto>> ListAdminAsync(CancellationToken ct)
    {
        var tenant = await db.HandoffProviders.AsNoTracking()
            .OrderBy(p => p.SortOrder).ThenBy(p => p.Name)
            .ToListAsync(ct).ConfigureAwait(false);
        return tenant.Select(MapEntity).ToList();
    }

    public async Task<IReadOnlyList<HandoffProviderDto>> MergeAsync(bool includeDisabled, CancellationToken ct)
    {
        var install = InstallationDefaults().ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        var tenant = await db.HandoffProviders.AsNoTracking().ToListAsync(ct).ConfigureAwait(false);
        foreach (var row in tenant)
        {
            install[row.Name] = MapEntity(row);
        }

        var list = install.Values.Where(p => includeDisabled || p.IsEnabled).OrderBy(p => p.SortOrder).ThenBy(p => p.DisplayName).ToList();
        if (list.Count == 0)
        {
            return list;
        }

        if (list.All(p => !p.IsDefault))
        {
            list[0] = list[0] with { IsDefault = true };
        }

        return list;
    }

    public async Task<HandoffProviderDto?> FindEnabledAsync(Guid id, CancellationToken ct)
    {
        var list = await ListEnabledForUserAsync(ct).ConfigureAwait(false);
        return list.FirstOrDefault(p => p.Id == id);
    }

    private static HandoffProviderDto MapEntity(AiHandoffProvider p) => new(
        p.Id, p.Name, p.DisplayName, p.Description, p.BaseUrl, p.Icon, p.IsEnabled, p.SortOrder, p.IsDefault, p.OpenMode.ToString(), false);

    private static HandoffProviderDto ToDto(Guid id, string name, string displayName, string? description, string baseUrl, string? icon, bool enabled, int sort, bool isDefault, string openMode, bool install) =>
        new(id, name, displayName, description, baseUrl, icon, enabled, sort, isDefault, openMode, install);

    public static Guid InstallationId(string name)
    {
        var bytes = Encoding.UTF8.GetBytes(name.Trim().ToLowerInvariant());
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(bytes, hash);
        var idBytes = InstallNamespace.ToByteArray();
        for (var i = 0; i < 16; i++)
        {
            idBytes[i] = (byte)(idBytes[i] ^ hash[i]);
        }

        return new Guid(idBytes);
    }

    private static List<HandoffProviderSeed> HandoffOptionsFromConfiguration(IConfiguration configuration)
    {
        var list = new List<HandoffProviderSeed>();
        foreach (var child in configuration.GetSection($"{HandoffOptions.Section}:DefaultProviders").GetChildren())
        {
            var name = child["Name"] ?? string.Empty;
            var display = child["DisplayName"] ?? name;
            var url = child["BaseUrl"] ?? string.Empty;
            if (name.Length == 0 || !HandoffUrlRules.IsSafeBaseUrl(url))
            {
                continue;
            }

            list.Add(new HandoffProviderSeed
            {
                Name = name,
                DisplayName = display,
                Description = child["Description"],
                BaseUrl = url,
                Icon = child["Icon"],
                IsEnabled = !string.Equals(child["IsEnabled"], "false", StringComparison.OrdinalIgnoreCase),
                SortOrder = int.TryParse(child["SortOrder"], out var o) ? o : list.Count + 1,
                IsDefault = string.Equals(child["IsDefault"], "true", StringComparison.OrdinalIgnoreCase),
                OpenMode = child["OpenMode"] ?? "NewTab",
            });
        }

        return list.OrderBy(p => p.SortOrder).ToList();
    }

    private static List<HandoffProviderSeed> DefaultSeedList() =>
    [
        new() { Name = "chatgpt", DisplayName = "ChatGPT", BaseUrl = "https://chatgpt.com", Icon = "pi pi-comments", SortOrder = 1, IsDefault = true },
        new() { Name = "claude", DisplayName = "Claude", BaseUrl = "https://claude.ai", Icon = "pi pi-sparkles", SortOrder = 2 },
        new() { Name = "gemini", DisplayName = "Gemini", BaseUrl = "https://gemini.google.com", Icon = "pi pi-google", SortOrder = 3 },
        new() { Name = "deepseek", DisplayName = "DeepSeek", BaseUrl = "https://chat.deepseek.com", Icon = "pi pi-bolt", SortOrder = 4 },
    ];
}