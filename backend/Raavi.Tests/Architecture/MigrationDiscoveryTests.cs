using System.Text.RegularExpressions;
using Raavi.Tests.Wiki;

namespace Raavi.Tests.Architecture;

/// <summary>
/// EF discovers a migration only through the [Migration] attribute in its generated Designer file. A hand-written
/// migration without one compiles but is never applied, so the schema drifts from the model snapshot.
/// </summary>
public sealed class MigrationDiscoveryTests
{
    [Fact]
    public void Every_migration_class_has_a_discoverable_designer()
    {
        var backend = Path.Combine(RaaviDocumentTests.RepoRoot, "backend");
        var separator = Path.DirectorySeparatorChar;
        var migrationDirs = Directory.GetDirectories(backend, "Migrations", SearchOption.AllDirectories)
            .Where(dir => !dir.Contains($"{separator}bin{separator}") && !dir.Contains($"{separator}obj{separator}"))
            .ToList();
        Assert.NotEmpty(migrationDirs);

        var missing = new List<string>();
        foreach (var dir in migrationDirs)
        {
            foreach (var file in Directory.GetFiles(dir, "*.cs"))
            {
                var name = Path.GetFileName(file);
                if (!Regex.IsMatch(name, @"^\d{14}_.*\.cs$") || name.EndsWith(".Designer.cs", StringComparison.Ordinal))
                {
                    continue;
                }

                if (!File.ReadAllText(file).Contains(": Migration", StringComparison.Ordinal))
                {
                    continue;
                }

                var designer = Path.Combine(dir, name[..^3] + ".Designer.cs");
                if (!File.Exists(designer) || !File.ReadAllText(designer).Contains("[Migration(", StringComparison.Ordinal))
                {
                    missing.Add(Path.GetRelativePath(backend, file).Replace('\\', '/'));
                }
            }
        }

        Assert.True(missing.Count == 0, "Migration classes without a discoverable Designer ([Migration]): " + string.Join(", ", missing));
    }
}
