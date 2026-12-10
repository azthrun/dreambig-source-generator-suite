#!/usr/bin/env dotnet
// Lists the Products a change affects, for CI. Run from inside the repo:
//   dotnet run --file tools/affected-products.cs -- --base <rev> --head <rev>
// Compares <head> with its merge base with <base> (`git diff <base>...<head>`), as a PR's "Files changed" does.
// Prints GitHub Actions step outputs on stdout (append them to $GITHUB_OUTPUT) and a summary on stderr:
//   scope=none|some|all
//   products=["DreamBig.Foo", ...]   JSON array: the matrix of Products to build and test
//   repo-tooling=true|false          whether the repo-tooling tests must run
#:project RepoTooling/RepoTooling.csproj
#:property PublishAot=false

using System.Diagnostics;
using System.Text.Json;
using RepoTooling.AffectedProducts;
using RepoTooling.NewProduct;

const string Usage = "Usage: dotnet run --file tools/affected-products.cs -- --base <rev> --head <rev>";

string baseRev, headRev;
switch (args)
{
    case ["-h" or "--help"]:
        Console.WriteLine(Usage);
        return 0;
    case ["--base", var b, "--head", var h]:
        (baseRev, headRev) = (b, h);
        break;
    default:
        Console.Error.WriteLine(Usage);
        return 2;
}

foreach (var rev in new[] { baseRev, headRev })
{
    if (TryGit("rev-parse", "-q", "--verify", rev + "^{commit}") is null)
    {
        Console.Error.WriteLine($"Unknown revision '{rev}'.");
        return 2;
    }
}

// --no-renames lists both sides of a rename, so moving a file out of a Product folder still affects that Product.
var changed = Git("diff", "--name-only", "--no-renames", "-z", $"{baseRev}...{headRev}", "--")
    .Split('\0', StringSplitOptions.RemoveEmptyEntries);
var root = Git("rev-parse", "--show-toplevel").Trim();
var result = AffectedProductsResolver.Resolve(changed, ExistingProducts.Discover(root).Names);

Console.WriteLine("scope=" + result.Scope.ToString().ToLowerInvariant());
Console.WriteLine("products=" + JsonSerializer.Serialize(result.Products));
Console.WriteLine("repo-tooling=" + (result.RepoTooling ? "true" : "false"));

Console.Error.WriteLine($"{changed.Length} changed path(s); scope {result.Scope}; Products: {(result.Products.Count == 0 ? "none" : string.Join(", ", result.Products))}; repo tooling: {(result.RepoTooling ? "yes" : "no")}.");
return 0;

static string Git(params string[] arguments) =>
    TryGit(arguments) ?? throw new InvalidOperationException($"`git {string.Join(' ', arguments)}` failed.");

// Git's output, or null when it exits non-zero.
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
