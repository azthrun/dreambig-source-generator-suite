using System.Text.RegularExpressions;
using RepoTooling.NewProduct;

namespace RepoTooling.Release;

/// <summary>A release tag, <c>DreamBig.&lt;Product&gt;/v&lt;semver&gt;</c> (ADR 0004), split into Product and version.</summary>
public sealed partial record ReleaseTag(string Product, string Version)
{
    private const string Separator = "/v";

    /// <summary>The tag name, e.g. <c>DreamBig.Foo/v1.2.0</c>.</summary>
    public string Name => Product + Separator + Version;

    /// <summary>Whether the version is a SemVer prerelease (e.g. <c>1.2.0-beta.1</c>); nuget.org lists it as one.</summary>
    public bool IsPrerelease => Version.Contains('-', StringComparison.Ordinal);

    /// <summary>Parses a tag name; returns null and sets <paramref name="error"/> when it is not a release tag.</summary>
    public static ReleaseTag? Parse(string tag, out string? error)
    {
        ArgumentNullException.ThrowIfNull(tag);
        error = null;

        var separator = tag.IndexOf(Separator, StringComparison.Ordinal);
        if (!tag.StartsWith(ProductRules.NamePrefix, StringComparison.Ordinal) || separator < 0)
        {
            error = $"Tag '{tag}' is not a release tag; expected '{ProductRules.NamePrefix}<Product>/v<semver>', e.g. 'DreamBig.Foo/v1.2.0'.";
            return null;
        }

        var product = tag[..separator];
        var version = tag[(separator + Separator.Length)..];
        if (!ProductRules.IsProductName(product))
        {
            error = $"Tag '{tag}' names '{product}', which is not a valid Product name.";
            return null;
        }

        if (version.Contains('+', StringComparison.Ordinal))
        {
            // NuGet drops build metadata from the package version, so the package and its release notes file would not match the tag.
            error = $"Tag '{tag}' has build metadata ('+...'); release versions must not, since NuGet drops it from the package version.";
            return null;
        }

        if (!SemVerPattern().IsMatch(version))
        {
            error = $"Tag '{tag}' has version '{version}', which is not a SemVer 2.0 version such as '1.2.0' or '1.2.0-beta.1'.";
            return null;
        }

        return new ReleaseTag(product, version);
    }

    // SemVer 2.0 without build metadata (semver.org's regex): no leading zeros in numeric identifiers.
    [GeneratedRegex(@"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-(0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*)(\.(0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*))*)?\z")]
    private static partial Regex SemVerPattern();
}
