using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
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
    private const string RepositoryUrl = "https://github.com/azthrun/dreambig-source-generator-suite";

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

        // Release notes for the version being packed; the ';' and '%' guard against MSBuild escaping.
        const string ReleaseNotes = "First release; 100% placeholder.\n\n- Adds `ExampleAttribute`.";
        await File.WriteAllTextAsync(Path.Combine(_root, $"src/{Product}/releases/v{Version}.md"), ReleaseNotes + "\n", ct);

        // MinVer reads the Product's own prefixed tag (ADR 0004); SourceLink maps sources through the remote.
        await GitAsync(["init", "--quiet"], ct);
        await GitAsync(["remote", "add", "origin", RepositoryUrl + ".git"], ct);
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

        // Package quality bar: metadata, packed README and icon, embedded release notes, symbols package (#4).
        var metadata = nuspec.Root!.Elements().Single(e => e.Name.LocalName == "metadata");
        string? Meta(string name) => metadata.Elements().SingleOrDefault(e => e.Name.LocalName == name)?.Value;
        Assert.Equal("MIT", Meta("license"));
        Assert.Equal("icon.png", Meta("icon"));
        Assert.Equal("README.md", Meta("readme"));
        Assert.Equal(ReleaseNotes, Meta("releaseNotes")!.ReplaceLineEndings("\n"));
        Assert.False(string.IsNullOrWhiteSpace(Meta("authors")));
        var repository = metadata.Elements().Single(e => e.Name.LocalName == "repository");
        Assert.Equal(RepositoryUrl, repository.Attribute("url")?.Value);
        Assert.Equal((await GitAsync(["rev-parse", "HEAD"], ct)).Trim(), repository.Attribute("commit")?.Value);

        Assert.Contains("icon.png", entries);
        Assert.Equal(
            await File.ReadAllTextAsync(Path.Combine(_root, $"src/{Product}/README.md"), ct),
            await ReadTextAsync(package.GetEntry("README.md")!, ct));

        var attributes = await ReadBytesAsync(package.GetEntry($"lib/netstandard2.0/{Product}.dll")!, ct);
        using (var pe = new PEReader(new MemoryStream(attributes)))
        {
            Assert.Contains(pe.ReadDebugDirectory(), e => e.Type == DebugDirectoryEntryType.Reproducible);
        }

        var symbolsPath = Path.Combine(output, $"{Product}.{Version}.snupkg");
        Assert.True(File.Exists(symbolsPath), "The symbols package was not produced.");
        using (var symbols = ZipFile.OpenRead(symbolsPath))
        {
            // Both the attributes library and the generator ship symbols mapped to GitHub; the PDBs stay out of the .nupkg.
            var rawSources = RepositoryUrl.Replace("https://github.com/", "https://raw.githubusercontent.com/", StringComparison.Ordinal);
            foreach (var pdbPath in new[] { $"lib/netstandard2.0/{Product}.pdb", $"analyzers/dotnet/cs/{Product}.Generator.pdb" })
            {
                var pdbEntry = symbols.GetEntry(pdbPath);
                Assert.True(pdbEntry is not null, $"The symbols package has no {pdbPath}.");
                Assert.Contains(rawSources, SourceLinkJson(await ReadBytesAsync(pdbEntry, ct)), StringComparison.Ordinal);
            }
        }

        Assert.DoesNotContain(entries, e => e.EndsWith(".pdb", StringComparison.Ordinal));

        // Editing only the release notes repacks the same version with the new notes (pack is otherwise incremental).
        package.Dispose();
        const string EditedNotes = "First release, reworded.";
        await File.WriteAllTextAsync(Path.Combine(_root, $"src/{Product}/releases/v{Version}.md"), EditedNotes + "\n", ct);
        await DotnetAsync(_root, ["pack", $"src/{Product}/{Product}.csproj", "--configuration", "Release", "--output", output], ct);
        using var repacked = ZipFile.OpenRead(packages[0]);
        var repackedNuspec = XDocument.Load(repacked.Entries.Single(e => e.FullName.EndsWith(".nuspec", StringComparison.Ordinal)).Open());
        Assert.Equal(EditedNotes, repackedNuspec.Descendants().Single(e => e.Name.LocalName == "releaseNotes").Value);
    }

    [Fact]
    public async Task Package_validation_is_on_from_1_0_0_against_the_highest_earlier_stable_tag_of_the_same_major()
    {
        var ct = TestContext.Current.CancellationToken;
        CopySharedBuild();
        await File.WriteAllTextAsync(Path.Combine(_root, "DreamBig.SourceGeneratorSuite.slnx"), "<Solution>\n</Solution>\n", ct);
        await DotnetAsync(RepoPaths.Root, ["run", "--file", Path.Combine(RepoPaths.Root, "tools/new-product.cs"), "--", "--root", _root, "--name", Product, "--code", ShortCode], ct);
        await GitAsync(["init", "--quiet"], ct);
        var project = $"src/{Product}/{Product}.csproj";
        var output = Path.Combine(_root, "artifacts");

        // Baselines come from a local flat-container feed serving what this test packed, never from nuget.org.
        using var feed = new FlatContainerFeed(Product, output);
        string[] Pack() => ["pack", project, "--configuration", "Release", "--output", output, $"-p:DreamBigPackageValidationFeed={feed.Url}"];
        Task<(string Enabled, string Baseline)> Validation() => PackageValidationAsync(project, feed.Url, ct);

        // Before 1.0.0, 1.0.0 prereleases included, the API may change freely.
        await CommitAndTagAsync("0.9.0", ct);
        Assert.Equal(("false", ""), await Validation());
        await CommitAndTagAsync("1.0.0-rc.1", ct);
        Assert.Equal(("false", ""), await Validation());

        // 1.0.0 starts a new contract: validated, but neither 0.x nor its own prereleases are its baseline.
        await CommitAndTagAsync("1.0.0", ct);
        Assert.Equal(("true", ""), await Validation());
        await DotnetAsync(_root, Pack(), ct);
        Assert.Empty(feed.Requests);

        await CommitAndTagAsync("1.1.0-beta.1", ct);
        Assert.Equal(("true", "1.0.0"), await Validation());
        Assert.Equal([feed.PathOf("1.0.0")], feed.Requests);

        // Packing 1.1.0 validates against the downloaded 1.0.0; the tag being packed is never its own baseline.
        await CommitAndTagAsync("1.1.0", ct);
        await DotnetAsync(_root, Pack(), ct);
        Assert.Equal(("true", "1.0.0"), await Validation());

        // A later 1.0.1 hotfix tag: it is checked against 1.0.0, and the highest version (1.1.0), not the nearest
        // tag (1.0.1), is the baseline from then on.
        await CommitAndTagAsync("1.0.1", ct);
        Assert.Equal(("true", "1.0.0"), await Validation());

        File.Delete(Path.Combine(_root, $"src/{Product}/ExampleAttribute.cs"));
        await CommitAndTagAsync("1.2.0", ct);

        // A baseline missing from the feed is a hard error naming the URL and the override, and caches nothing.
        var missingFeed = feed.Url + "/missing";
        var missing = await ProcessRunner.RunAsync(_root, "dotnet", ["msbuild", project, "-restore", "-nologo", "-p:Configuration=Release", $"-p:DreamBigPackageValidationFeed={missingFeed}", "-t:_DreamBigPackageValidation"], ct);
        Assert.NotEqual(0, missing.ExitCode);
        Assert.Contains($"{missingFeed}{feed.PathOf("1.1.0")}", missing.Output, StringComparison.Ordinal);
        Assert.Contains("DreamBigPackageValidationFeed", missing.Output, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(_root, $"src/{Product}/obj/package-validation"), "*1.1.0*", SearchOption.AllDirectories));

        Assert.Equal(("true", "1.1.0"), await Validation());
        Assert.Equal(feed.PathOf("1.1.0"), feed.Requests[^1]);
        Assert.Contains(feed.PathOf("1.0.0"), feed.Requests);

        // Removing a public type within a major breaks the baseline.
        var breaking = await ProcessRunner.RunAsync(_root, "dotnet", Pack(), ct);
        Assert.NotEqual(0, breaking.ExitCode);
        Assert.Contains("CP0001", breaking.Output, StringComparison.Ordinal);

        // A new major may break the API: validated, but without a baseline.
        await CommitAndTagAsync("2.0.0-beta.1", ct);
        Assert.Equal(("true", ""), await Validation());

        // A shallow clone cannot find the baseline, so the lookup fails instead of silently skipping it.
        var clone = Directory.CreateTempSubdirectory("dreambig-scaffold-shallow-").FullName;
        try
        {
            await GitAsync(["clone", "--quiet", "--depth", "1", new Uri(_root).AbsoluteUri, clone], ct);
            var shallow = await ProcessRunner.RunAsync(clone, "dotnet", ["msbuild", project, "-restore", "-nologo", "-p:Configuration=Release", "-t:_DreamBigPackageValidation"], ct);
            Assert.NotEqual(0, shallow.ExitCode);
            Assert.Contains("shallow clone", shallow.Output, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(clone, recursive: true);
        }
    }

    private async Task CommitAndTagAsync(string version, CancellationToken ct)
    {
        await GitAsync(["add", "--all"], ct);
        await GitAsync(["-c", "user.name=scaffold-test", "-c", "user.email=scaffold-test@example.invalid", "-c", "commit.gpgsign=false", "commit", "--quiet", "--no-verify", "--allow-empty", "-m", version], ct);
        await GitAsync(["-c", "tag.gpgSign=false", "tag", $"{Product}/v{version}"], ct);
    }

    /// <summary>Runs the package-validation setup target and returns (EnablePackageValidation, PackageValidationBaselineVersion).</summary>
    private async Task<(string Enabled, string Baseline)> PackageValidationAsync(string project, string feed, CancellationToken ct)
    {
        var json = await DotnetAsync(_root, ["msbuild", project, "-restore", "-nologo", "-p:Configuration=Release", $"-p:DreamBigPackageValidationFeed={feed}", "-t:_DreamBigPackageValidation", "-getProperty:EnablePackageValidation", "-getProperty:PackageValidationBaselineVersion"], ct);
        var properties = System.Text.Json.JsonDocument.Parse(json[json.IndexOf('{', StringComparison.Ordinal)..]).RootElement.GetProperty("Properties");
        return (properties.GetProperty("EnablePackageValidation").GetString()!, properties.GetProperty("PackageValidationBaselineVersion").GetString()!);
    }

    /// <summary>
    /// A NuGet flat-container feed on localhost serving the packages in a folder at
    /// <c>/&lt;lowerid&gt;/&lt;version&gt;/&lt;lowerid&gt;.&lt;version&gt;.nupkg</c>; anything else is a 404. Records the paths requested.
    /// </summary>
    private sealed class FlatContainerFeed : IDisposable
    {
        private readonly HttpListener _listener;
        private readonly string _packageId;
        private readonly string _folder;
        private readonly List<string> _requests = [];
        private readonly Task _serving;

        public FlatContainerFeed(string packageId, string folder)
        {
            _packageId = packageId;
            _folder = folder;
            // A free port is picked and then bound, so another process may take it in between: retry with a new one.
            // localhost (not 127.0.0.1) needs no URL ACL on Windows.
            for (var attempt = 1; ; attempt++)
            {
                var listener = new HttpListener();
                var url = $"http://localhost:{FreePort()}";
                listener.Prefixes.Add(url + "/");
                try
                {
                    listener.Start();
                    _listener = listener;
                    Url = url;
                    break;
                }
                catch (HttpListenerException) when (attempt < 5)
                {
                    listener.Close();
                }
            }

            _serving = Task.Run(ServeAsync);
        }

        private static int FreePort()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            try
            {
                return ((IPEndPoint)probe.LocalEndpoint).Port;
            }
            finally
            {
                probe.Stop();
            }
        }

        public string Url { get; }

        public IReadOnlyList<string> Requests
        {
            get
            {
                lock (_requests)
                {
                    return [.. _requests];
                }
            }
        }

        public string PathOf(string version)
        {
            var id = _packageId.ToLowerInvariant();
            return $"/{id}/{version}/{id}.{version}.nupkg";
        }

        public void Dispose()
        {
            _listener.Stop();
            _listener.Close();
            try
            {
                _serving.Wait(TimeSpan.FromSeconds(5));
            }
            catch (AggregateException)
            {
            }
        }

        private async Task ServeAsync()
        {
            while (_listener.IsListening)
            {
                HttpListenerContext context;
                try
                {
                    context = await _listener.GetContextAsync();
                }
                catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or InvalidOperationException)
                {
                    return;
                }

                var path = context.Request.Url!.AbsolutePath;
                lock (_requests)
                {
                    _requests.Add(path);
                }

                var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
                var file = segments.Length == 3 && path == PathOf(segments[1])
                    ? Path.Combine(_folder, $"{_packageId}.{segments[1]}.nupkg")
                    : null;
                using var response = context.Response;
                if (file is null || !File.Exists(file))
                {
                    response.StatusCode = (int)HttpStatusCode.NotFound;
                    continue;
                }

                var bytes = await File.ReadAllBytesAsync(file);
                response.ContentType = "application/octet-stream";
                response.ContentLength64 = bytes.Length;
                await response.OutputStream.WriteAsync(bytes);
            }
        }
    }

    private static readonly Guid SourceLinkKind = new("CC110556-A091-4D38-9FEC-25AB9A351A6A");

    private static string SourceLinkJson(byte[] portablePdb)
    {
        using var provider = MetadataReaderProvider.FromPortablePdbStream(new MemoryStream(portablePdb));
        var pdb = provider.GetMetadataReader();
        var blob = pdb.CustomDebugInformation
            .Select(pdb.GetCustomDebugInformation)
            .Single(info => pdb.GetGuid(info.Kind) == SourceLinkKind)
            .Value;
        return System.Text.Encoding.UTF8.GetString(pdb.GetBlobBytes(blob));
    }

    private static async Task<byte[]> ReadBytesAsync(ZipArchiveEntry entry, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await using (var stream = entry.Open())
        {
            await stream.CopyToAsync(buffer, ct);
        }

        return buffer.ToArray();
    }

    private static async Task<string> ReadTextAsync(ZipArchiveEntry entry, CancellationToken ct)
    {
        using var reader = new StreamReader(entry.Open());
        return await reader.ReadToEndAsync(ct);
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
