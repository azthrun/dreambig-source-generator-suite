using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace DreamBig.Entities.Generator;

/// <summary>
/// The DreamBig.Entities source generator: gives each <see langword="partial"/> class or record class marked with
/// <c>[Entity]</c> the Identity, Timestamps, Actor, Soft delete and Concurrency token members its settings and the Entity
/// defaults ask for and implements their interfaces.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class EntitiesGenerator : IIncrementalGenerator
{
    /// <summary>Tracking name of the step that turns marked types into models; the caching test asserts on it.</summary>
    public const string EntitiesStep = "Entities";

    /// <summary>Tracking name of the step that reads each <c>[assembly: EntityDefaults]</c>; the caching test asserts on it.</summary>
    public const string EntityDefaultsDeclarationsStep = "EntityDefaultsDeclarations";

    /// <summary>Tracking name of the step that gives the assembly's one set of Entity defaults; the caching test asserts on it.</summary>
    public const string EntityDefaultsStep = "EntityDefaults";

    private const string AttributeMetadataName = "DreamBig.Entities.EntityAttribute";
    private const string DefaultsAttributeMetadataName = "DreamBig.Entities.EntityDefaultsAttribute";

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

        // An assembly attribute belongs to the compilation unit it is written in. The compiler allows only one
        // (CS0579); while there are more, the first one counts.
        var defaults = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                DefaultsAttributeMetadataName,
                static (node, _) => node.IsKind(SyntaxKind.CompilationUnit),
                static (attributeContext, cancellationToken) => EntityDefaults.From(attributeContext, cancellationToken))
            .WithTrackingName(EntityDefaultsDeclarationsStep)
            .Collect()
            .Select(static (declarations, _) => declarations.FirstOrDefault() ?? EntityDefaults.None)
            .WithTrackingName(EntityDefaultsStep);

        context.RegisterSourceOutput(defaults, static (production, entityDefaults) =>
        {
            foreach (var invalid in entityDefaults.Problems)
            {
                production.ReportDiagnostic(invalid.Problem.ToDiagnostic());
            }
        });
        context.RegisterSourceOutput(entities.Combine(defaults), static (production, pair) => Emit(production, pair.Left, pair.Right));
    }

    private static void Emit(SourceProductionContext context, EntityTarget entity, EntityDefaults defaults)
    {
        if (!entity.Problems.IsEmpty)
        {
            foreach (var problem in entity.Problems)
            {
                context.ReportDiagnostic(problem.ToDiagnostic());
            }

            return;
        }

        // The Entity relies on the Entity defaults for a setting that is invalid there, which is already reported there.
        // As with an invalid setting on [Entity], nothing is generated even if the setting's Member group is off.
        if (defaults.Problems.Any(invalid => !entity.Settings.Sets(invalid.Setting)))
        {
            return;
        }

        var settings = EntitySettings.Resolve(entity.Name, entity.Settings, defaults.Settings);
        context.AddSource(entity.HintName, SourceText.From(EntitySource.Render(entity, settings), Encoding.UTF8));
    }
}
