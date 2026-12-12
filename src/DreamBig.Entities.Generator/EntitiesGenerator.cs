using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace DreamBig.Entities.Generator;

/// <summary>
/// The DreamBig.Entities source generator: gives each <see langword="partial"/> class or record class marked with
/// <c>[Entity]</c> the Identity, Timestamps and Actor members its settings ask for and implements their interfaces.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class EntitiesGenerator : IIncrementalGenerator
{
    /// <summary>Tracking name of the step that turns marked types into models; the caching test asserts on it.</summary>
    public const string EntitiesStep = "Entities";

    private const string AttributeMetadataName = "DreamBig.Entities.EntityAttribute";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var entities = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                AttributeMetadataName,
                // Structs and record structs too, so they get an error rather than being ignored.
                static (node, _) => node.IsKind(SyntaxKind.ClassDeclaration) || node.IsKind(SyntaxKind.RecordDeclaration)
                    || node.IsKind(SyntaxKind.StructDeclaration) || node.IsKind(SyntaxKind.RecordStructDeclaration),
                static (attributeContext, cancellationToken) => EntityTarget.From(attributeContext, cancellationToken))
            .WithTrackingName(EntitiesStep);

        context.RegisterSourceOutput(entities, static (production, entity) => Emit(production, entity));
    }

    private static void Emit(SourceProductionContext context, EntityTarget entity)
    {
        if (!entity.Problems.IsEmpty)
        {
            foreach (var problem in entity.Problems)
            {
                context.ReportDiagnostic(problem.ToDiagnostic());
            }

            return;
        }

        context.AddSource(entity.HintName, SourceText.From(EntitySource.Render(entity), Encoding.UTF8));
    }
}
