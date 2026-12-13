using Microsoft.CodeAnalysis;

namespace DreamBig.Entities.Generator;

/// <summary>
/// Pipeline model for the assembly's Entity defaults. Holds only value-equatable data, so an edit elsewhere leaves it
/// cached and no Entity is generated again.
/// </summary>
/// <param name="Settings">The settings written on <c>[assembly: EntityDefaults]</c>.</param>
/// <param name="Problems">The settings on it that have a value they cannot have.</param>
internal sealed record EntityDefaults(DeclaredSettings Settings, EquatableArray<EntityDefaultsProblem> Problems)
{
    /// <summary>The Entity defaults of an assembly that sets none.</summary>
    public static EntityDefaults None { get; } = new(DeclaredSettings.None, default);

    public static EntityDefaults From(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        var attribute = context.Attributes[0];
        var problems = DeclaredSettings.FindInvalid(attribute, cancellationToken).Select(invalid => new EntityDefaultsProblem(
            invalid.Setting,
            invalid.Setting == DeclaredSettings.TimestampTypeSetting
                ? new(Diagnostics.UnsupportedDefaultTimestampType, invalid.Location, invalid.Value)
                : new(Diagnostics.InvalidDefaultNameTemplate, invalid.Location, invalid.Setting, invalid.Value)));
        return new(DeclaredSettings.From(attribute), new([.. problems]));
    }
}

/// <summary>A setting on the Entity defaults with a value it cannot have; it affects only Entities that do not set it themselves.</summary>
/// <param name="Setting">The setting's name.</param>
/// <param name="Problem">What to report, once for the assembly.</param>
internal sealed record EntityDefaultsProblem(string Setting, EntityProblem Problem);
