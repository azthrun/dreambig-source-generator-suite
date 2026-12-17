using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DreamBig.Entities.Tests;

/// <summary>Packs the Product and runs what the compiler finds in the package.</summary>
public sealed class PackageTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("dreambig-entities-package-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>The compiler loads the generator and the analyzer from the package's one assembly, and the analyzer reads what that generator left.</summary>
    [Fact]
    public async Task The_package_brings_the_generator_and_the_analyzer()
    {
        var ct = TestContext.Current.CancellationToken;
        await PackAsync(ct);
        var package = Assert.Single(Directory.GetFiles(_folder, "*.nupkg"));
        await ZipFile.ExtractToDirectoryAsync(package, Path.Combine(_folder, "package"), ct);

        var loader = new PackageLoader();
        try
        {
            var references = Directory.GetFiles(Path.Combine(_folder, "package", "analyzers", "dotnet", "cs"), "*.dll")
                .Select(path => new AnalyzerFileReference(path, loader))
                .ToList();
            var generators = references.SelectMany(reference => reference.GetGenerators(LanguageNames.CSharp)).ToList();
            var analyzer = Assert.Single(references.SelectMany(reference => reference.GetAnalyzers(LanguageNames.CSharp)));
            Assert.Single(generators);

            var compilation = GeneratorHarness.Compile("#pragma warning disable CS1591\nusing DreamBig.Entities;\n[Entity] public partial class Dog { public Gen? Id { get; set; } }");
            CSharpGeneratorDriver.Create([.. generators, new GenGenerator().AsSourceGenerator()], parseOptions: GeneratorHarness.ConsumerParseOptions)
                .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics, ct);

            Assert.Empty(diagnostics);
            Assert.Equal("DBENT009", Assert.Single(GeneratorHarness.Analyze(output, analyzer)).Id);
        }
        finally
        {
            loader.Unload();
        }
    }

    /// <summary>Packs what this test run was built with, so that it neither builds again nor tests another configuration.</summary>
    private async Task PackAsync(CancellationToken cancellationToken)
    {
        var configuration = typeof(PackageTests).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration;
        var start = new ProcessStartInfo("dotnet", ["pack", "src/DreamBig.Entities/DreamBig.Entities.csproj", "--no-build", "--configuration", configuration, "--output", _folder])
        {
            WorkingDirectory = RepoRoot(),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        // The test host's own MSBuild settings would reach the child.
        foreach (var key in start.Environment.Keys.Where(key => key.StartsWith("MSBUILD", StringComparison.OrdinalIgnoreCase) || key.StartsWith("TESTINGPLATFORM", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            start.Environment.Remove(key);
        }

        using var process = Process.Start(start)!;
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var error = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            Assert.True(process.ExitCode == 0, await output + await error);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
    }

    private static string RepoRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "global.json")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("Repo root (global.json) not found.");
        }

        return folder.FullName;
    }

    private sealed class GenGenerator : IIncrementalGenerator
    {
        public void Initialize(IncrementalGeneratorInitializationContext context) =>
            context.RegisterSourceOutput(context.CompilationProvider, static (output, _) => output.AddSource("Gen.g.cs", "#pragma warning disable CS1591\npublic class Gen;"));
    }

    /// <summary>Loads the package's assemblies apart from those the tests reference, with the compiler's own Roslyn.</summary>
    private sealed class PackageLoader : IAnalyzerAssemblyLoader
    {
        private readonly AssemblyLoadContext _context = new("Package", isCollectible: true);

        public void AddDependencyLocation(string fullPath)
        {
        }

        // From a stream, so that the file is not locked when the folder is deleted.
        public Assembly LoadFromPath(string fullPath)
        {
            using var file = File.OpenRead(fullPath);
            return _context.LoadFromStream(file);
        }

        public void Unload() => _context.Unload();
    }
}
