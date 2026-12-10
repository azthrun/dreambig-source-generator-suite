using RepoTooling.AffectedProducts;

namespace RepoTooling.Tests;

public sealed class AffectedProductsResolverTests
{
    private const string Foo = "DreamBig.Foo";
    private const string FooBar = "DreamBig.Foo.Bar";
    private static readonly string[] Products = [FooBar, Foo];

    [Fact]
    public void No_changed_paths_affect_nothing() =>
        AssertNone([]);

    [Theory]
    [InlineData("docs/adr/0008-new.md")]
    [InlineData("docs/agent-logs/2026-12-10/1426-pr-ci.md")]
    [InlineData("docs/agents/domain.md")]
    [InlineData("docs/anything/else.png")]
    [InlineData("GLOSSARY.md")]
    [InlineData("README.md")]
    [InlineData("CLAUDE.md")]
    [InlineData("CODING_STANDARDS.md")]
    public void Docs_glossary_ADRs_agent_logs_and_root_markdown_affect_nothing(string path) =>
        AssertNone([path]);

    [Theory]
    [InlineData("src/DreamBig.Foo/ExampleAttribute.cs")]
    [InlineData("src/DreamBig.Foo/DreamBig.Foo.csproj")]
    [InlineData("src/DreamBig.Foo/README.md")]
    [InlineData("src/DreamBig.Foo/releases/v1.0.0.md")]
    [InlineData("src/DreamBig.Foo/diagnostics/DBFOO001.md")]
    [InlineData("src/DreamBig.Foo.Generator/FooGenerator.cs")]
    [InlineData("tests/DreamBig.Foo.Tests/FooGeneratorTests.cs")]
    [InlineData("tests/DreamBig.Foo.Tests/Snapshots/X.verified.cs")]
    [InlineData("samples/DreamBig.Foo.Sample/Program.cs")]
    public void A_path_in_a_Product_folder_affects_only_that_Product(string path) =>
        AssertSome([path], Foo);

    [Fact]
    public void Dotted_Product_names_are_told_apart_from_role_folders()
    {
        AssertSome(["src/DreamBig.Foo.Bar/X.cs"], FooBar);
        AssertSome(["src/DreamBig.Foo.Bar.Generator/X.cs", "tests/DreamBig.Foo.Bar.Tests/X.cs"], FooBar);
    }

    [Fact]
    public void Several_Products_are_listed_once_each_in_order()
    {
        var result = Resolve(["tests/DreamBig.Foo.Tests/A.cs", "src/DreamBig.Foo.Bar/X.cs", "src/DreamBig.Foo/B.cs", "docs/x.md"]);
        Assert.Equal(AffectedScope.Some, result.Scope);
        Assert.Equal([Foo, FooBar], result.Products);
        Assert.False(result.RepoTooling);
    }

    [Theory]
    [InlineData("src/Shared/IsExternalInit.cs")]
    [InlineData("build/Generator.props")]
    [InlineData("Directory.Build.props")]
    [InlineData("Directory.Packages.props")]
    [InlineData("global.json")]
    [InlineData("nuget.config")]
    [InlineData(".editorconfig")]
    [InlineData(".gitattributes")]
    [InlineData("DreamBig.SourceGeneratorSuite.slnx")]
    [InlineData(".githooks/commit-msg")]
    [InlineData(".githooks/README.md")]
    [InlineData(".github/workflows/pr.yml")]
    [InlineData(".github/dependabot.yml")]
    [InlineData("tools/check-commit-msg.cs")]
    [InlineData("tools/RepoTooling/NewProduct/ProductTemplate.cs")]
    [InlineData("tests/RepoTooling.Tests/RepoPaths.cs")]
    [InlineData("LICENSE")]
    public void Shared_code_build_config_hooks_workflows_and_tooling_affect_every_Product(string path) =>
        AssertAll([path]);

    [Theory]
    [InlineData("src/README.md")]
    [InlineData("src/DreamBig.Gone/X.cs")]
    [InlineData("src/DreamBig.Foo.Tests/X.cs")]
    [InlineData("src/DreamBig.Foo.Sample/X.cs")]
    [InlineData("tests/DreamBig.Foo/X.cs")]
    [InlineData("tests/DreamBig.Foo.Generator/X.cs")]
    [InlineData("samples/DreamBig.Foo/X.cs")]
    [InlineData("samples/Other/X.cs")]
    [InlineData("src/DreamBig.Foo")]
    [InlineData("unknown/x.txt")]
    [InlineData("docs")]
    [InlineData("Docs/x.md")]
    [InlineData("readme.txt")]
    public void A_path_no_rule_places_affects_every_Product(string path) =>
        AssertAll([path]);

    [Fact]
    public void One_shared_path_widens_Product_changes_to_every_Product() =>
        AssertAll(["src/DreamBig.Foo/X.cs", "docs/x.md", "global.json"]);

    [Fact]
    public void Every_Product_with_none_in_the_repo_is_an_empty_list_that_still_runs_repo_tooling()
    {
        var result = AffectedProductsResolver.Resolve(["global.json"], []);
        Assert.Equal(AffectedScope.All, result.Scope);
        Assert.Empty(result.Products);
        Assert.True(result.RepoTooling);
    }

    private static AffectedProductsResult Resolve(string[] paths) =>
        AffectedProductsResolver.Resolve(paths, Products);

    private static void AssertNone(string[] paths)
    {
        var result = Resolve(paths);
        Assert.Equal(AffectedScope.None, result.Scope);
        Assert.Empty(result.Products);
        Assert.False(result.RepoTooling);
    }

    private static void AssertSome(string[] paths, params string[] expected)
    {
        var result = Resolve(paths);
        Assert.Equal(AffectedScope.Some, result.Scope);
        Assert.Equal(expected, result.Products);
        Assert.False(result.RepoTooling);
    }

    private static void AssertAll(string[] paths)
    {
        var result = Resolve(paths);
        Assert.Equal(AffectedScope.All, result.Scope);
        Assert.Equal([Foo, FooBar], result.Products);
        Assert.True(result.RepoTooling);
    }
}
