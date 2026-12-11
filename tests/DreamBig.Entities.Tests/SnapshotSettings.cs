using System.Runtime.CompilerServices;

namespace DreamBig.Entities.Tests;

internal static class SnapshotSettings
{
    /// <summary>Keeps every Verify snapshot in the project's <c>Snapshots/</c> folder.</summary>
    [ModuleInitializer]
    internal static void Initialize() =>
        Verifier.DerivePathInfo((_, projectDirectory, type, method) =>
            new PathInfo(Path.Combine(projectDirectory, "Snapshots"), type.Name, method.Name));
}
