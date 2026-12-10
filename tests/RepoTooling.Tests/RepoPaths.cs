namespace RepoTooling.Tests;

internal static class RepoPaths
{
    /// <summary>The repo root: the nearest ancestor of the test binaries holding global.json.</summary>
    public static string Root { get; } = Find();

    private static string Find()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "global.json")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Repo root (global.json) not found above " + AppContext.BaseDirectory);
    }
}
