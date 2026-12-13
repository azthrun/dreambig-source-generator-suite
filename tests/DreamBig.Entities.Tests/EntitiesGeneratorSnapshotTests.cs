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
    public Task A_default_Entity() =>
        VerifyGenerated("namespace Consumer;\n\n[global::DreamBig.Entities.Entity]\npublic partial class Order;\n");

    /// <summary>Snapshot 3: an Entity with Soft delete and a Concurrency token.</summary>
    [Fact]
    public Task An_Entity_with_Soft_delete_and_a_Concurrency_token() =>
        VerifyGenerated("namespace Consumer;\n\n[global::DreamBig.Entities.Entity(UseSoftDelete = true, UseConcurrencyToken = true)]\npublic partial class Order;\n");

    private static Task VerifyGenerated(string source)
    {
        var (_, _, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));
        var generated = Assert.Single(driver.GetRunResult().GeneratedTrees);

        return Verify(generated.GetText(TestContext.Current.CancellationToken).ToString(), extension: "cs")
            .ScrubLinesWithReplace(line => line.Replace($"\"{Version}\"", "\"<version>\"", StringComparison.Ordinal));
    }
}
