namespace RepoTooling.Tests;

/// <summary>
/// Runs <c>tools/release-gate.cs</c> in a temporary repo holding a copy of the tool, as the release workflow does:
/// exit codes, reasons on stderr, and the release plan appended to <c>$GITHUB_OUTPUT</c>.
/// </summary>
public sealed class ReleaseGateCliTests : IDisposable
{
    /// <summary>What the tool needs from the repo: itself, its core, and the shared build they compile with.</summary>
    private static readonly string[] ToolPaths =
    [
        "tools/release-gate.cs",
        "tools/RepoTooling",
        "global.json",
        "nuget.config",
        "Directory.Build.props",
        "Directory.Build.targets",
        "Directory.Packages.props",
        ".editorconfig",
        "build",
    ];

    private readonly string _root = Directory.CreateTempSubdirectory("dreambig-release-gate-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Gate_fails_without_release_notes_and_writes_the_plan_once_they_exist()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sets GITHUB_OUTPUT through /usr/bin/env.");
        var ct = TestContext.Current.CancellationToken;
        CopyToolFiles();
        await WriteAsync("src/DreamBig.Probe/DreamBig.Probe.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />\n", ct);
        await WriteAsync("tests/DreamBig.Probe.Tests/DreamBig.Probe.Tests.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />\n", ct);
        var init = await ProcessRunner.RunAsync(_root, "git", ["init", "--quiet"], ct);
        Assert.True(init.ExitCode == 0, init.Output);
        var outputs = Path.Combine(_root, "github-output.txt");

        var missing = await GateAsync("DreamBig.Probe/v1.0.0-beta.1", outputs, ct);
        Assert.Equal(1, missing.ExitCode);
        Assert.Contains("src/DreamBig.Probe/releases/v1.0.0-beta.1.md", missing.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(outputs));

        var malformed = await GateAsync("DreamBig.Probe/1.0.0", outputs, ct);
        Assert.Equal(1, malformed.ExitCode);
        Assert.Contains("not a release tag", malformed.Output, StringComparison.Ordinal);

        var usage = await GateAsync("--nope", outputs, ct);
        Assert.Equal(2, usage.ExitCode);

        await WriteAsync("src/DreamBig.Probe/releases/v1.0.0-beta.1.md", "First beta.\n", ct);
        var passed = await GateAsync("DreamBig.Probe/v1.0.0-beta.1", outputs, ct);
        Assert.True(passed.ExitCode == 0, passed.Output);
        Assert.Contains("Release gate passed: DreamBig.Probe 1.0.0-beta.1 (prerelease)", passed.Output, StringComparison.Ordinal);

        var lines = await File.ReadAllLinesAsync(outputs, ct);
        Assert.Contains("product=DreamBig.Probe", lines);
        Assert.Contains("version=1.0.0-beta.1", lines);
        Assert.Contains("prerelease=true", lines);
        Assert.Contains("release-notes=src/DreamBig.Probe/releases/v1.0.0-beta.1.md", lines);
        Assert.Contains("build-projects=tests/DreamBig.Probe.Tests/DreamBig.Probe.Tests.csproj", lines);
    }

    private Task<ProcessResult> GateAsync(string tag, string outputs, CancellationToken ct) =>
        ProcessRunner.RunAsync(_root, "env", [$"GITHUB_OUTPUT={outputs}", "dotnet", "run", "--file", "tools/release-gate.cs", "--", tag], ct);

    private async Task WriteAsync(string relative, string content, CancellationToken ct)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, content, ct);
    }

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
                var path = Path.GetRelativePath(source, file);
                if (path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
                {
                    continue;
                }

                var destination = Path.Combine(target, path);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(file, destination);
            }
        }
    }
}
