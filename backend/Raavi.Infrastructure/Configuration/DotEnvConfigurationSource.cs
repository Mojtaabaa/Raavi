using Microsoft.Extensions.Configuration;

namespace Raavi.Infrastructure.Configuration;

/// <summary>
/// Loads a simple KEY=VALUE environment file (secrets/installation.env) into the configuration pipeline.
/// Lines starting with # are comments. The <paramref name="prefix"/> is stripped from each key so that
/// RAAVI_ConnectionStrings__Default becomes ConnectionStrings:Default in the configuration hierarchy.
/// OS environment variables are added afterwards and win over values in this file.
/// </summary>
internal sealed class DotEnvConfigurationSource(string filePath, string prefix) : IConfigurationSource
{
    public IConfigurationProvider Build(IConfigurationBuilder builder) => new DotEnvConfigurationProvider(filePath, prefix);
}

internal sealed class DotEnvConfigurationProvider(string filePath, string prefix) : ConfigurationProvider
{
    public override void Load()
    {
        Data = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var raw in File.ReadAllLines(filePath))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith('#'))
                {
                    continue;
                }

                var eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }

                var key = line[..eq].Trim();
                var value = line[(eq + 1)..].Trim();

                // Strip surrounding quotes (single or double) from the value.
                if (value.Length >= 2 && ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
                {
                    value = value[1..^1];
                }

                // Strip the RAAVI_ prefix and convert __ to : for the configuration hierarchy.
                if (!key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                var configKey = key[prefix.Length..].Replace("__", ConfigurationPath.KeyDelimiter);

                Data[configKey] = value;
            }
        }
        catch (IOException)
        {
            // If the file disappears after the existence check, treat it as empty.
        }
    }
}
