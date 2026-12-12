using System.Reflection;
using DreamBig.Entities.Generator;

namespace DreamBig.Entities.Tests;

/// <summary>
/// The few Verify snapshots of generated code (minimal policy: about one per feature, soft cap about five per Product).
/// Snapshots live in <c>Snapshots/</c>; the Product version is scrubbed so a release does not change them.
/// </summary>
public sealed class EntitiesGeneratorSnapshotTests
{
    private static readonly string Version = typeof(EntitiesGenerator).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    /// <summary>Snapshot 1: a default Entity.</summary>
    [Fact]
    public Task A_default_Entity()
    {
        const string Source = "namespace Consumer;\n\n[global::DreamBig.Entities.Entity]\npublic partial class Order;\n";

        var (_, _, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));
        var generated = Assert.Single(driver.GetRunResult().GeneratedTrees);

        return Verify(generated.GetText(TestContext.Current.CancellationToken).ToString(), extension: "cs")
            .ScrubLinesWithReplace(line => line.Replace($"\"{Version}\"", "\"<version>\"", StringComparison.Ordinal));
    }
}
