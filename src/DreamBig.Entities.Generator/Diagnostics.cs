using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace DreamBig.Entities.Generator;

/// <summary>
/// Every diagnostic the generator reports. IDs are <c>DBENT</c> plus three digits; each one is listed in
/// <c>AnalyzerReleases.Unshipped.md</c> and documented on its help-link page in the Product's <c>diagnostics/</c> folder.
/// </summary>
internal static class Diagnostics
{
    private const string HelpLinkBase = "https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/";

    // DBENT001 has two descriptors, one message for the Entity and one for a containing type; everything else they
    // share comes from these consts so the two cannot drift apart. (Release tracking needs each descriptor created
    // with constant arguments in place, so a shared factory method would hide the rule from it.)
    private const string PartialId = "DBENT001";
    private const string PartialTitle = "An Entity and its containing types must be partial";
    private const string PartialCategory = "Usage";
    private const DiagnosticSeverity PartialSeverity = DiagnosticSeverity.Error;
    private const string PartialDescription = "DreamBig.Entities adds members to a type marked with [Entity] by generating another part of it, so the type and every type that contains it must be declared partial.";
    private const string PartialHelpLink = HelpLinkBase + PartialId + ".md";

    public static readonly DiagnosticDescriptor EntityMustBePartial = new(
        id: PartialId,
        title: PartialTitle,
        messageFormat: "The Entity '{0}' must be declared partial so DreamBig.Entities can add its members",
        category: PartialCategory,
        defaultSeverity: PartialSeverity,
        isEnabledByDefault: true,
        description: PartialDescription,
        helpLinkUri: PartialHelpLink);

    /// <summary>DBENT001 for a containing type of a nested Entity, so the message names both types.</summary>
    public static readonly DiagnosticDescriptor ContainingTypeMustBePartial = new(
        id: PartialId,
        title: PartialTitle,
        messageFormat: "Type '{0}' must be declared partial so DreamBig.Entities can add the members of the Entity '{1}'",
        category: PartialCategory,
        defaultSeverity: PartialSeverity,
        isEnabledByDefault: true,
        description: PartialDescription,
        helpLinkUri: PartialHelpLink);

    public static readonly DiagnosticDescriptor EntityMustBeAClass = new(
        id: "DBENT002",
        title: "An Entity must be a class or record class",
        messageFormat: "'{0}' is a struct, but [Entity] applies only to a class or record class; declare it as a class or record class, or remove [Entity]",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "An Entity is a reference type: DreamBig.Entities generates nothing for a struct or record struct marked with [Entity].",
        helpLinkUri: HelpLinkBase + "DBENT002.md");

    public static readonly DiagnosticDescriptor LanguageVersionTooLow = new(
        id: "DBENT003",
        title: "DreamBig.Entities needs C# 8 or later",
        messageFormat: "The Entity '{0}' needs C# 8 or later, but the project uses C# {1}; set LangVersion to 8.0 or later",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The members DreamBig.Entities generates use nullable reference types, which need C# 8 or later, so it generates nothing for an Entity in a project on an older C# version.",
        helpLinkUri: HelpLinkBase + "DBENT003.md");

    /// <summary>
    /// Every descriptor, for a problem stored as data in a pipeline model: it holds a descriptor's index here, not its
    /// ID, since DBENT001 has one message for the Entity and one for a containing type.
    /// </summary>
    public static ImmutableArray<DiagnosticDescriptor> All { get; } =
        [EntityMustBePartial, ContainingTypeMustBePartial, EntityMustBeAClass, LanguageVersionTooLow];
}
