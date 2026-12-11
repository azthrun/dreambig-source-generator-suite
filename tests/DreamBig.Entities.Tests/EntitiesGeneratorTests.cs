using System.Runtime.Loader;
using DreamBig.Entities.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace DreamBig.Entities.Tests;

/// <summary>
/// Edge cases are tested by compiling and running the output or by targeted assertions, diagnostics by ID and
/// location, and caching as plain checks; snapshots are kept for the main shape only (see the snapshot tests).
/// </summary>
public sealed class EntitiesGeneratorTests
{
    private const string MarkedPartialClass = """
        namespace Consumer;

        [global::DreamBig.Entities.Example]
        public partial class Target;
        """;

    [Fact]
    public void Generated_code_compiles_and_runs_in_the_Consumer_assembly()
    {
        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(MarkedPartialClass));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("Consumer.Target.ENT.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));

        using var assembly = new MemoryStream();
        var emit = output.Emit(assembly, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(emit.Success, string.Join(Environment.NewLine, emit.Diagnostics));

        assembly.Position = 0;
        var context = new AssemblyLoadContext("Consumer", isCollectible: true);
        try
        {
            var describe = context.LoadFromStream(assembly).GetType("Consumer.Target")!.GetMethod("Describe")!;
            Assert.Equal("Target is marked with [Example].", describe.Invoke(null, null));
        }
        finally
        {
            context.Unload();
        }
    }

    [Fact]
    public void A_class_in_a_keyword_namespace_generates_and_compiles()
    {
        const string Source = """
            namespace @class.@event;

            [global::DreamBig.Entities.Example]
            public partial class Target;
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("class.event.Target.ENT.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));
    }

    [Fact]
    public void A_marked_partial_record_gets_a_generated_record_part()
    {
        const string Source = """
            namespace Consumer;

            [global::DreamBig.Entities.Example]
            public partial record Target(int Value);
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Contains("partial record Target", Assert.Single(driver.GetRunResult().GeneratedTrees).ToString(), StringComparison.Ordinal);
        Assert.Single(output.GetTypeByMetadataName("Consumer.Target")!.GetMembers("Describe"));
    }

    [Fact]
    public void Reports_DBENT001_on_the_name_of_a_class_that_is_not_partial()
    {
        const string Source = """
            namespace Consumer;

            [global::DreamBig.Entities.Example]
            public class Target;
            """;

        var (_, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("DBENT001", diagnostic.Id);
        Assert.Equal(new(Source.IndexOf("Target", StringComparison.Ordinal), "Target".Length), diagnostic.Location.SourceSpan);
        var lineSpan = diagnostic.Location.GetLineSpan();
        Assert.Equal("Source0.cs", lineSpan.Path);
        Assert.Equal(new LinePosition(3, "public class ".Length), lineSpan.StartLinePosition);
        Assert.EndsWith("/src/DreamBig.Entities/diagnostics/DBENT001.md", diagnostic.Descriptor.HelpLinkUri, StringComparison.Ordinal);
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    [Fact]
    public void An_unrelated_edit_leaves_the_model_cached()
    {
        var compilation = GeneratorHarness.Compile(MarkedPartialClass);
        var driver = GeneratorHarness.Driver().RunGenerators(compilation, TestContext.Current.CancellationToken);

        // Re-parse the same file with an unrelated addition: the generator re-runs its transform for this file,
        // and the model must compare equal, so nothing downstream runs again.
        var tree = compilation.SyntaxTrees.Single();
        var edited = CSharpSyntaxTree.ParseText(MarkedPartialClass + "\n\ninternal sealed class Unrelated;\n", path: tree.FilePath, cancellationToken: TestContext.Current.CancellationToken);
        driver = driver.RunGenerators(compilation.ReplaceSyntaxTree(tree, edited), TestContext.Current.CancellationToken);

        var outputs = driver.GetRunResult().Results.Single().TrackedSteps[EntitiesGenerator.TargetsStep].SelectMany(step => step.Outputs);
        Assert.All(outputs, output => Assert.Contains(output.Reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged }));
        Assert.NotEmpty(outputs);
    }
}
