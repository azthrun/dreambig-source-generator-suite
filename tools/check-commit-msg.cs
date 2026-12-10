#!/usr/bin/env dotnet
// Checks a commit message against the repo's commit conventions (ADR 0007). Run from inside the repo:
//   dotnet run tools/check-commit-msg.cs -- <message-file>   the commit being made: files staged in the index (commit-msg hook)
//   dotnet run tools/check-commit-msg.cs -- --commit <rev>   an existing commit: its message and the files it changed
// Merge commits pass without a check.
#:project RepoTooling/RepoTooling.csproj
#:property PublishAot=false

using System.Diagnostics;
using RepoTooling.CommitMessage;
using RepoTooling.NewProduct;

const string Usage = "Usage: dotnet run tools/check-commit-msg.cs -- <message-file> | --commit <rev>";

string message;
IReadOnlyCollection<string> files;
char? commentChar;
switch (args)
{
    case ["-h" or "--help"]:
        Console.WriteLine(Usage);
        return 0;
    case ["--commit", var rev]:
        if (TryGit("rev-parse", "-q", "--verify", rev + "^{commit}") is null)
        {
            Console.Error.WriteLine($"Unknown revision '{rev}'.");
            return 2;
        }

        // The commit itself, then its parents: more than one parent makes it a merge.
        if (Git("rev-list", "--parents", "-n", "1", rev, "--").Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > 2)
        {
            return 0;
        }

        message = Git("log", "-1", "--format=%B", rev, "--");
        files = CommitFiles(rev);
        commentChar = null;
        break;
    case [var messageFile] when !messageFile.StartsWith('-'):
        // MERGE_HEAD exists while `git merge` or `git commit` concludes a merge.
        if (TryGit("rev-parse", "-q", "--verify", "MERGE_HEAD") is not null)
        {
            return 0;
        }

        message = File.ReadAllText(messageFile);
        // In the commit-msg hook GIT_INDEX_FILE names the index being committed, so this also covers `commit -a` and `commit <paths>`.
        files = Paths(Git("diff", "--cached", "--name-only", "--diff-filter=d", "-z"));
        if (TryGit("rev-parse", "-q", "--verify", "HEAD") is not null && TryGit("diff", "--cached", "--quiet") is not null)
        {
            // No staged change at all (deletions included) against HEAD means an amend that only rewords (incl. a
            // `rebase -i` reword), so the commit's files are HEAD's own. An `--allow-empty` commit lands here too.
            files = CommitFiles("HEAD");
        }

        commentChar = TryGit("config", "core.commentChar")?.TrimEnd('\n', '\r') is [var c] ? c : '#';
        break;
    default:
        Console.Error.WriteLine(Usage);
        return 2;
}

var root = Git("rev-parse", "--show-toplevel").Trim();
var errors = CommitMessageChecker.Check(message, files, ExistingProducts.Discover(root).ShortCodes, commentChar);
if (errors.Count == 0)
{
    return 0;
}

Console.Error.WriteLine("Commit message rejected (see CLAUDE.md, Commits):");
foreach (var error in errors)
{
    Console.Error.WriteLine("  - " + error);
}

return 1;

// --root lists a root commit's files.
static IReadOnlyCollection<string> CommitFiles(string rev) =>
    Paths(Git("diff-tree", "--no-commit-id", "--name-only", "-r", "--root", "--diff-filter=d", "-z", rev, "--"));

static IReadOnlyCollection<string> Paths(string nulSeparated) =>
    nulSeparated.Split('\0', StringSplitOptions.RemoveEmptyEntries);

static string Git(params string[] arguments) =>
    TryGit(arguments) ?? throw new InvalidOperationException($"`git {string.Join(' ', arguments)}` failed.");

// Git's output, or null when it exits non-zero (e.g. an unset config key or a ref that doesn't exist).
static string? TryGit(params string[] arguments)
{
    var start = new ProcessStartInfo("git") { RedirectStandardOutput = true };
    foreach (var argument in arguments)
    {
        start.ArgumentList.Add(argument);
    }

    using var process = Process.Start(start)!;
    var output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    return process.ExitCode == 0 ? output : null;
}
