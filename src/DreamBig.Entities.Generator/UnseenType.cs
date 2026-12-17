using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace DreamBig.Entities.Generator;

/// <summary>
/// A type that does not exist for the generator, and for which it reports nothing because the compiler does. When another
/// source generator emits the type, or a global using for it, the compiler reports nothing either. The generator cannot tell, so it leaves a comment
/// in the Entity's generated part, which <see cref="UnseenTypeAnalyzer"/> reads once every generator is done.
/// </summary>
/// <param name="Owner">What has the type.</param>
/// <param name="Name">The name of the member or setting.</param>
/// <param name="GeneratedType">The type that the generated member has or would have, as the generated code writes it.</param>
/// <param name="Interface">
/// For a member, the <see cref="MemberGroup.ComparisonKey"/> of the interface that is all the Entity loses, so that nothing
/// is lost when it has that without the generator; <see langword="null"/> when it loses more, and for a setting.
/// </param>
/// <param name="RenamedMembers">The names of that interface's members that have another name on the Entity, separated by spaces, or <see langword="null"/>.</param>
internal sealed record UnseenType(UnseenTypeOwner Owner, string Name, string GeneratedType, string? Interface = null, string? RenamedMembers = null)
{
    private const string Prefix = "// DreamBig.Entities cannot see the type of ";

    // No name or type contains a colon and a space.
    private const string Separator = ": ";

    /// <summary>The comment, e.g. <c>// DreamBig.Entities cannot see the type of Member Id: global::System.Guid: DreamBig.Entities.IHasId{System.Guid}</c>.</summary>
    public string ToComment() => Prefix + string.Join(Separator, new[] { $"{Owner} {Name}", GeneratedType, Interface, RenamedMembers }.Where(part => part is not null));

    /// <summary>Those in the comments above a declaration; none when it is not a generated part.</summary>
    public static IEnumerable<UnseenType> FindAll(SyntaxNode declaration) =>
        declaration.GetLeadingTrivia()
            .Where(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia))
            .Select(trivia => Parse(trivia.ToString()))
            .OfType<UnseenType>();

    private static UnseenType? Parse(string comment)
    {
        if (!comment.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var parts = comment.Substring(Prefix.Length).Split([Separator], StringSplitOptions.None);
        var subject = parts[0].Split(' ');
        return parts.Length is >= 2 and <= 4 && subject.Length == 2 && Enum.TryParse<UnseenTypeOwner>(subject[0], out var owner)
            ? new(owner, subject[1], parts[1], parts.ElementAtOrDefault(2), parts.ElementAtOrDefault(3))
            : null;
    }
}

/// <summary>What can have an <see cref="UnseenType"/>.</summary>
internal enum UnseenTypeOwner
{
    /// <summary>A member the Entity already has, with the name of a generated one.</summary>
    Member,

    /// <summary>A setting that decides the type of a generated member, on the Entity itself or on the Entity defaults.</summary>
    Setting,
}
