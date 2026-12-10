using RepoTooling.Release;

namespace RepoTooling.Tests;

public sealed class ReleaseGateTests
{
    private const string Product = "DreamBig.Foo";
    private const string Csproj = "src/DreamBig.Foo/DreamBig.Foo.csproj";
    private const string Tests = "tests/DreamBig.Foo.Tests/DreamBig.Foo.Tests.csproj";
    private const string Sample = "samples/DreamBig.Foo.Sample/DreamBig.Foo.Sample.csproj";

    [Theory]
    [InlineData("DreamBig.Foo/v1.2.0", "DreamBig.Foo", "1.2.0", false)]
    [InlineData("DreamBig.Foo/v0.1.0", "DreamBig.Foo", "0.1.0", false)]
    [InlineData("DreamBig.Foo/v1.2.0-beta.1", "DreamBig.Foo", "1.2.0-beta.1", true)]
    [InlineData("DreamBig.Foo/v2.0.0-rc.1.x-y", "DreamBig.Foo", "2.0.0-rc.1.x-y", true)]
    [InlineData("DreamBig.Foo.Bar2/v10.20.30", "DreamBig.Foo.Bar2", "10.20.30", false)]
    public void Release_tag_is_split_into_Product_and_version(string tag, string product, string version, bool prerelease)
    {
        var parsed = ReleaseTag.Parse(tag, out var error);
        Assert.Null(error);
        Assert.Equal(new ReleaseTag(product, version), parsed);
        Assert.Equal(prerelease, parsed!.IsPrerelease);
        Assert.Equal(tag, parsed.Name);
    }

    [Theory]
    [InlineData("v1.2.0", "not a release tag")]
    [InlineData("DreamBig.Foo-v1.2.0", "not a release tag")]
    [InlineData("refs/tags/DreamBig.Foo/v1.2.0", "not a release tag")]
    [InlineData("Other.Foo/v1.2.0", "not a release tag")]
    [InlineData("DreamBig.foo/v1.2.0", "not a valid Product name")]
    [InlineData("DreamBig.Foo.Tests/v1.2.0", "not a valid Product name")]
    [InlineData("DreamBig.Foo/x/v1.2.0", "not a valid Product name")]
    [InlineData("DreamBig.Foo/v1.2", "not a SemVer 2.0 version")]
    [InlineData("DreamBig.Foo/v01.2.0", "not a SemVer 2.0 version")]
    [InlineData("DreamBig.Foo/v1.2.0-", "not a SemVer 2.0 version")]
    [InlineData("DreamBig.Foo/v1.2.0-beta.01", "not a SemVer 2.0 version")]
    [InlineData("DreamBig.Foo/vv1.2.0", "not a SemVer 2.0 version")]
    [InlineData("DreamBig.Foo/v", "not a SemVer 2.0 version")]
    [InlineData("DreamBig.Foo/v1.2.0+build.5", "build metadata")]
    public void Malformed_tag_is_rejected(string tag, string reason)
    {
        Assert.Null(ReleaseTag.Parse(tag, out var error));
        Assert.Contains(reason, error, StringComparison.Ordinal);
    }

    [Fact]
    public void Tag_with_release_notes_passes_with_a_plan_for_that_Product_only()
    {
        var result = Check("DreamBig.Foo/v1.2.0", Repo(("src/DreamBig.Foo/releases/v1.2.0.md", "Notes.")));

        Assert.Empty(result.Errors);
        Assert.True(result.Passed);
        var plan = result.Plan!;
        Assert.Equal("src/DreamBig.Foo/releases/v1.2.0.md", plan.ReleaseNotesPath);
        Assert.Equal(Csproj, plan.PackProject);
        Assert.Equal(Tests, plan.TestsProject);
        Assert.Equal([Tests], plan.BuildProjects);
    }

