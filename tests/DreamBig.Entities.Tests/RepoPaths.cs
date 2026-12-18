namespace DreamBig.Entities.Tests;

internal static class RepoPaths
{
    /// <summary>The repo root: the nearest folder above the test binaries that has global.json.</summary>
    public static string Root { get; } = Find();

    private static string Find()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "global.json")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("Repo root (global.json) not found.");
        }

        return folder.FullName;
    }
}
