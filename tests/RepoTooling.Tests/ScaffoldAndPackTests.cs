using System.IO.Compression;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

namespace RepoTooling.Tests;

/// <summary>
/// Seam 1: scaffolds a Product into a temporary copy of the repo's shared build, then builds, tests, and packs it
/// and checks the package layout. Proves the shared build, Central Package Management, MinVer, the scaffolder,
/// and packaging together.
/// </summary>
[Collection(NewProductToolGroup.Name)]
public sealed class ScaffoldAndPackTests : IDisposable
{
    private const string Product = "DreamBig.ScaffoldProbe";
    private const string ShortCode = "PROBE";
    private const string Version = "1.2.3";

    /// <summary>Everything a Product inherits from the repo root. A new shared build file belongs here too.</summary>
    private static readonly string[] SharedBuildPaths =
    [
        "global.json",
        "nuget.config",
        "Directory.Build.props",
        "Directory.Build.targets",
        "Directory.Packages.props",
        ".editorconfig",
        ".gitignore",
        "build",
        "src/Shared",
    ];

    private readonly string _root = Directory.CreateTempSubdirectory("dreambig-scaffold-and-pack-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Scaffolded_Product_builds_is_formatted_tests_and_packs_into_one_correctly_shaped_package()
    {
        var ct = TestContext.Current.CancellationToken;
        CopySharedBuild();
        // An internal helper in the shared-source folder must be compiled into the generator (ADR 0006).
        await File.WriteAllTextAsync(Path.Combine(_root, "src/Shared/SharedProbe.cs"), "namespace DreamBig.Shared;\n\ninternal static class SharedProbe;\n", ct);
        await File.WriteAllTextAsync(Path.Combine(_root, "DreamBig.SourceGeneratorSuite.slnx"), "<Solution>\n</Solution>\n", ct);

        await DotnetAsync(RepoPaths.Root, ["run", "--file", Path.Combine(RepoPaths.Root, "tools/new-product.cs"), "--", "--root", _root, "--name", Product, "--code", ShortCode, "--sample"], ct);

        var solution = await File.ReadAllTextAsync(Path.Combine(_root, "DreamBig.SourceGeneratorSuite.slnx"), ct);
        Assert.Contains($"src/{Product}/{Product}.csproj", solution, StringComparison.Ordinal);
        Assert.Contains($"src/{Product}.Generator/{Product}.Generator.csproj", solution, StringComparison.Ordinal);
        Assert.Contains($"tests/{Product}.Tests/{Product}.Tests.csproj", solution, StringComparison.Ordinal);
        Assert.Contains($"samples/{Product}.Sample/{Product}.Sample.csproj", solution, StringComparison.Ordinal);

        // MinVer reads the Product's own prefixed tag (ADR 0004).
        await GitAsync(["init", "--quiet"], ct);
        await GitAsync(["add", "--all"], ct);
        await GitAsync(["-c", "user.name=scaffold-test", "-c", "user.email=scaffold-test@example.invalid", "-c", "commit.gpgsign=false", "commit", "--quiet", "--no-verify", "-m", "scaffold"], ct);
        await GitAsync(["-c", "tag.gpgSign=false", "tag", $"{Product}/v{Version}"], ct);

        // A leftover .received.cs from a failed snapshot run must not be compiled (it duplicates the .verified.cs members).
        var verified = Directory.GetFiles(Path.Combine(_root, $"tests/{Product}.Tests/Snapshots"), "*.verified.cs").Single();
        File.Copy(verified, verified.Replace(".verified.cs", ".received.cs", StringComparison.Ordinal));

        await DotnetAsync(_root, ["build", "DreamBig.SourceGeneratorSuite.slnx"], ct);
        await DotnetAsync(_root, ["format", "DreamBig.SourceGeneratorSuite.slnx", "--verify-no-changes", "--no-restore"], ct);
        await DotnetAsync(_root, ["test", "--solution", "DreamBig.SourceGeneratorSuite.slnx", "--no-build"], ct);
        await AssertReleaseTrackingIsEnforcedAsync(ct);
        var output = Path.Combine(_root, "artifacts");
        await DotnetAsync(_root, ["pack", $"src/{Product}/{Product}.csproj", "--configuration", "Release", "--output", output], ct);

        var packages = Directory.GetFiles(output, "*.nupkg");
        Assert.Equal([Path.Combine(output, $"{Product}.{Version}.nupkg")], packages);

        using var package = ZipFile.OpenRead(packages[0]);
        var entries = package.Entries.Select(e => e.FullName).ToList();

        Assert.Contains($"lib/netstandard2.0/{Product}.dll", entries);
        Assert.Contains($"analyzers/dotnet/cs/{Product}.Generator.dll", entries);
        Assert.DoesNotContain(entries, e => e.StartsWith("lib/", StringComparison.Ordinal) && e.Contains(".Generator", StringComparison.Ordinal));

        // The generator must not be a Consumer runtime dependency (ADR 0002); the scaffolded Product has none at all.
        var nuspec = XDocument.Load(package.Entries.Single(e => e.FullName.EndsWith(".nuspec", StringComparison.Ordinal)).Open());
        Assert.DoesNotContain(nuspec.Descendants(), e => e.Name.LocalName == "dependency");

        var generator = package.GetEntry($"analyzers/dotnet/cs/{Product}.Generator.dll")!;
        Assert.Equal(TypeAttributes.NotPublic, await SharedProbeVisibilityAsync(generator, ct));
    }

    /// <summary>A diagnostic missing from the analyzer release-tracking files must break the generator's build.</summary>
    private async Task AssertReleaseTrackingIsEnforcedAsync(CancellationToken ct)
    {
        var generator = $"src/{Product}.Generator";
        var unshipped = Path.Combine(_root, generator, "AnalyzerReleases.Unshipped.md");
        var tracked = await File.ReadAllTextAsync(unshipped, ct);
        await File.WriteAllTextAsync(unshipped, "; Unshipped analyzer release\n", ct);
        try
        {
            var build = await ProcessRunner.RunAsync(_root, "dotnet", ["build", generator, "--no-restore"], ct);
            Assert.NotEqual(0, build.ExitCode);
            Assert.Contains($"RS2000: Rule 'DB{ShortCode}001'", build.Output, StringComparison.Ordinal);
        }
        finally
        {
            await File.WriteAllTextAsync(unshipped, tracked, ct);
        }
    }

    private void CopySharedBuild()
    {
        foreach (var relative in SharedBuildPaths)
        {
            var source = Path.Combine(RepoPaths.Root, relative);
            var target = Path.Combine(_root, relative);
            if (File.Exists(source))
            {
                File.Copy(source, target);
                continue;
            }

            Assert.True(Directory.Exists(source), $"Shared build path '{relative}' is missing from the repo.");
            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var destination = Path.Combine(target, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(file, destination);
            }
        }
    }

    private static async Task<TypeAttributes?> SharedProbeVisibilityAsync(ZipArchiveEntry assembly, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await using (var stream = assembly.Open())
        {
            await stream.CopyToAsync(buffer, ct);
        }

        buffer.Position = 0;
        using var pe = new PEReader(buffer);
        var metadata = pe.GetMetadataReader();
        foreach (var handle in metadata.TypeDefinitions)
        {
            var type = metadata.GetTypeDefinition(handle);
            if (metadata.GetString(type.Name) == "SharedProbe")
            {
                return type.Attributes & TypeAttributes.VisibilityMask;
            }
        }

        return null;
    }

    private Task<string> GitAsync(IEnumerable<string> arguments, CancellationToken ct) =>
        ProcessRunner.RunOrFailAsync(_root, "git", arguments, ct);

    private static Task<string> DotnetAsync(string workingDirectory, IEnumerable<string> arguments, CancellationToken ct) =>
        ProcessRunner.RunOrFailAsync(workingDirectory, "dotnet", arguments, ct);
}
