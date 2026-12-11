using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace DreamBig.Entities.Generator;

/// <summary>
/// The DreamBig.Entities source generator. Placeholder: gives each partial class or record class marked with <c>[Example]</c> a
/// <c>Describe()</c> method. Replace it with the Product's real pipeline, keeping its shape: incremental only,
/// <c>ForAttributeWithMetadataName</c>, a value-equatable model, and diagnostics reported from that model.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class EntitiesGenerator : IIncrementalGenerator
{
    /// <summary>Tracking name of the step that turns marked classes into models; the caching test asserts on it.</summary>
    public const string TargetsStep = "ExampleTargets";

    private const string AttributeMetadataName = "DreamBig.Entities.ExampleAttribute";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var targets = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                AttributeMetadataName,
                // Classes and record classes (`record` / `record class`); [Example] cannot target structs.
                static (node, _) => node.IsKind(SyntaxKind.ClassDeclaration) || node.IsKind(SyntaxKind.RecordDeclaration),
                static (attributeContext, _) => ExampleTarget.From(attributeContext))
            .WithTrackingName(TargetsStep);

        context.RegisterSourceOutput(targets, static (production, target) => Emit(production, target));
    }

    private static void Emit(SourceProductionContext context, ExampleTarget target)
    {
        if (!target.IsPartialTopLevel)
        {
            context.ReportDiagnostic(Diagnostic.Create(Diagnostics.ExampleTargetMustBePartial, target.Location.ToLocation(), target.Name));
            return;
        }

        context.AddSource(target.HintName, SourceText.From(ExampleSource.Render(target), Encoding.UTF8));
    }
}
