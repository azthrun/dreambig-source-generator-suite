using RepoTooling.NewProduct;

namespace RepoTooling.Tests;

public sealed class ProductTemplateTests
{
    private static readonly ProductRequest Request = new("DreamBig.Foo", "FOO", IncludeSample: false);
    private static readonly IReadOnlyList<ScaffoldFile> Files = ProductTemplate.Render(Request);

    [Fact]
    public void Example_diagnostic_is_DB_code_001_with_a_help_link_to_its_scaffolded_page()
    {
        Assert.Equal("DBFOO001", ProductTemplate.ExampleDiagnosticId(Request));
        Assert.StartsWith("# DBFOO001:", Content("src/DreamBig.Foo/diagnostics/DBFOO001.md"), StringComparison.Ordinal);

        var descriptors = Content("src/DreamBig.Foo.Generator/Diagnostics.cs");
        Assert.Contains($"\"{ProductTemplate.RepositoryUrl}/blob/main/src/DreamBig.Foo/diagnostics/\"", descriptors, StringComparison.Ordinal);
        Assert.Contains("helpLinkUri: HelpLinkBase + \"DBFOO001.md\"", descriptors, StringComparison.Ordinal);
    }

    [Fact]
    public void Analyzer_release_tracking_lists_the_example_diagnostic()
    {
        Assert.Contains(Files, f => f.RelativePath == "src/DreamBig.Foo.Generator/AnalyzerReleases.Shipped.md");
        Assert.Contains("DBFOO001 | Usage | Error |", Content("src/DreamBig.Foo.Generator/AnalyzerReleases.Unshipped.md"), StringComparison.Ordinal);
    }

    [Fact]
    public void Tests_project_has_exactly_one_snapshot_in_its_Snapshots_folder()
    {
        var snapshot = Assert.Single(Files, f => f.RelativePath.Contains(".verified.", StringComparison.Ordinal));
        Assert.StartsWith("tests/DreamBig.Foo.Tests/Snapshots/", snapshot.RelativePath, StringComparison.Ordinal);
    }

    private static string Content(string relativePath) => Assert.Single(Files, f => f.RelativePath == relativePath).Content;
}
