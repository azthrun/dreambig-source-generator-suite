using RepoTooling.NewProduct;

namespace RepoTooling.AffectedProducts;

/// <summary>How much of the repo a change touches.</summary>
public enum AffectedScope
{
    /// <summary>Only docs: nothing to build or test.</summary>
    None,

    /// <summary>Only the folders of the listed Products.</summary>
    Some,

    /// <summary>Something every Product depends on (or a path no rule places): every Product and the repo tooling.</summary>
    All,
}

/// <summary>What a change affects.</summary>
/// <param name="Scope">How much of the repo the change touches.</param>
/// <param name="Products">The Products to build and test, sorted ordinally; every known Product when <paramref name="Scope"/> is <see cref="AffectedScope.All"/>.</param>
public sealed record AffectedProductsResult(AffectedScope Scope, IReadOnlyList<string> Products)
{
    /// <summary>Whether the repo-tooling tests (tooling and scaffold-and-pack) must run: only shared changes can break them.</summary>
    public bool RepoTooling => Scope == AffectedScope.All;
}

/// <summary>Maps the paths a change touches to the Products CI must check. Pure: no file system or git access.</summary>
public static class AffectedProductsResolver
{
    /// <summary>
    /// Resolves changed paths (repo-relative, '/'-separated, as git prints them) against the Products in the repo.
    /// <list type="bullet">
    /// <item><c>docs/**</c> and root-level <c>*.md</c> (glossary, ADRs, agent logs, README, CLAUDE.md) affect nothing.</item>
    /// <item>A Product's own folders (<c>src/&lt;P&gt;</c>, <c>src/&lt;P&gt;.Generator</c>, <c>tests/&lt;P&gt;.Tests</c>, <c>samples/&lt;P&gt;.Sample</c>) affect that Product.</item>
    /// <item>Everything else (shared code, root build config, hooks, workflows, tooling, and any path no rule places, such as the folder of a Product not in <paramref name="products"/>) affects every Product.</item>
    /// </list>
    /// </summary>
    public static AffectedProductsResult Resolve(IEnumerable<string> changedPaths, IReadOnlyCollection<string> products)
    {
        ArgumentNullException.ThrowIfNull(changedPaths);
        ArgumentNullException.ThrowIfNull(products);

        var known = products.ToHashSet(StringComparer.Ordinal);
        var affected = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var path in changedPaths)
        {
            if (IsDocs(path))
            {
                continue;
            }

            if (OwningProduct(path) is { } product && known.Contains(product))
            {
                affected.Add(product);
                continue;
            }

            return new(AffectedScope.All, [.. products.Order(StringComparer.Ordinal)]);
        }

        return affected.Count == 0 ? new(AffectedScope.None, []) : new(AffectedScope.Some, [.. affected]);
    }

    private static bool IsDocs(string path) =>
        path.StartsWith("docs/", StringComparison.Ordinal)
        || (!path.Contains('/', StringComparison.Ordinal) && path.EndsWith(".md", StringComparison.Ordinal));

    /// <summary>The Product whose folder holds the path, from the folder name and the role its parent folder allows; null when none does.</summary>
    private static string? OwningProduct(string path)
    {
        var parts = path.Split('/');
        if (parts.Length < 3)
        {
            return null;
        }

        var folder = parts[1];
        var name = parts[0] switch
        {
            "src" when folder.EndsWith(".Generator", StringComparison.Ordinal) => folder[..^".Generator".Length],
            "src" => folder,
            "tests" when folder.EndsWith(".Tests", StringComparison.Ordinal) => folder[..^".Tests".Length],
            "samples" when folder.EndsWith(".Sample", StringComparison.Ordinal) => folder[..^".Sample".Length],
            _ => null,
        };
        return name is not null && ProductRules.IsProductName(name) ? name : null;
    }
}
