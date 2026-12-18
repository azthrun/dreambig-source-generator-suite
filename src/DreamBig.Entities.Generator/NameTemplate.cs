using Microsoft.CodeAnalysis.CSharp;

namespace DreamBig.Entities.Generator;

/// <summary>A Name template the Consumer wrote: the pattern that names one generated member.</summary>
/// <param name="Setting">The attribute argument that sets it, e.g. <c>IdName</c>.</param>
/// <param name="Pattern">The text the Consumer wrote, e.g. <c>{Entity}Id</c>.</param>
internal sealed record NameTemplate(string Setting, string Pattern)
{
    private const string EntityPlaceholder = "{Entity}";

    /// <summary>
    /// Whether the pattern gives a valid C# identifier. That does not depend on the Entity: its name is itself an
    /// identifier, so any other stands in for it. Any other placeholder or a stray brace leaves a brace, which no
    /// identifier has.
    /// </summary>
    public static bool IsValid(string pattern) => SyntaxFacts.IsValidIdentifier(pattern.Replace(EntityPlaceholder, "E"));

    /// <summary>
    /// The member's name on the given Entity, escaped when it is a keyword, also one only in some places such as
    /// <c>record</c>.
    /// </summary>
    public static string Expand(string pattern, string entityName)
    {
        var name = pattern.Replace(EntityPlaceholder, entityName);
        return SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None && SyntaxFacts.GetContextualKeywordKind(name) == SyntaxKind.None
            ? name
            : "@" + name;
    }
}
