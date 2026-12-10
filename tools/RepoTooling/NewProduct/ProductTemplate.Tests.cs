namespace RepoTooling.NewProduct;

public static partial class ProductTemplate
{
    /// <summary>
    /// The tests project: example compile-and-run, diagnostic, and caching tests as plain assertions, plus the one
    /// Verify snapshot (kept in <c>Snapshots/</c>) that the minimal-snapshot policy allows per feature.
    /// </summary>
    private static IEnumerable<ScaffoldFile> TestFiles(ProductRequest request, string generatorClass)
    {
        var n = request.Name;
        var code = request.ShortCode;
        var diagnosticId = ExampleDiagnosticId(request);
        var dir = $"tests/{n}.Tests";

        yield return new($"{dir}/{n}.Tests.csproj", $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="../../src/{n}/{n}.csproj" />
                <ProjectReference Include="../../src/{n}.Generator/{n}.Generator.csproj" />
              </ItemGroup>
            </Project>

            """);

        yield return new($"{dir}/GeneratorHarness.cs", $$"""
            using System.Collections.Immutable;
            using {{n}}.Generator;
            using Microsoft.CodeAnalysis;
            using Microsoft.CodeAnalysis.CSharp;

            namespace {{n}}.Tests;

            /// <summary>Compiles Consumer source and runs the generator over it, as a Consumer's build would.</summary>
            internal static class GeneratorHarness
            {
                private static readonly MetadataReference[] References =
                [
                    .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
                        .Split(Path.PathSeparator)
                        .Append(typeof(ExampleAttribute).Assembly.Location)
                        .Distinct(StringComparer.Ordinal)
                        .Select(path => MetadataReference.CreateFromFile(path)),
                ];

                /// <summary>Compiles the sources as files <c>Source0.cs</c>, <c>Source1.cs</c>, and so on, so tests can assert diagnostic paths.</summary>
                public static CSharpCompilation Compile(params string[] sources) =>
                    CSharpCompilation.Create(
                        "Consumer",
                        sources.Select((source, i) => CSharpSyntaxTree.ParseText(source, path: $"Source{i}.cs", cancellationToken: TestContext.Current.CancellationToken)),
                        References,
                        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

                /// <summary>A driver for the generator; step tracking is on so tests can assert on caching.</summary>
                public static GeneratorDriver Driver() =>
                    CSharpGeneratorDriver.Create(
                        [new {{generatorClass}}().AsSourceGenerator()],
                        driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

                /// <summary>Runs the generator; returns the compilation with generated sources added and the generator's own diagnostics.</summary>
                public static (Compilation Output, ImmutableArray<Diagnostic> Diagnostics, GeneratorDriver Driver) Run(Compilation compilation)
                {
                    var driver = Driver().RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics, TestContext.Current.CancellationToken);
                    return (output, diagnostics, driver);
                }

                /// <summary>Compiler warnings and errors of the compilation, generated code included.</summary>
                public static IEnumerable<Diagnostic> Problems(Compilation compilation) =>
                    compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(d => d.Severity >= DiagnosticSeverity.Warning);
            }

            """);

        yield return new($"{dir}/{generatorClass}Tests.cs", $$""""
            using System.Runtime.Loader;
            using {{n}}.Generator;
            using Microsoft.CodeAnalysis;
            using Microsoft.CodeAnalysis.CSharp;
            using Microsoft.CodeAnalysis.Text;

            namespace {{n}}.Tests;

            /// <summary>
            /// Edge cases are tested by compiling and running the output or by targeted assertions, diagnostics by ID and
            /// location, and caching as plain checks; snapshots are kept for the main shape only (see the snapshot tests).
            /// </summary>
            public sealed class {{generatorClass}}Tests
            {
                private const string MarkedPartialClass = """
                    namespace Consumer;

                    [global::{{n}}.Example]
                    public partial class Target;
                    """;

                [Fact]
                public void Generated_code_compiles_and_runs_in_the_Consumer_assembly()
                {
                    var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(MarkedPartialClass));

                    Assert.Empty(diagnostics);
                    Assert.Empty(GeneratorHarness.Problems(output));
                    Assert.Equal("Consumer.Target.{{code}}.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));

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

                        [global::{{n}}.Example]
                        public partial class Target;
                        """;

                    var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

                    Assert.Empty(diagnostics);
                    Assert.Empty(GeneratorHarness.Problems(output));
                    Assert.Equal("class.event.Target.{{code}}.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));
                }

                [Fact]
                public void A_marked_partial_record_gets_a_generated_record_part()
                {
                    const string Source = """
                        namespace Consumer;

                        [global::{{n}}.Example]
                        public partial record Target(int Value);
                        """;

                    var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

                    Assert.Empty(diagnostics);
                    Assert.Empty(GeneratorHarness.Problems(output));
                    Assert.Contains("partial record Target", Assert.Single(driver.GetRunResult().GeneratedTrees).ToString(), StringComparison.Ordinal);
                    Assert.Single(output.GetTypeByMetadataName("Consumer.Target")!.GetMembers("Describe"));
                }

                [Fact]
                public void Reports_{{diagnosticId}}_on_the_name_of_a_class_that_is_not_partial()
                {
                    const string Source = """
                        namespace Consumer;

                        [global::{{n}}.Example]
                        public class Target;
                        """;

                    var (_, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

                    var diagnostic = Assert.Single(diagnostics);
                    Assert.Equal("{{diagnosticId}}", diagnostic.Id);
                    Assert.Equal(new(Source.IndexOf("Target", StringComparison.Ordinal), "Target".Length), diagnostic.Location.SourceSpan);
                    var lineSpan = diagnostic.Location.GetLineSpan();
                    Assert.Equal("Source0.cs", lineSpan.Path);
                    Assert.Equal(new LinePosition(3, "public class ".Length), lineSpan.StartLinePosition);
                    Assert.EndsWith("/src/{{n}}/diagnostics/{{diagnosticId}}.md", diagnostic.Descriptor.HelpLinkUri, StringComparison.Ordinal);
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

                    var outputs = driver.GetRunResult().Results.Single().TrackedSteps[{{generatorClass}}.TargetsStep].SelectMany(step => step.Outputs);
                    Assert.All(outputs, output => Assert.Contains(output.Reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged }));
                    Assert.NotEmpty(outputs);
                }
            }

            """");

        yield return new($"{dir}/{generatorClass}SnapshotTests.cs", $$"""
            using System.Reflection;
            using {{n}}.Generator;

            namespace {{n}}.Tests;

            /// <summary>
            /// The few Verify snapshots of generated code (minimal policy: about one per feature, soft cap about five per Product).
            /// Snapshots live in <c>Snapshots/</c>; the Product version is scrubbed so a release does not change them.
            /// </summary>
            public sealed class {{generatorClass}}SnapshotTests
            {
                private static readonly string Version = typeof({{generatorClass}}).Assembly
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

                [Fact]
                public Task Generates_a_Describe_method_for_a_marked_partial_class()
                {
                    const string Source = "namespace Consumer;\n\n[global::{{n}}.Example]\npublic partial class Target;\n";

                    var (_, _, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));
                    var generated = Assert.Single(driver.GetRunResult().GeneratedTrees);

                    return Verify(generated.GetText(TestContext.Current.CancellationToken).ToString(), extension: "cs")
                        .ScrubLinesWithReplace(line => line.Replace($"\"{Version}\"", "\"<version>\"", StringComparison.Ordinal));
                }
            }

            """);

        yield return new($"{dir}/SnapshotSettings.cs", $$"""
            using System.Runtime.CompilerServices;

            namespace {{n}}.Tests;

            internal static class SnapshotSettings
            {
                /// <summary>Keeps every Verify snapshot in the project's <c>Snapshots/</c> folder.</summary>
                [ModuleInitializer]
                internal static void Initialize() =>
                    Verifier.DerivePathInfo((_, projectDirectory, type, method) =>
                        new PathInfo(Path.Combine(projectDirectory, "Snapshots"), type.Name, method.Name));
            }

            """);

        yield return new($"{dir}/Snapshots/{generatorClass}SnapshotTests.Generates_a_Describe_method_for_a_marked_partial_class.verified.cs", $$"""
            // <auto-generated/>
            #nullable enable

            namespace Consumer
            {
                partial class Target
                {
                    /// <summary>Describes this class. Generated by {{n}}.</summary>
                    [global::System.CodeDom.Compiler.GeneratedCode("{{n}}", "<version>")]
                    public static string Describe() => "Target is marked with [Example].";
                }
            }

            """);
    }
}
