using Microsoft.CodeAnalysis;

namespace DreamBig.Entities.Generator;

/// <summary>
/// Every diagnostic the generator reports. IDs are <c>DBENT</c> plus three digits; each one is listed in
/// <c>AnalyzerReleases.Unshipped.md</c> and documented on its help-link page in the Product's <c>diagnostics/</c> folder.
/// </summary>
internal static class Diagnostics
{
    private const string HelpLinkBase = "https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/";

    public static readonly DiagnosticDescriptor ExampleTargetMustBePartial = new(
        id: "DBENT001",
        title: "Class marked with [Example] must be partial and top-level",
        messageFormat: "Class '{0}' is marked with [Example] but is not a partial top-level class, so DreamBig.Entities cannot extend it",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "DreamBig.Entities adds members to classes marked with [Example], so each must be declared partial and not be nested in another type.",
        helpLinkUri: HelpLinkBase + "DBENT001.md");
}
