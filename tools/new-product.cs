#!/usr/bin/env dotnet
// Scaffolds a new Product. Non-interactive; run from anywhere inside the repo:
//   dotnet run tools/new-product.cs -- --name DreamBig.Foo --code FOO [--sample] [--root <repo root>]
#:project RepoTooling/RepoTooling.csproj
#:property PublishAot=false

using System.Diagnostics;
using RepoTooling.NewProduct;

const string Usage = "Usage: dotnet run tools/new-product.cs -- --name DreamBig.<Name> --code <SHORTCODE> [--sample] [--root <repo root>]";

string? name = null, code = null, root = null;
var sample = false;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--name" when i + 1 < args.Length: name = args[++i]; break;
        case "--code" when i + 1 < args.Length: code = args[++i]; break;
        case "--root" when i + 1 < args.Length: root = args[++i]; break;
        case "--sample": sample = true; break;
        case "-h" or "--help": Console.WriteLine(Usage); return 0;
        default: Console.Error.WriteLine($"Unknown or incomplete argument '{args[i]}'.\n{Usage}"); return 2;
    }
}

if (name is null || code is null)
{
    Console.Error.WriteLine($"--name and --code are required.\n{Usage}");
    return 2;
}

root = Path.GetFullPath(root ?? FindRepoRoot(Directory.GetCurrentDirectory()) ?? ".");
var solutions = Directory.GetFiles(root, "*.slnx");
if (solutions.Length != 1)
{
    Console.Error.WriteLine($"Expected exactly one .slnx at the repo root '{root}'.");
    return 1;
}

var solution = solutions[0];

var result = ProductScaffolder.Create(root, new ProductRequest(name, code, sample));
if (!result.Succeeded)
{
    foreach (var error in result.Errors)
    {
        Console.Error.WriteLine(error);
    }

    return 1;
}

var add = new ProcessStartInfo("dotnet") { WorkingDirectory = root };
// Absolute paths on the same root as the solution, so a symlinked root (e.g. macOS /var) yields correct relative paths.
foreach (var arg in new[] { "sln", solution, "add" }.Concat(result.ProjectPaths.Select(p => Path.Combine(root, p))))
{
    add.ArgumentList.Add(arg);
}

using (var process = Process.Start(add)!)
{
    process.WaitForExit();
    if (process.ExitCode != 0)
    {
        Console.Error.WriteLine($"Created {name}, but adding its projects to {Path.GetFileName(solution)} failed.");
        return 1;
    }
}

Console.WriteLine($"Created {name} ({code}).");
return 0;

static string? FindRepoRoot(string start)
{
    for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
    {
        if (File.Exists(Path.Combine(dir.FullName, "global.json")) && dir.GetFiles("*.slnx").Length > 0)
        {
            return dir.FullName;
        }
    }

    return null;
}
