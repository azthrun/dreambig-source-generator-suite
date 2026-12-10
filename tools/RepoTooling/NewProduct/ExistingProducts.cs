using System.Xml.Linq;

namespace RepoTooling.NewProduct;

/// <summary>The Products already in the repo: their names and Product short codes.</summary>
public sealed record ExistingProducts(IReadOnlyCollection<string> Names, IReadOnlyCollection<string> ShortCodes)
{
    /// <summary>No Products yet.</summary>
    public static ExistingProducts None { get; } = new([], []);

    /// <summary>
    /// Finds every Product under <c>src/</c>: a <c>src/&lt;Name&gt;/&lt;Name&gt;.csproj</c> attributes library whose name
    /// starts with <c>DreamBig.</c>, with its short code read from the <c>ProductShortCode</c> property.
    /// </summary>
    public static ExistingProducts Discover(string repoRoot)
    {
        var src = Path.Combine(repoRoot, "src");
        if (!Directory.Exists(src))
        {
            return None;
        }

        var names = new List<string>();
        var codes = new List<string>();
        foreach (var directory in Directory.EnumerateDirectories(src))
        {
            var name = Path.GetFileName(directory);
            var project = Path.Combine(directory, name + ".csproj");
            if (!ProductRules.IsProductName(name) || !File.Exists(project))
            {
                continue;
            }

            names.Add(name);
            var code = XDocument.Load(project).Descendants("ProductShortCode").FirstOrDefault()?.Value.Trim();
            if (!string.IsNullOrEmpty(code))
            {
                codes.Add(code);
            }
        }

        return new ExistingProducts(names, codes);
    }
}
