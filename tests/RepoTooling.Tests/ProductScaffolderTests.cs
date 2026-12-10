using RepoTooling.NewProduct;

namespace RepoTooling.Tests;

public sealed class ProductScaffolderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("dreambig-scaffolder-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Creates_attributes_generator_and_tests_projects()
    {
        var result = ProductScaffolder.Create(_root, new ProductRequest("DreamBig.Foo", "FOO", IncludeSample: false));

        Assert.True(result.Succeeded);
        Assert.Equal(
            ["src/DreamBig.Foo.Generator/DreamBig.Foo.Generator.csproj", "src/DreamBig.Foo/DreamBig.Foo.csproj", "tests/DreamBig.Foo.Tests/DreamBig.Foo.Tests.csproj"],
            result.ProjectPaths);
        Assert.All(result.ProjectPaths, p => Assert.True(File.Exists(Path.Combine(_root, p)), p));
        Assert.False(Directory.Exists(Path.Combine(_root, "samples")));
    }

    [Fact]
    public void Creates_the_sample_project_when_asked()
    {
        var result = ProductScaffolder.Create(_root, new ProductRequest("DreamBig.Foo", "FOO", IncludeSample: true));

        Assert.Contains("samples/DreamBig.Foo.Sample/DreamBig.Foo.Sample.csproj", result.ProjectPaths);
        Assert.True(File.Exists(Path.Combine(_root, "samples/DreamBig.Foo.Sample/DreamBig.Foo.Sample.csproj")));
    }

    [Fact]
    public void Created_Product_is_discovered_with_its_short_code()
    {
        ProductScaffolder.Create(_root, new ProductRequest("DreamBig.Foo", "FOO", IncludeSample: false));

        var existing = ExistingProducts.Discover(_root);

        Assert.Equal(["DreamBig.Foo"], existing.Names);
        Assert.Equal(["FOO"], existing.ShortCodes);
    }

    [Fact]
    public void Rejects_a_name_or_short_code_already_in_the_repo()
    {
        ProductScaffolder.Create(_root, new ProductRequest("DreamBig.Foo", "FOO", IncludeSample: false));

        var sameName = ProductScaffolder.Create(_root, new ProductRequest("DreamBig.Foo", "BAR", IncludeSample: false));
        var sameCode = ProductScaffolder.Create(_root, new ProductRequest("DreamBig.Bar", "FOO", IncludeSample: false));

        Assert.Contains(sameName.Errors, e => e.Contains("already exists", StringComparison.Ordinal));
        Assert.Contains(sameCode.Errors, e => e.Contains("already used", StringComparison.Ordinal));
        Assert.False(Directory.Exists(Path.Combine(_root, "src/DreamBig.Bar")));
    }

    [Fact]
    public void Writes_nothing_when_a_target_folder_exists()
    {
        Directory.CreateDirectory(Path.Combine(_root, "tests/DreamBig.Foo.Tests"));

        var result = ProductScaffolder.Create(_root, new ProductRequest("DreamBig.Foo", "FOO", IncludeSample: false));

        var error = Assert.Single(result.Errors);
        Assert.Contains("tests/DreamBig.Foo.Tests", error, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(_root, "src")));
    }

    [Fact]
    public void Writes_nothing_for_an_invalid_request()
    {
        var result = ProductScaffolder.Create(_root, new ProductRequest("Foo", "FOO", IncludeSample: false));

        Assert.False(result.Succeeded);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_root));
    }

    [Fact]
    public void Creates_the_Product_readme_and_an_empty_releases_folder()
    {
        ProductScaffolder.Create(_root, new ProductRequest("DreamBig.Foo", "FOO", IncludeSample: false));

        Assert.Contains("# DreamBig.Foo", File.ReadAllText(Path.Combine(_root, "src/DreamBig.Foo/README.md")), StringComparison.Ordinal);
        var releases = Path.Combine(_root, "src/DreamBig.Foo/releases");
        Assert.Equal([".gitkeep"], Directory.EnumerateFiles(releases).Select(Path.GetFileName));
    }
}
