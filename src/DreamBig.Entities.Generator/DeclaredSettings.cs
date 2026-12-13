using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DreamBig.Entities.Generator;

/// <summary>
/// The settings written on one attribute, <c>[Entity]</c> or <c>[assembly: EntityDefaults]</c>, kept as data in the
/// pipeline models. A setting the Consumer does not write is <see langword="null"/>, whatever its default, so that
/// <see cref="EntitySettings.Resolve"/> can tell it from one set to the built-in value.
/// </summary>
/// <param name="UseId">Whether the Entity gets the Identity Member group.</param>
/// <param name="UseTimestamps">Whether the Entity gets the Timestamps Member group.</param>
/// <param name="UseActor">Whether the Entity gets the Actor Member group.</param>
/// <param name="UseSoftDelete">Whether the Entity gets the Soft delete Member group.</param>
/// <param name="IdType">The type of <c>Id</c>, as the generated code writes it.</param>
/// <param name="TimestampType">The type of <c>CreatedAt</c>, and of <c>UpdatedAt</c> and <c>DeletedAt</c> without its nullable mark, as the generated code writes it.</param>
/// <param name="ActorType">The type of <c>CreatedBy</c>, <c>UpdatedBy</c> and <c>DeletedBy</c>, as the generated code writes it, already nullable.</param>
/// <param name="NameTemplates">The Name templates that are set, at most one per setting.</param>
internal sealed record DeclaredSettings(
    bool? UseId,
    bool? UseTimestamps,
    bool? UseActor,
    bool? UseSoftDelete,
    string? IdType,
    string? TimestampType,
    string? ActorType,
    EquatableArray<NameTemplate> NameTemplates)
{
    /// <summary>Nothing set, as when the assembly has no Entity defaults.</summary>
    public static DeclaredSettings None { get; } = new(null, null, null, null, null, null, null, default);

    // The names of the attributes' arguments, which the generator cannot take from the attributes: it does not
    // reference the attributes library.
    public const string TimestampTypeSetting = "TimestampType";
    public const string IdNameSetting = "IdName";
    public const string CreatedAtNameSetting = "CreatedAtName";
    public const string UpdatedAtNameSetting = "UpdatedAtName";
    public const string CreatedByNameSetting = "CreatedByName";
    public const string UpdatedByNameSetting = "UpdatedByName";
    public const string IsDeletedNameSetting = "IsDeletedName";
    public const string DeletedAtNameSetting = "DeletedAtName";
    public const string DeletedByNameSetting = "DeletedByName";
    private const string UseIdSetting = "UseId";
    private const string UseTimestampsSetting = "UseTimestamps";
    private const string UseActorSetting = "UseActor";
    private const string UseSoftDeleteSetting = "UseSoftDelete";
    private const string IdTypeSetting = "IdType";
    private const string ActorTypeSetting = "ActorType";

    /// <summary>The settings that hold a Name template, in the order their members are emitted.</summary>
    private static readonly string[] NameSettings =
    [
        IdNameSetting,
        CreatedAtNameSetting,
        UpdatedAtNameSetting,
        CreatedByNameSetting,
        UpdatedByNameSetting,
        IsDeletedNameSetting,
        DeletedAtNameSetting,
        DeletedByNameSetting,
    ];

    public static DeclaredSettings From(AttributeData attribute) => new(
        Argument(attribute, UseIdSetting) as bool?,
        Argument(attribute, UseTimestampsSetting) as bool?,
        Argument(attribute, UseActorSetting) as bool?,
        Argument(attribute, UseSoftDeleteSetting) as bool?,

        // A new Entity has no Id yet and the generated members have no initialiser, so an Id of a reference type has
        // to be nullable. A value type has its own default and stays as the Consumer wrote it.
        Argument(attribute, IdTypeSetting) is ITypeSymbol idType
            ? idType.IsReferenceType ? TypeNames.Nullable(idType) : TypeNames.Display(idType)
            : null,
        Argument(attribute, TimestampTypeSetting) is ITypeSymbol timestampType ? TypeNames.Display(timestampType) : null,
        Argument(attribute, ActorTypeSetting) is ITypeSymbol actorType ? TypeNames.Nullable(actorType) : null,
        new([.. NameSettings
            .Select(setting => (Setting: setting, Pattern: Argument(attribute, setting) as string))
            .Where(template => template.Pattern is not null)
            .Select(template => new NameTemplate(template.Setting, template.Pattern!))]));

    /// <summary>The Name template of one setting, or <see langword="null"/> when it is not set.</summary>
    public string? NamePattern(string setting) => NameTemplates.FirstOrDefault(template => template.Setting == setting)?.Pattern;

    /// <summary>Whether the setting holds a Name template.</summary>
    public static bool IsNameSetting(string setting) => NameSettings.Contains(setting);

    /// <summary>Whether the attribute sets the given type or Name template itself, rather than leaving it to a default.</summary>
    public bool Sets(string setting) => setting == TimestampTypeSetting ? TimestampType is not null : NamePattern(setting) is not null;

    /// <summary>
    /// The arguments with a value the setting cannot have: a <c>TimestampType</c> that is not a supported type, and Name
    /// templates that do not give an identifier. The flags do not matter: a setting is wrong even when its Member group
    /// is off.
    /// </summary>
    public static IEnumerable<InvalidSetting> FindInvalid(AttributeData attribute, CancellationToken cancellationToken)
    {
        if (Find(attribute, TimestampTypeSetting) is { } timestampType && !IsTimestamp(timestampType.Value as ITypeSymbol))
        {
            yield return new(TimestampTypeSetting, (timestampType.Value as ITypeSymbol)?.ToDisplayString() ?? "null", LocationOf(attribute, TimestampTypeSetting, cancellationToken));
        }

        foreach (var setting in NameSettings)
        {
            if (Find(attribute, setting) is { } template && !(template.Value is string pattern && NameTemplate.IsValid(pattern)))
            {
                yield return new(setting, template.Value as string ?? "null", LocationOf(attribute, setting, cancellationToken));
            }
        }
    }

    private static Location LocationOf(AttributeData attribute, string setting, CancellationToken cancellationToken)
    {
        var syntax = (AttributeSyntax)attribute.ApplicationSyntaxReference!.GetSyntax(cancellationToken);
        return syntax.ArgumentList!.Arguments.First(argument => argument.NameEquals?.Name.Identifier.ValueText == setting).GetLocation();
    }

    private static bool IsTimestamp(ITypeSymbol? type) =>
        type is { SpecialType: SpecialType.System_DateTime }
            or { Name: "DateTimeOffset", ContainingType: null, ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } };

    /// <summary>
    /// The value of a named argument, or <see langword="null"/> when it is not set. An argument that does not compile
    /// counts as not set, so the Consumer sees only the compiler's own error for it.
    /// </summary>
    private static object? Argument(AttributeData attribute, string name) => Find(attribute, name)?.Value;

    private static TypedConstant? Find(AttributeData attribute, string name)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == name
                && argument.Value.Kind != TypedConstantKind.Error
                && !(argument.Value.Value is ITypeSymbol type && TypeNames.HasMissingType(type)))
            {
                return argument.Value;
            }
        }

        return null;
    }
}

/// <summary>An attribute argument with a value its setting cannot have. Not for a pipeline model, since it holds a <see cref="Microsoft.CodeAnalysis.Location"/>.</summary>
/// <param name="Setting">The argument's name.</param>
/// <param name="Value">Its value, as a message shows it.</param>
/// <param name="Location">The whole argument.</param>
internal sealed record InvalidSetting(string Setting, string Value, Location Location)
{
    /// <summary>What to report for the setting.</summary>
    /// <param name="entityName">The Entity it is set on, or <see langword="null"/> for the Entity defaults.</param>
    public EntityProblem ToProblem(string? entityName) => Setting switch
    {
        DeclaredSettings.TimestampTypeSetting => entityName is null
            ? new(Diagnostics.UnsupportedDefaultTimestampType, Location, Value)
            : new(Diagnostics.UnsupportedTimestampType, Location, entityName, Value),
        _ when DeclaredSettings.IsNameSetting(Setting) => entityName is null
            ? new(Diagnostics.InvalidDefaultNameTemplate, Location, Setting, Value)
            : new(Diagnostics.InvalidNameTemplate, Location, entityName, Setting, Value),
        _ => throw new InvalidOperationException($"No diagnostic covers the setting {Setting}."),
    };
}
