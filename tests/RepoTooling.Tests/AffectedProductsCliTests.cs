namespace RepoTooling.Tests;

/// <summary>
/// Runs <c>tools/affected-products.cs</c> in a temporary repo holding a copy of the tool and proves it reads the
/// changed paths from git (merge-base diff, both sides of a rename) and the Products from the repo.
/// </summary>
public sealed class AffectedProductsCliTests : IDisposable
{
    /// <summary>What the tool needs from the repo: itself, its core, and the shared build they compile with.</summary>
    private static readonly string[] ToolPaths =
    [
        "tools/affected-products.cs",
        "tools/RepoTooling",
        "global.json",
        "nuget.config",
        "Directory.Build.props",
        "Directory.Build.targets",
        "Directory.Packages.props",
        ".editorconfig",
        ".gitignore",
        "build",
    ];

    private readonly string _root = Directory.CreateTempSubdirectory("dreambig-affected-products-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Tool_prints_the_affected_Products_as_step_outputs()
    {
        var ct = TestContext.Current.CancellationToken;
        CopyToolFiles();
        await AddProductAsync("DreamBig.Alpha", ct);
        await AddProductAsync("DreamBig.Beta", ct);
        await GitOrFailAsync(["init", "--quiet", "--initial-branch", "main"], ct);
        await GitOrFailAsync(["add", "--all"], ct);
        await CommitAsync("base", ct);

        // A docs-only change affects nothing.
        await GitOrFailAsync(["checkout", "--quiet", "-b", "docs"], ct);
        await WriteAsync("docs/note.md", "note", ct);
        await WriteAsync("GLOSSARY.md", "glossary", ct);
        await CommitAsync("docs", ct);
        await AssertOutputAsync("main", "docs", "none", "[]", "false", ct);

        // A Product change affects that Product only, even after main moved on with a shared change (merge-base diff).
        await GitOrFailAsync(["checkout", "--quiet", "-b", "alpha", "main"], ct);
        await WriteAsync("tests/DreamBig.Alpha.Tests/A.cs", "// a", ct);
        await CommitAsync("alpha", ct);
        await GitOrFailAsync(["checkout", "--quiet", "main"], ct);
        await WriteAsync("build/Extra.props", "<Project />", ct);
        await CommitAsync("shared on main", ct);
        await AssertOutputAsync("main", "alpha", "some", "[\"DreamBig.Alpha\"]", "false", ct);

        // Renaming a file out of a Product folder affects that Product as well as the destination.
        await GitOrFailAsync(["checkout", "--quiet", "-b", "move", "alpha"], ct);
        Directory.CreateDirectory(Path.Combine(_root, "src/DreamBig.Beta.Generator"));
        await GitOrFailAsync(["mv", "tests/DreamBig.Alpha.Tests/A.cs", "src/DreamBig.Beta.Generator/A.cs"], ct);
        await CommitAsync("move", ct);
        await AssertOutputAsync("alpha", "move", "some", "[\"DreamBig.Alpha\",\"DreamBig.Beta\"]", "false", ct);

        // A shared change affects every Product and the repo tooling.
        await AssertOutputAsync("alpha", "main", "all", "[\"DreamBig.Alpha\",\"DreamBig.Beta\"]", "true", ct);

        var unknown = await RunToolAsync(["--base", "no-such-rev", "--head", "main"], ct);
        Assert.Equal(2, unknown.ExitCode);
        Assert.Contains("Unknown revision 'no-such-rev'.", unknown.Output, StringComparison.Ordinal);

        var usage = await RunToolAsync(["--base", "main"], ct);
        Assert.Equal(2, usage.ExitCode);
        Assert.Contains("Usage:", usage.Output, StringComparison.Ordinal);
    }

    private async Task AssertOutputAsync(string baseRev, string headRev, string scope, string products, string repoTooling, CancellationToken ct)
    {
        var result = await RunToolAsync(["--base", baseRev, "--head", headRev], ct);
        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Contains($"scope={scope}\n", result.Output, StringComparison.Ordinal);
        Assert.Contains($"products={products}\n", result.Output, StringComparison.Ordinal);
        Assert.Contains($"repo-tooling={repoTooling}\n", result.Output, StringComparison.Ordinal);
    }

    private Task<ProcessResult> RunToolAsync(string[] arguments, CancellationToken ct) =>
        ProcessRunner.RunAsync(_root, "dotnet", ["run", "--file", "tools/affected-products.cs", "--", .. arguments], ct);

    private async Task AddProductAsync(string name, CancellationToken ct) =>
        await WriteAsync($"src/{name}/{name}.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />\n", ct);

    private async Task CommitAsync(string message, CancellationToken ct)
    {
        await GitOrFailAsync(["add", "--all"], ct);
        await GitOrFailAsync(["-c", "user.name=Probe", "-c", "user.email=probe@example.invalid", "-c", "commit.gpgsign=false", "commit", "--quiet", "--no-verify", "-m", message], ct);
    }

    private async Task WriteAsync(string relativePath, string content, CancellationToken ct)
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, content, ct);
    }

    private Task<string> GitOrFailAsync(string[] arguments, CancellationToken ct) =>
        ProcessRunner.RunOrFailAsync(_root, "git", arguments, ct);

    private void CopyToolFiles()
    {
        foreach (var relative in ToolPaths)
        {
            var source = Path.Combine(RepoPaths.Root, relative);
            var target = Path.Combine(_root, relative);
            if (File.Exists(source))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(source, target);
                continue;
            }

            Assert.True(Directory.Exists(source), $"Tool path '{relative}' is missing from the repo.");
            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var fileRelative = Path.GetRelativePath(source, file);
                if (fileRelative.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
                {
                    continue;
                }

                var fileTarget = Path.Combine(target, fileRelative);
                Directory.CreateDirectory(Path.GetDirectoryName(fileTarget)!);
                File.Copy(file, fileTarget);
            }
        }
    }
}
