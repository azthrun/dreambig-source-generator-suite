namespace RepoTooling.Tests;

// Tests that run `dotnet run --file tools/new-product.cs` share its runfile build cache and must not run in parallel.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class NewProductToolGroup
{
    public const string Name = "new-product tool";
}
