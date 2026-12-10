namespace RepoTooling.Tests;

[Collection(NewProductToolGroup.Name)]
public sealed class NewProductCliTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("dreambig-new-product-cli-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Invalid_input_fails_without_prompting_and_writes_nothing()
    {
        var ct = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(Path.Combine(_root, "Repo.slnx"), "<Solution>\n</Solution>\n", ct);

        var result = await ProcessRunner.RunAsync(
            RepoPaths.Root,
            "dotnet",
            ["run", "--file", Path.Combine(RepoPaths.Root, "tools/new-product.cs"), "--", "--root", _root, "--name", "Foo", "--code", "foo"],
            ct);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("must start with 'DreamBig.'", result.Output, StringComparison.Ordinal);
        Assert.Contains("2-6 uppercase letters", result.Output, StringComparison.Ordinal);
        Assert.Equal([Path.Combine(_root, "Repo.slnx")], Directory.GetFileSystemEntries(_root));
    }

    [Fact]
    public async Task Missing_arguments_print_usage()
    {
        var result = await ProcessRunner.RunAsync(
            RepoPaths.Root,
            "dotnet",
            ["run", "--file", Path.Combine(RepoPaths.Root, "tools/new-product.cs"), "--", "--root", _root],
            TestContext.Current.CancellationToken);

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Usage:", result.Output, StringComparison.Ordinal);
    }
}
