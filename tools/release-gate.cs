#!/usr/bin/env dotnet
// The release-notes gate: checks that a release tag may be released from the current working tree (see docs/releasing.md).
// Run from inside the repo, on a clean checkout of the commit you are about to tag (`git status --porcelain` prints nothing);
// uncommitted or untracked notes would pass locally. The workflow runs it on the tagged commit (dry run: the chosen branch's
// commit); a dry run is the authoritative check when that branch's tip is the commit you will tag:
//   dotnet run --file tools/release-gate.cs -- DreamBig.Foo/v1.2.0
// Exit codes: 0 releasable, 1 not releasable (reasons on stderr), 2 usage error.
// When $GITHUB_OUTPUT is set (GitHub Actions), the release plan is appended to it as step outputs.
#:project RepoTooling/RepoTooling.csproj
#:property PublishAot=false

using System.Diagnostics;
using RepoTooling.Release;

const string Usage = "Usage: dotnet run tools/release-gate.cs -- DreamBig.<Product>/v<semver>";

string tag;
switch (args)
{
    case ["-h" or "--help"]:
        Console.WriteLine(Usage);
        return 0;
    case [var t] when !t.StartsWith('-'):
        tag = t;
        break;
    default:
        Console.Error.WriteLine(Usage);
        return 2;
}

var root = RepoRoot();
var result = ReleaseGate.Check(tag, relative =>
{
    var path = Path.Combine(root, relative);
    return File.Exists(path) ? File.ReadAllText(path) : null;
});

if (result.Plan is not { } plan)
{
    Console.Error.WriteLine($"Release gate failed for '{tag}':");
    foreach (var error in result.Errors)
    {
        Console.Error.WriteLine("  - " + error);
    }

    return 1;
}

Console.WriteLine($"Release gate passed: {plan.Tag.Product} {plan.Tag.Version}{(plan.Tag.IsPrerelease ? " (prerelease)" : string.Empty)}, release notes {plan.ReleaseNotesPath}.");
if (Environment.GetEnvironmentVariable("GITHUB_OUTPUT") is { Length: > 0 } outputFile)
{
    File.AppendAllLines(outputFile, plan.ToGitHubOutputs());
}

return 0;

static string RepoRoot()
{
    var start = new ProcessStartInfo("git", ["rev-parse", "--show-toplevel"]) { RedirectStandardOutput = true };
    using var process = Process.Start(start)!;
    var output = process.StandardOutput.ReadToEnd().Trim();
    process.WaitForExit();
    return process.ExitCode == 0 && output.Length > 0
        ? output
        : throw new InvalidOperationException("Run the release gate from inside the repo (`git rev-parse --show-toplevel` failed).");
}
