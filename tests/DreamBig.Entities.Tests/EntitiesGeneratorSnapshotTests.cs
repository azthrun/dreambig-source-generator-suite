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

    /// <summary>Snapshot 2: a fully customised Entity, with other names and types, virtual members and a non-public setter.</summary>
    [Fact]
    public Task A_fully_customised_Entity() =>
        VerifyGenerated("""
            using System;
            using DreamBig.Entities;

            namespace Consumer;

            [Entity(
                IdType = typeof(long),
                TimestampType = typeof(DateTime),
                ActorType = typeof(Guid),
                Virtual = true,
                SetterAccess = SetterAccess.Protected,
                IdName = "{Entity}Id",
                CreatedAtName = "Created",
                UpdatedAtName = "Modified",
                CreatedByName = "Author",
                UpdatedByName = "Editor")]
            public partial class Order;
            """);

    /// <summary>Snapshot 3: an Entity with Soft delete and a Concurrency token.</summary>
    [Fact]
    public Task An_Entity_with_Soft_delete_and_a_Concurrency_token() =>
        VerifyGenerated("namespace Consumer;\n\n[global::DreamBig.Entities.Entity(UseSoftDelete = true, UseConcurrencyToken = true)]\npublic partial class Order;\n");

    /// <summary>Snapshot 4: an Entity with Id equality, and no other Member groups than the Identity it needs.</summary>
    [Fact]
    public Task An_Entity_with_Id_equality() =>
        VerifyGenerated("namespace Consumer;\n\n[global::DreamBig.Entities.Entity(UseIdEquality = true, UseTimestamps = false, UseActor = false)]\npublic partial class Order;\n");

    /// <summary>Snapshot 5: an Entity hierarchy, in which the derived Entity gets only the group its base lacks.</summary>
    [Fact]
    public Task A_derived_Entity_in_an_Entity_hierarchy() =>
        VerifyGenerated(
            "namespace Consumer;\n\n[global::DreamBig.Entities.Entity]\npublic partial class Animal;\n\n[global::DreamBig.Entities.Entity(UseSoftDelete = true)]\npublic partial class Dog : Animal;\n",
            "Consumer.Dog.ENT.g.cs");

    /// <summary>Verifies the one generated file, or the one with the given name when there are more.</summary>
    private static SettingsTask VerifyGenerated(string source, string? fileName = null)
    {
        var (output, _, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));
        Assert.DoesNotContain(GeneratorHarness.Problems(output), problem => problem.Id != "CS1591"); // The Consumer's type has no docs here.
        var generated = Assert.Single(driver.GetRunResult().GeneratedTrees, tree => fileName is null || Path.GetFileName(tree.FilePath) == fileName);

        return Verify(generated.GetText(TestContext.Current.CancellationToken).ToString(), extension: "cs")
            .ScrubLinesWithReplace(line => line.Replace($"\"{Version}\"", "\"<version>\"", StringComparison.Ordinal));
    }
}
