namespace RepoTooling.Tests;

/// <summary>
/// Runs the committed <c>commit-msg</c> hook in a temporary repo holding a copy of the checker, and proves it blocks
/// invalid commits, lets valid ones through, reads Product short codes from the repo, and handles amends and merges.
/// </summary>
public sealed class CommitMsgHookTests : IDisposable
{
    private const string Log = "docs/agent-logs/2026-12-10/1354-probe.md";

    /// <summary>
    /// What the hook needs from the repo: the shim, the checker and its core, and the shared build they compile with.
    /// Only the <c>commit-msg</c> hook is copied: the <c>pre-commit</c> secret scan needs gitleaks, which this test
    /// neither exercises nor requires (CI's repo-tooling job doesn't install it).
    /// </summary>
    private static readonly string[] HookPaths =
    [
        ".githooks/commit-msg",
        "tools/check-commit-msg.cs",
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

    private readonly string _root = Directory.CreateTempSubdirectory("dreambig-commit-msg-hook-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Hook_blocks_invalid_commits_and_accepts_valid_ones()
    {
        var ct = TestContext.Current.CancellationToken;
        CopyHookFiles();
        Directory.CreateDirectory(Path.Combine(_root, "src/DreamBig.Probe"));
        await File.WriteAllTextAsync(
            Path.Combine(_root, "src/DreamBig.Probe/DreamBig.Probe.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <ProductShortCode>PROBE</ProductShortCode>\n  </PropertyGroup>\n</Project>\n",
            ct);
        await GitOrFailAsync(["init", "--quiet"], ct);
        await GitOrFailAsync(["config", "core.hooksPath", ".githooks"], ct);
        await GitOrFailAsync(["add", "--all"], ct);
        await GitOrFailAsync(["commit", "--quiet", "-m", "chore(repo): import tooling"], ct);

        await WriteAsync("a.txt", "a", ct);
        await GitOrFailAsync(["add", "a.txt"], ct);
        var rejected = await GitAsync(["commit", "--quiet", "-m", "Add a"], ct);
        Assert.NotEqual(0, rejected.ExitCode);
        Assert.Contains("Conventional Commits", rejected.Output, StringComparison.Ordinal);

        var unknownScope = await GitAsync(["commit", "--quiet", "-m", "feat(NOPE): add a"], ct);
        Assert.NotEqual(0, unknownScope.ExitCode);
        Assert.Contains("known: PROBE", unknownScope.Output, StringComparison.Ordinal);

        var agentMessage = $"feat(PROBE): add a\n\nWhy a is needed.\n\nAgent-Log: {Log}\n";
        var logNotStaged = await GitAsync(["commit", "--quiet", "-m", agentMessage], ct);
        Assert.NotEqual(0, logNotStaged.ExitCode);
        Assert.Contains("added or changed in this commit", logNotStaged.Output, StringComparison.Ordinal);

        await WriteAsync(Log, "# Probe\n", ct);
        await GitOrFailAsync(["add", Log], ct);
        await GitOrFailAsync(["commit", "--quiet", "-m", agentMessage], ct);

        // A commit already made can be checked too, as CI does for every commit in a PR.
        var check = await CheckCommitAsync("HEAD", ct);
        Assert.True(check.ExitCode == 0, check.Output);

        var unknown = await CheckCommitAsync("no-such-rev", ct);
        Assert.Equal(2, unknown.ExitCode);
        Assert.Contains("Unknown revision 'no-such-rev'.", unknown.Output, StringComparison.Ordinal);

        await WriteAsync("b.txt", "b", ct);
        await GitOrFailAsync(["add", "b.txt"], ct);
        await GitOrFailAsync(["commit", "--quiet", "--no-verify", "-m", agentMessage], ct);
        var stale = await CheckCommitAsync("HEAD", ct);
        Assert.Equal(1, stale.ExitCode);
        Assert.Contains("added or changed in this commit", stale.Output, StringComparison.Ordinal);

        // `commit -a` stages the modified log through the hook's own index.
        await WriteAsync("a.txt", "a2", ct);
        await WriteAsync(Log, "# Probe\n\nMore.\n", ct);
        await GitOrFailAsync(["commit", "--quiet", "-a", "-m", agentMessage], ct);

        // A reword changes no files, so the hook checks the files of the commit being amended.
        await GitOrFailAsync(["commit", "--quiet", "--amend", "-m", $"fix(PROBE): reword a\n\nWhy, reworded.\n\nAgent-Log: {Log}\n"], ct);

        await GitOrFailAsync(["rm", "--quiet", Log], ct);
        var logDeleted = await GitAsync(["commit", "--quiet", "-m", agentMessage], ct);
        Assert.NotEqual(0, logDeleted.ExitCode);
        Assert.Contains("added or changed in this commit", logDeleted.Output, StringComparison.Ordinal);
        await GitOrFailAsync(["reset", "--quiet", "--hard", "HEAD"], ct);

        // With `-m` git keeps comment-char lines, so a `#6 ...` line is body (no template comment in the message).
        await WriteAsync(Log, "# Probe\n\nIssue 6.\n", ct);
        await GitOrFailAsync(["add", Log], ct);
        await GitOrFailAsync(["commit", "--quiet", "-m", $"fix(PROBE): close 6\n\n#6 fixed here\n\nAgent-Log: {Log}\n"], ct);

        // A merge commit passes whatever its message, in the hook and in `--commit` mode.
        await GitOrFailAsync(["checkout", "--quiet", "-b", "side"], ct);
        await WriteAsync("c.txt", "c", ct);
        await GitOrFailAsync(["add", "c.txt"], ct);
        await GitOrFailAsync(["commit", "--quiet", "-m", "feat(repo): add c"], ct);
        await GitOrFailAsync(["checkout", "--quiet", "-"], ct);
        await WriteAsync("d.txt", "d", ct);
        await GitOrFailAsync(["add", "d.txt"], ct);
        await GitOrFailAsync(["commit", "--quiet", "-m", "feat(repo): add d"], ct);
        await GitOrFailAsync(["merge", "--quiet", "--no-ff", "-m", "whatever not conventional", "side"], ct);
        var merge = await CheckCommitAsync("HEAD", ct);
        Assert.True(merge.ExitCode == 0, merge.Output);

        // A merge-like message on an ordinary commit gets no exemption.
        await WriteAsync("e.txt", "e", ct);
        await GitOrFailAsync(["add", "e.txt"], ct);
        await GitOrFailAsync(["commit", "--quiet", "--no-verify", "-m", "Merge branch 'x'"], ct);
        var fakeMerge = await CheckCommitAsync("HEAD", ct);
        Assert.Equal(1, fakeMerge.ExitCode);
        Assert.Contains("Conventional Commits", fakeMerge.Output, StringComparison.Ordinal);
    }

    private Task<ProcessResult> CheckCommitAsync(string rev, CancellationToken ct) =>
        ProcessRunner.RunAsync(_root, "dotnet", ["run", "--file", "tools/check-commit-msg.cs", "--", "--commit", rev], ct);

    private void CopyHookFiles()
    {
        foreach (var relative in HookPaths)
        {
            var source = Path.Combine(RepoPaths.Root, relative);
            var target = Path.Combine(_root, relative);
            if (File.Exists(source))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(source, target);
                continue;
            }

            Assert.True(Directory.Exists(source), $"Hook path '{relative}' is missing from the repo.");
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

        // File.Copy keeps the mode on Unix, but make sure the shim is executable whatever the checkout did.
        if (!OperatingSystem.IsWindows())
        {
            var hook = Path.Combine(_root, ".githooks/commit-msg");
            File.SetUnixFileMode(hook, File.GetUnixFileMode(hook) | UnixFileMode.UserExecute);
        }
    }

    private async Task WriteAsync(string relative, string content, CancellationToken ct)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, content, ct);
    }

    private Task<ProcessResult> GitAsync(IEnumerable<string> arguments, CancellationToken ct) =>
        ProcessRunner.RunAsync(_root, "git", Identity.Concat(arguments), ct);

    private Task<string> GitOrFailAsync(IEnumerable<string> arguments, CancellationToken ct) =>
        ProcessRunner.RunOrFailAsync(_root, "git", Identity.Concat(arguments), ct);

    private static readonly string[] Identity =
        ["-c", "user.name=hook-test", "-c", "user.email=hook-test@example.invalid", "-c", "commit.gpgsign=false"];
}
