namespace RepoTooling.Release;

/// <summary>What the release workflow builds, tests, packs, and publishes for one release tag. Paths are relative to the repo root.</summary>
public sealed record ReleasePlan(
    ReleaseTag Tag,
    string ReleaseNotesPath,
    string PackProject,
    string TestsProject,
    IReadOnlyList<string> BuildProjects)
{
    /// <summary>The plan as <c>key=value</c> lines for <c>$GITHUB_OUTPUT</c>. No value contains a newline or space (Product naming rules).</summary>
    public IReadOnlyList<string> ToGitHubOutputs() =>
    [
        $"tag={Tag.Name}",
        $"product={Tag.Product}",
        $"version={Tag.Version}",
        $"prerelease={(Tag.IsPrerelease ? "true" : "false")}",
        $"release-notes={ReleaseNotesPath}",
        $"pack-project={PackProject}",
        $"tests-project={TestsProject}",
        $"build-projects={string.Join(' ', BuildProjects)}",
    ];
}

/// <summary>The result of <see cref="ReleaseGate.Check"/>: a plan when the tag may be released, otherwise every reason it may not.</summary>
public sealed record ReleaseGateResult(ReleasePlan? Plan, IReadOnlyList<string> Errors)
{
    /// <summary>Whether the tag may be released.</summary>
    public bool Passed => Plan is not null;
}

/// <summary>
/// The release-notes gate: decides whether a pushed tag may be released. Pure: the repo is read through a delegate.
/// </summary>
public static class ReleaseGate
{
    /// <summary>
    /// Checks that <paramref name="tag"/> is a release tag of an existing Product with a tests project, and that the
    /// version has non-empty Release notes at <c>src/&lt;Product&gt;/releases/v&lt;version&gt;.md</c>, prereleases included.
    /// </summary>
    /// <param name="tag">The tag name, e.g. <c>DreamBig.Foo/v1.2.0</c> (not <c>refs/tags/...</c>).</param>
    /// <param name="readRepoFile">Reads a file by repo-relative path with '/' separators; null when it does not exist.</param>
    public static ReleaseGateResult Check(string tag, Func<string, string?> readRepoFile)
    {
        ArgumentNullException.ThrowIfNull(tag);
        ArgumentNullException.ThrowIfNull(readRepoFile);

        var parsed = ReleaseTag.Parse(tag, out var tagError);
        if (parsed is null)
        {
            return new ReleaseGateResult(null, [tagError!]);
        }

        var p = parsed.Product;
        var packProject = $"src/{p}/{p}.csproj";
        if (readRepoFile(packProject) is null)
        {
            return new ReleaseGateResult(null, [$"Tag '{tag}' names Product '{p}', but {packProject} does not exist at the tagged commit."]);
        }

        var errors = new List<string>();
        var testsProject = $"tests/{p}.Tests/{p}.Tests.csproj";
        if (readRepoFile(testsProject) is null)
        {
            errors.Add($"Product '{p}' has no tests project at {testsProject}; a release must be tested.");
        }

        var notesPath = $"src/{p}/releases/v{parsed.Version}.md";
        var notes = readRepoFile(notesPath);
        if (notes is null)
        {
            errors.Add($"Release notes for {p} {parsed.Version} are missing: add {notesPath}; a release tag must point at a commit that has them (see docs/releasing.md).");
        }
        else if (string.IsNullOrWhiteSpace(notes))
        {
            errors.Add($"Release notes {notesPath} are empty.");
        }

        if (errors.Count > 0)
        {
            return new ReleaseGateResult(null, errors);
        }

        // The tests project builds the attributes library and the generator; the sample, when the Product has one, is built too.
        List<string> build = [testsProject];
        var sample = $"samples/{p}.Sample/{p}.Sample.csproj";
        if (readRepoFile(sample) is not null)
        {
            build.Add(sample);
        }

        return new ReleaseGateResult(new ReleasePlan(parsed, notesPath, packProject, testsProject, build), []);
    }
}