    [Fact]
    public void Prerelease_needs_its_own_release_notes()
    {
        // Notes for the final version do not cover its prereleases.
        var result = Check("DreamBig.Foo/v1.2.0-beta.1", Repo(("src/DreamBig.Foo/releases/v1.2.0.md", "Notes.")));

        Assert.False(result.Passed);
        Assert.Contains("src/DreamBig.Foo/releases/v1.2.0-beta.1.md", Assert.Single(result.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Prerelease_with_release_notes_passes_as_a_prerelease()
    {
        var result = Check("DreamBig.Foo/v1.2.0-beta.1", Repo(("src/DreamBig.Foo/releases/v1.2.0-beta.1.md", "Beta.")));

        Assert.True(result.Plan!.Tag.IsPrerelease);
        Assert.Contains("prerelease=true", result.Plan.ToGitHubOutputs());
    }

    [Fact]
    public void Missing_release_notes_fail_the_gate()
    {
        var result = Check("DreamBig.Foo/v1.2.0", Repo());

        Assert.False(result.Passed);
        Assert.Null(result.Plan);
        var error = Assert.Single(result.Errors);
        Assert.Contains("Release notes for DreamBig.Foo 1.2.0 are missing", error, StringComparison.Ordinal);
        Assert.Contains("src/DreamBig.Foo/releases/v1.2.0.md", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \n\t\n")]
    public void Empty_release_notes_fail_the_gate(string notes) =>
        Assert.Contains("are empty", Assert.Single(Check("DreamBig.Foo/v1.2.0", Repo(("src/DreamBig.Foo/releases/v1.2.0.md", notes))).Errors), StringComparison.Ordinal);

    [Fact]
    public void Release_notes_of_another_Product_or_version_do_not_count()
    {
        var files = Repo(
            ("src/DreamBig.Bar/releases/v1.2.0.md", "Other Product."),
            ("src/DreamBig.Foo/releases/v1.2.1.md", "Other version."),
            ("src/DreamBig.Foo/releases/1.2.0.md", "No v prefix."));

        Assert.False(Check("DreamBig.Foo/v1.2.0", files).Passed);
    }

    [Fact]
    public void Unknown_Product_fails_without_further_checks()
    {
        var error = Assert.Single(Check("DreamBig.Nope/v1.0.0", Repo()).Errors);
        Assert.Contains("src/DreamBig.Nope/DreamBig.Nope.csproj does not exist", error, StringComparison.Ordinal);
    }

    [Fact]
    public void Product_without_tests_project_fails_and_still_reports_missing_notes()
    {
        var files = Repo();
        files.Remove(Tests);

        var result = Check("DreamBig.Foo/v1.2.0", files);

        Assert.Equal(2, result.Errors.Count);
        Assert.Contains(result.Errors, e => e.Contains("no tests project", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("are missing", StringComparison.Ordinal));
    }

    [Fact]
    public void Malformed_tag_fails_with_its_parse_error() =>
        Assert.Contains("not a release tag", Assert.Single(Check("v1.0.0", Repo()).Errors), StringComparison.Ordinal);

    [Fact]
    public void Sample_is_built_when_the_Product_has_one()
    {
        var files = Repo(("src/DreamBig.Foo/releases/v1.2.0.md", "Notes."), (Sample, "<Project />"));

        Assert.Equal([Tests, Sample], Check("DreamBig.Foo/v1.2.0", files).Plan!.BuildProjects);
    }

    [Fact]
    public void Plan_is_written_as_GitHub_step_outputs()
    {
        var files = Repo(("src/DreamBig.Foo/releases/v1.2.0.md", "Notes."), (Sample, "<Project />"));

        Assert.Equal(
            [
                "tag=DreamBig.Foo/v1.2.0",
                "product=DreamBig.Foo",
                "version=1.2.0",
                "prerelease=false",
                "release-notes=src/DreamBig.Foo/releases/v1.2.0.md",
                $"pack-project={Csproj}",
                $"tests-project={Tests}",
                $"build-projects={Tests} {Sample}",
            ],
            Check("DreamBig.Foo/v1.2.0", files).Plan!.ToGitHubOutputs());
    }

    private static ReleaseGateResult Check(string tag, Dictionary<string, string> files) =>
        ReleaseGate.Check(tag, path => files.GetValueOrDefault(path));

    /// <summary>A repo holding Product <see cref="Product"/> (attributes library and tests) plus the given files.</summary>
    private static Dictionary<string, string> Repo(params (string Path, string Content)[] extra)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Csproj] = $"<Project><!-- {Product} --></Project>",
            [Tests] = "<Project />",
        };
        foreach (var (path, content) in extra)
        {
            files[path] = content;
        }

        return files;
    }
}
