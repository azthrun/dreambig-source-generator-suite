using Microsoft.CodeAnalysis;

namespace DreamBig.Entities.Generator;

/// <summary>
/// Pipeline model for the assembly's Entity defaults. Holds only value-equatable data, so an edit elsewhere leaves it
/// cached and no Entity is generated again.
/// </summary>
/// <param name="Settings">The settings written on <c>[assembly: EntityDefaults]</c>.</param>
/// <param name="TimestampTypeProblem">What is wrong with its <c>TimestampType</c>, or <see langword="null"/>.</param>
internal sealed record EntityDefaults(DeclaredSettings Settings, EntityProblem? TimestampTypeProblem)
{
    /// <summary>The Entity defaults of an assembly that sets none.</summary>
    public static EntityDefaults None { get; } = new(DeclaredSettings.None, null);

    public static EntityDefaults From(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        var attribute = context.Attributes[0];
        var problem = DeclaredSettings.FindUnsupportedTimestampType(attribute, cancellationToken) is var (location, typeName)
            ? new EntityProblem(Diagnostics.UnsupportedDefaultTimestampType, location, typeName)
            : null;
        return new(DeclaredSettings.From(attribute), problem);
    }
}
