using System.Collections.Immutable;
using System.Runtime.Loader;
using DreamBig.Entities.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DreamBig.Entities.Tests;

/// <summary>Compiles Consumer source and runs the generator over it, as a Consumer's build would.</summary>
internal static class GeneratorHarness
{
    private static readonly MetadataReference[] References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Append(typeof(EntityAttribute).Assembly.Location)
            .Distinct(StringComparer.Ordinal)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];

    /// <summary>
    /// The parse options of a Consumer project: the latest C# version, with documentation comments checked so that a
    /// missing XML doc on a public generated member shows up as a warning.
    /// </summary>
    public static CSharpParseOptions ConsumerParseOptions { get; } =
        new(LanguageVersion.Latest, DocumentationMode.Diagnose);

    /// <summary>Compiles the sources as files <c>Source0.cs</c>, <c>Source1.cs</c>, and so on, so tests can assert diagnostic paths.</summary>
    public static CSharpCompilation Compile(params string[] sources) => Compile(ConsumerParseOptions, sources);

    /// <summary>Compiles the sources with the given parse options, e.g. an older <see cref="LanguageVersion"/>.</summary>
    public static CSharpCompilation Compile(CSharpParseOptions options, params string[] sources) =>
        CSharpCompilation.Create(
            "Consumer",
            sources.Select((source, i) => CSharpSyntaxTree.ParseText(source, options, path: $"Source{i}.cs", cancellationToken: TestContext.Current.CancellationToken)),
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    /// <summary>The compilation as a project targeting netstandard2.0, whose framework has no <c>IsExternalInit</c>, builds it.</summary>
    public static CSharpCompilation OnNetStandard20(CSharpCompilation compilation) =>
        compilation.WithReferences(
            Basic.Reference.Assemblies.NetStandard20.References.All.Append<MetadataReference>(MetadataReference.CreateFromFile(typeof(EntityAttribute).Assembly.Location)));

    /// <summary>
    /// A driver for the generator that parses generated code with the given options, as a Consumer's build does with
    /// the project's own; step tracking is on so tests can assert on caching.
    /// </summary>
    public static GeneratorDriver Driver(CSharpParseOptions? options = null) =>
        CSharpGeneratorDriver.Create(
            [new EntitiesGenerator().AsSourceGenerator()],
            parseOptions: options ?? ConsumerParseOptions,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

    /// <summary>Runs the generator; returns the compilation with generated sources added and the generator's own diagnostics.</summary>
    public static (Compilation Output, ImmutableArray<Diagnostic> Diagnostics, GeneratorDriver Driver) Run(Compilation compilation)
    {
        var options = (CSharpParseOptions?)compilation.SyntaxTrees.FirstOrDefault()?.Options;
        var driver = Driver(options).RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics, TestContext.Current.CancellationToken);
        return (output, diagnostics, driver);
    }

    /// <summary>
    /// Runs the generator next to <paramref name="others"/> and then the analyzer, as a Consumer's build does; returns the
    /// compilation with the generated sources added, and what the generator and the analyzer report.
    /// </summary>
    public static (Compilation Output, ImmutableArray<Diagnostic> Diagnostics) RunWithAnalyzer(Compilation compilation, params IIncrementalGenerator[] others)
    {
        CSharpGeneratorDriver.Create([new EntitiesGenerator().AsSourceGenerator(), .. others.Select(other => other.AsSourceGenerator())], parseOptions: ConsumerParseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics, TestContext.Current.CancellationToken);
        return (output, diagnostics.AddRange(Analyze(output, new UnseenTypeAnalyzer())));
    }

    /// <summary>What the analyzer reports on a compilation that already has the generated sources; a crash of the analyzer is in it too.</summary>
    public static ImmutableArray<Diagnostic> Analyze(Compilation output, DiagnosticAnalyzer analyzer) =>
        output.WithAnalyzers([analyzer])
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken).GetAwaiter().GetResult();

    /// <summary>
    /// Builds the source, generated code included, as a library that a Consumer project can reference.
    /// <paramref name="references"/> are the libraries it references itself.
    /// </summary>
    public static byte[] EmitLibrary(string source, string name = "Library", params byte[][] references)
    {
        var (output, diagnostics, _) = Run(Compile(source).WithAssemblyName(name).AddReferences(references.Select(reference => MetadataReference.CreateFromImage(reference))));
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Empty(Problems(output));

        using var assembly = new MemoryStream();
        Assert.True(output.Emit(assembly, cancellationToken: TestContext.Current.CancellationToken).Success);
        return assembly.ToArray();
    }

    /// <summary>
    /// The two ways a Consumer project references a library without Entities: as a package, and as a project in an IDE,
    /// where the library's members have a location in its source. <paramref name="references"/> are what it references itself.
    /// </summary>
    public static MetadataReference[] LibraryReferences(string source, params MetadataReference[] references)
    {
        var library = Compile(source).WithAssemblyName("Library").AddReferences(references);
        Assert.Empty(Problems(library));
        using var image = new MemoryStream();
        Assert.True(library.Emit(image, cancellationToken: TestContext.Current.CancellationToken).Success);
        return [MetadataReference.CreateFromImage(image.ToArray()), library.ToMetadataReference()];
    }

    /// <summary>Compiler warnings and errors of the compilation, generated code included.</summary>
    public static IEnumerable<Diagnostic> Problems(Compilation compilation) =>
        compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(d => d.Severity >= DiagnosticSeverity.Warning);

    /// <summary>
    /// Emits the compilation, loads it, and returns what the public static method <paramref name="method"/> of
    /// <paramref name="type"/> returns. <paramref name="libraries"/> are the assemblies from <see cref="EmitLibrary"/> it references.
    /// </summary>
    public static object? Invoke(Compilation compilation, string type, string method, params byte[][] libraries)
    {
        using var assembly = new MemoryStream();
        var emit = compilation.Emit(assembly, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(emit.Success, string.Join(Environment.NewLine, emit.Diagnostics));

        assembly.Position = 0;
        var context = new AssemblyLoadContext("Consumer", isCollectible: true);
        try
        {
            foreach (var library in libraries)
            {
                context.LoadFromStream(new MemoryStream(library));
            }

            // Lets a library that looks a type up by name, as NHibernate does, find the Consumer's types.
            using var reflection = context.EnterContextualReflection();
            return context.LoadFromStream(assembly).GetType(type, throwOnError: true)!.GetMethod(method)!.Invoke(null, null);
        }
        finally
        {
            context.Unload();
        }
    }
}
