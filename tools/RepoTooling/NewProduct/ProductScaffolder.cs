namespace RepoTooling.NewProduct;

/// <summary>Outcome of scaffolding: the created project paths, or why nothing was created.</summary>
public sealed record ScaffoldResult(IReadOnlyList<string> Errors, IReadOnlyList<string> ProjectPaths)
{
    /// <summary>Whether the Product was created.</summary>
    public bool Succeeded => Errors.Count == 0;
}

/// <summary>Validates a request against the repo and writes the new Product's files.</summary>
public static class ProductScaffolder
{
    /// <summary>
    /// Creates the Product under <paramref name="repoRoot"/>. Writes nothing when validation fails or any target
    /// folder already exists. Registering the projects in the solution is left to the caller.
    /// </summary>
    public static ScaffoldResult Create(string repoRoot, ProductRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = ProductRules.Validate(request, ExistingProducts.Discover(repoRoot)).ToList();
        var projectPaths = ProductTemplate.ProjectPaths(request);
        errors.AddRange(projectPaths
            .Select(p => Path.GetDirectoryName(p)!)
            .Where(d => Directory.Exists(Path.Combine(repoRoot, d)))
            .Select(d => $"Folder '{d.Replace('\\', '/')}' already exists."));

        if (errors.Count > 0)
        {
            return new ScaffoldResult(errors, []);
        }

        foreach (var file in ProductTemplate.Render(request))
        {
            var path = Path.Combine(repoRoot, file.RelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, file.Content);
        }

        return new ScaffoldResult([], projectPaths);
    }
}
