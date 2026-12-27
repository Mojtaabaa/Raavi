using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting.Internal;
using Raavi.Infrastructure.Configuration;
using Xunit;

namespace Raavi.Tests.Infrastructure;

/// <summary>
/// Verifies that sandbox/secrets/installation.env is loaded by AddRaaviSandboxConfiguration
/// so that RAAVI_* variables in that file reach the application without needing OS-level env vars.
/// </summary>
public sealed class DotEnvConfigurationTests : IDisposable
{
    private readonly string _root;

    public DotEnvConfigurationTests()
    {
        _root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        // Minimal sandbox layout: config/, data/, secrets/
        Directory.CreateDirectory(Path.Combine(_root, "config"));
        Directory.CreateDirectory(Path.Combine(_root, "data", "keys"));
        Directory.CreateDirectory(Path.Combine(_root, "secrets"));

        // Required appsettings.json (minimal)
        File.WriteAllText(Path.Combine(_root, "config", "appsettings.json"), "{}");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private ConfigurationManager Load(string? envContent = null)
    {
        if (envContent is not null)
        {
            File.WriteAllText(Path.Combine(_root, "secrets", "installation.env"), envContent);
        }

        var env = new HostingEnvironment { EnvironmentName = "Production", ContentRootPath = _root };
        var cfg = new ConfigurationManager();
        cfg.AddRaaviSandboxConfiguration(env, explicitPath: Path.Combine(_root, "config"));
        return cfg;
    }

    [Fact]
    public void Reads_signing_key_from_installation_env()
    {
        var cfg = Load("RAAVI_Raavi__PublicDocumentation__AttachmentSigningKey=test-key-abc123\n");
        Assert.Equal("test-key-abc123", cfg["Raavi:PublicDocumentation:AttachmentSigningKey"]);
    }

    [Fact]
    public void Reads_connection_string_from_installation_env()
    {
        var cfg = Load("RAAVI_ConnectionStrings__Default=Server=.;Database=Raavi\n");
        Assert.Equal("Server=.;Database=Raavi", cfg["ConnectionStrings:Default"]);
    }

    [Fact]
    public void Ignores_comments_and_blank_lines()
    {
        var cfg = Load("# comment\n\nRAAVI_Raavi__PublicDocumentation__AttachmentSigningKey=abc123\n");
        Assert.Equal("abc123", cfg["Raavi:PublicDocumentation:AttachmentSigningKey"]);
    }

    [Fact]
    public void Strips_surrounding_quotes()
    {
        var cfg = Load("RAAVI_Raavi__Collaboration__ServiceKey=\"my secret value\"\n");
        Assert.Equal("my secret value", cfg["Raavi:Collaboration:ServiceKey"]);
    }

    [Fact]
    public void Missing_env_file_does_not_throw()
    {
        var cfg = Load(); // no installation.env
        Assert.Null(cfg["Raavi:PublicDocumentation:AttachmentSigningKey"]);
    }
}
