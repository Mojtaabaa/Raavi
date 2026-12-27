using Microsoft.Extensions.Configuration;

namespace Raavi.Wiki.Editor;

/// <summary>
/// Rewrites configured path-prefix hrefs (e.g. <c>vianna/UI/...</c>) to absolute http(s) bases.
/// Installation defaults: <c>Raavi:Links:PathRewrites</c>; per-tenant rows via <see cref="LinkPathRewriteCatalog"/>.
/// </summary>
public static class LinkPathRewrites
{
    private static volatile IReadOnlyList<Rule> _installationRules = [];

    public readonly record struct Rule(string Prefix, string BaseUrl);

    public static void Configure(IConfiguration configuration) =>
        _installationRules = RulesFromConfiguration(configuration);

    public static IReadOnlyList<Rule> InstallationRules() => _installationRules;

    public static IReadOnlyList<Rule> RulesFromConfiguration(IConfiguration configuration)
    {
        var list = new List<Rule>();
        foreach (var child in configuration.GetSection("Raavi:Links:PathRewrites").GetChildren())
        {
            var prefix = (child["Prefix"] ?? string.Empty).Trim().TrimEnd('/').ToLowerInvariant();
            var baseUrl = (child["BaseUrl"] ?? string.Empty).Trim().TrimEnd('/');
            if (prefix.Length == 0 || baseUrl.Length == 0)
            {
                continue;
            }

            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            {
                continue;
            }

            list.Add(new Rule(prefix, baseUrl));
        }

        return Sort(list);
    }

    public static Rule[] MergeAndSort(IReadOnlyList<Rule> globals, IReadOnlyList<Rule> tenant) =>
        Sort(globals.Concat(tenant).ToList());

    private static Rule[] Sort(List<Rule> list) =>
        list.OrderByDescending(r => r.Prefix.Length).ToArray();

    /// <summary>True when <paramref name="href"/> is a configured path-prefix link (safe to store).</summary>
    public static bool IsConfiguredPath(string href, IReadOnlyList<Rule> rules) => TryRewrite(rules, href, out _);

    /// <summary>Legacy: installation rules only (prefer <see cref="LinkPathRewriteCatalog"/>).</summary>
    public static bool IsConfiguredPath(string href) => TryRewrite(_installationRules, href, out _);

    /// <summary>Legacy: installation rules only.</summary>
    public static IReadOnlyList<Rule> All() => _installationRules;

    /// <summary>Legacy: installation rules only.</summary>
    public static bool TryRewrite(string href, out string absolute) => TryRewrite(_installationRules, href, out absolute);

    /// <summary>Maps <c>{Prefix}/rest...</c> to <c>{BaseUrl}/rest...</c>. Also matches absolute http(s) hrefs against host/path prefixes (e.g. Jira → Templar).</summary>
    public static bool TryRewrite(IReadOnlyList<Rule> rules, string href, out string absolute)
    {
        absolute = string.Empty;
        if (string.IsNullOrWhiteSpace(href) || href != href.Trim() || href.Contains('\\', StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var rule in rules)
        {
            if (TryMatchRule(rule, href, out absolute))
            {
                return true;
            }
        }

        if (Uri.TryCreate(href, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
        {
            var path = uri.AbsolutePath;
            if (path == "/")
            {
                path = string.Empty;
            }

            var withScheme = $"{uri.Scheme}://{uri.Authority}{path}";
            var hostPath = $"{uri.Authority}{path}";
            var querySuffix = uri.Query + uri.Fragment;
            foreach (var rule in rules)
            {
                if (TryMatchRule(rule, withScheme, out absolute))
                {
                    absolute += querySuffix;
                    return true;
                }

                if (TryMatchRule(rule, hostPath, out absolute))
                {
                    absolute += querySuffix;
                    return true;
                }
            }
        }

        return false;
    }

    private static bool TryMatchRule(Rule rule, string candidate, out string absolute)
    {
        absolute = string.Empty;
        if (candidate.Length == rule.Prefix.Length && candidate.Equals(rule.Prefix, StringComparison.OrdinalIgnoreCase))
        {
            if (!rule.Prefix.Contains('/', StringComparison.Ordinal))
            {
                return false;
            }

            absolute = rule.BaseUrl + "/";
            return true;
        }

        if (candidate.Length > rule.Prefix.Length
            && candidate.StartsWith(rule.Prefix, StringComparison.OrdinalIgnoreCase)
            && candidate[rule.Prefix.Length] == '/')
        {
            absolute = rule.BaseUrl + candidate[rule.Prefix.Length..];
            return true;
        }

        return false;
    }

    /// <summary>Path-prefix links without a scheme (stored in migrated bodies) — safe to keep; rewrite on render when a rule exists.</summary>
    public static bool LooksLikePathPrefixCandidate(string href)
    {
        if (string.IsNullOrWhiteSpace(href) || href != href.Trim() || href.Contains('\\', StringComparison.Ordinal))
        {
            return false;
        }

        if (href.StartsWith('/') || href.StartsWith('#'))
        {
            return false;
        }

        if (href.Contains("://", StringComparison.Ordinal) || href.StartsWith("//", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var ch in href)
        {
            if (char.IsWhiteSpace(ch) || char.IsControl(ch))
            {
                return false;
            }
        }

        return href.Contains('/', StringComparison.Ordinal);
    }
}