using System.Text.RegularExpressions;

namespace RepoTooling.NewProduct;

/// <summary>Naming rules for Products and Product short codes.</summary>
public static partial class ProductRules
{
    /// <summary>Every Product name, and so every package ID, starts with this.</summary>
    public const string NamePrefix = "DreamBig.";

    /// <summary>Project-name suffixes that mark a Product's non-attributes projects.</summary>
    public static IReadOnlyList<string> RoleSuffixes { get; } = [".Generator", ".Tests", ".Sample"];

    /// <summary>
    /// Checks a request against the naming rules and the Products already in the repo.
    /// Returns every problem found; an empty list means the request is valid.
    /// </summary>
    public static IReadOnlyList<string> Validate(ProductRequest request, ExistingProducts existing)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(existing);

        var errors = new List<string>();

        if (!request.Name.StartsWith(NamePrefix, StringComparison.Ordinal))
        {
            errors.Add($"Product name '{request.Name}' must start with '{NamePrefix}'.");
        }
        else if (!NamePattern().IsMatch(request.Name))
        {
            errors.Add($"Product name '{request.Name}' must be '{NamePrefix}' followed by dot-separated PascalCase segments of letters and digits, e.g. 'DreamBig.Foo'.");
        }
        else if (RoleSuffixes.FirstOrDefault(s => request.Name.EndsWith(s, StringComparison.Ordinal)) is { } suffix)
        {
            errors.Add($"Product name '{request.Name}' must not end with '{suffix}'; that suffix is reserved for the Product's own projects.");
        }

        if (existing.Names.Contains(request.Name, StringComparer.OrdinalIgnoreCase))
        {
            errors.Add($"Product '{request.Name}' already exists.");
        }

        if (!ShortCodePattern().IsMatch(request.ShortCode))
        {
            errors.Add($"Product short code '{request.ShortCode}' must be 2-6 uppercase letters A-Z.");
        }
        else if (existing.ShortCodes.Contains(request.ShortCode, StringComparer.Ordinal))
        {
            errors.Add($"Product short code '{request.ShortCode}' is already used by another Product.");
        }

        return errors;
    }

    /// <summary>Whether a project or folder name is a Product name (the attributes library), not one of its role projects.</summary>
    public static bool IsProductName(string name) =>
        NamePattern().IsMatch(name) && !RoleSuffixes.Any(s => name.EndsWith(s, StringComparison.Ordinal));

    [GeneratedRegex(@"^DreamBig(\.[A-Z][A-Za-z0-9]*)+\z")]
    private static partial Regex NamePattern();

    [GeneratedRegex(@"^[A-Z]{2,6}\z")]
    private static partial Regex ShortCodePattern();
}
