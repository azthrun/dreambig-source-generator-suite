using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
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
/// <param name="UseConcurrencyToken">Whether the Entity gets the Concurrency token Member group.</param>
/// <param name="IdType">The type of <c>Id</c>, as the generated code writes it.</param>
/// <param name="TimestampType">The type of <c>CreatedAt</c>, and of <c>UpdatedAt</c> and <c>DeletedAt</c> without its nullable mark, as the generated code writes it.</param>
/// <param name="ActorType">The type of <c>CreatedBy</c>, <c>UpdatedBy</c> and <c>DeletedBy</c>, as the generated code writes it, already nullable.</param>
/// <param name="ConcurrencyTokenType">The type of the Concurrency token, as the generated code writes it, already nullable if it is a reference type.</param>
/// <param name="Virtual">Whether the generated members are virtual.</param>
/// <param name="SetterAccess">Who can set the generated members.</param>
/// <param name="NameTemplates">The Name templates that are set, at most one per setting.</param>
internal sealed record DeclaredSettings(
    bool? UseId,
    bool? UseTimestamps,
    bool? UseActor,
    bool? UseSoftDelete,
    bool? UseConcurrencyToken,
    string? IdType,
    string? TimestampType,
    string? ActorType,
    string? ConcurrencyTokenType,
    bool? Virtual,
    SetterAccess? SetterAccess,
    EquatableArray<NameTemplate> NameTemplates)
{
    /// <summary>Nothing set, as when the assembly has no Entity defaults.</summary>
    public static DeclaredSettings None { get; } = new(null, null, null, null, null, null, null, null, null, null, null, default);

    // The names of the attributes' arguments, which the generator cannot take from the attributes: it does not
    // reference the attributes library.
    public const string TimestampTypeSetting = "TimestampType";
    public const string SetterAccessSetting = "SetterAccess";
    public const string IdNameSetting = "IdName";
    public const string CreatedAtNameSetting = "CreatedAtName";
    public const string UpdatedAtNameSetting = "UpdatedAtName";
    public const string CreatedByNameSetting = "CreatedByName";
    public const string UpdatedByNameSetting = "UpdatedByName";
    public const string IsDeletedNameSetting = "IsDeletedName";
    public const string DeletedAtNameSetting = "DeletedAtName";
    public const string DeletedByNameSetting = "DeletedByName";
    public const string ConcurrencyTokenNameSetting = "ConcurrencyTokenName";
    private const string UseIdSetting = "UseId";
    private const string UseTimestampsSetting = "UseTimestamps";
    private const string UseActorSetting = "UseActor";
    private const string UseSoftDeleteSetting = "UseSoftDelete";
    private const string UseConcurrencyTokenSetting = "UseConcurrencyToken";
    private const string IdTypeSetting = "IdType";
    private const string ActorTypeSetting = "ActorType";
    private const string ConcurrencyTokenTypeSetting = "ConcurrencyTokenType";
    private const string VirtualSetting = "Virtual";

    private const string IsExternalInitType = "System.Runtime.CompilerServices.IsExternalInit";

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
        ConcurrencyTokenNameSetting,
    ];

    /// <summary>
    /// A type as generated code can refer to it from anywhere, with the nullable annotations inside it, e.g.
    /// <c>global::System.Collections.Generic.List&lt;string?&gt;</c>. Use it through <see cref="Display"/>.
    /// </summary>
    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public static DeclaredSettings From(AttributeData attribute) => new(
        Argument(attribute, UseIdSetting) as bool?,
        Argument(attribute, UseTimestampsSetting) as bool?,
        Argument(attribute, UseActorSetting) as bool?,
        Argument(attribute, UseSoftDeleteSetting) as bool?,
        Argument(attribute, UseConcurrencyTokenSetting) as bool?,
        Argument(attribute, IdTypeSetting) is ITypeSymbol idType ? Uninitialised(idType) : null,
        Argument(attribute, TimestampTypeSetting) is ITypeSymbol timestampType ? Display(timestampType) : null,
        Argument(attribute, ActorTypeSetting) is ITypeSymbol actorType ? Nullable(actorType) : null,
        Argument(attribute, ConcurrencyTokenTypeSetting) is ITypeSymbol tokenType ? Uninitialised(tokenType) : null,
        Argument(attribute, VirtualSetting) as bool?,

        // A number cast to the enum that is none of its choices counts as not set.
        Argument(attribute, SetterAccessSetting) is int access && Enum.IsDefined(typeof(SetterAccess), access) ? (SetterAccess)access : null,
        new([.. NameSettings
            .Select(setting => (Setting: setting, Pattern: Argument(attribute, setting) as string))
            .Where(template => template.Pattern is not null)
            .Select(template => new NameTemplate(template.Setting, template.Pattern!))]));

    /// <summary>The Name template of one setting, or <see langword="null"/> when it is not set.</summary>
    public string? NamePattern(string setting) => NameTemplates.FirstOrDefault(template => template.Setting == setting)?.Pattern;

    /// <summary>Whether the setting holds a Name template.</summary>
    public static bool IsNameSetting(string setting) => NameSettings.Contains(setting);

    /// <summary>Whether the attribute itself sets the given setting, one that can be invalid, rather than leaving it to a default.</summary>
    public bool Sets(string setting) => setting switch
    {
        TimestampTypeSetting => TimestampType is not null,
        SetterAccessSetting => SetterAccess is not null,
        _ => NamePattern(setting) is not null,
    };

    /// <summary>
    /// The arguments with a value the setting cannot have: a <c>TimestampType</c> that is not a supported type, a
    /// <c>SetterAccess</c> of <c>Init</c> in a project that cannot have init accessors, and Name templates that do not
    /// give an identifier. The flags do not matter: a setting is wrong even when its Member group is off.
    /// </summary>
    public static IEnumerable<InvalidSetting> FindInvalid(AttributeData attribute, Compilation compilation, CancellationToken cancellationToken)
    {
        if (Find(attribute, TimestampTypeSetting) is { } timestampType && !IsTimestamp(timestampType.Value as ITypeSymbol))
        {
            yield return new(TimestampTypeSetting, (timestampType.Value as ITypeSymbol)?.ToDisplayString() ?? "null", LocationOf(attribute, TimestampTypeSetting, cancellationToken));
        }

        if (Find(attribute, SetterAccessSetting)?.Value is (int)Generator.SetterAccess.Init
            && MissingForInit(compilation, ((CSharpParseOptions)attribute.ApplicationSyntaxReference!.SyntaxTree.Options).LanguageVersion) is { Length: > 0 } missing)
        {
            yield return new(SetterAccessSetting, missing, LocationOf(attribute, SetterAccessSetting, cancellationToken));
        }

        foreach (var setting in NameSettings)
        {
            if (Find(attribute, setting) is { } template && !(template.Value is string pattern && NameTemplate.IsValid(pattern)))
            {
                yield return new(setting, template.Value as string ?? "null", LocationOf(attribute, setting, cancellationToken));
            }
        }
    }

    /// <summary>What the project lacks for init accessors, as a message shows it; empty when it can have them.</summary>
    private static string MissingForInit(Compilation compilation, LanguageVersion languageVersion)
    {
        var missing = new List<string>();
        if (languageVersion < LanguageVersion.CSharp9)
        {
            missing.Add($"C# 9 or later (the project uses C# {languageVersion.ToDisplayString()})");
        }

        if (!HasIsExternalInit(compilation))
        {
            missing.Add($"the type {IsExternalInitType} (declare it in the project)");
        }

        return string.Join(" and ", missing);
    }

    /// <summary>
    /// Whether the compiler finds an <c>IsExternalInit</c>: the project's own, else the framework's, else the only one
    /// the project can use in a library. Many libraries have an internal one; of two public ones it takes neither.
    /// </summary>
    private static bool HasIsExternalInit(Compilation compilation)
    {
        var usable = compilation.GetTypesByMetadataName(IsExternalInitType)
            .Where(type => compilation.IsSymbolAccessibleWithin(type, compilation.Assembly))
            .Select(type => type.ContainingAssembly)
            .ToList();

        return usable.Count == 1
            || usable.Contains(compilation.Assembly, SymbolEqualityComparer.Default)
            || usable.Contains(compilation.ObjectType.ContainingAssembly, SymbolEqualityComparer.Default);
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
    /// The type in <see cref="TypeFormat"/>, except that <c>nint</c> and <c>nuint</c> become their full names: they need
    /// C# 9, and Roslyn writes <see cref="System.IntPtr"/> and <see cref="System.UIntPtr"/> that way whatever the format.
    /// </summary>
    private static string Display(ITypeSymbol type) =>
        string.Concat(type.ToDisplayParts(TypeFormat).Select(part => (part.Kind, part.ToString()) switch
        {
            (SymbolDisplayPartKind.Keyword, "nint") => "global::System.IntPtr",
            (SymbolDisplayPartKind.Keyword, "nuint") => "global::System.UIntPtr",
            var (_, text) => text,
        }));

    /// <summary>
    /// The type of a member that a new Entity has no value for yet. The generated members have no initialiser, so a
    /// reference type has to be nullable; a value type has its own default and stays as the Consumer wrote it.
    /// </summary>
    private static string Uninitialised(ITypeSymbol type) => type.IsReferenceType ? Nullable(type) : Display(type);

    /// <summary>The nullable form of a type; a <see cref="System.Nullable{T}"/> already is one.</summary>
    private static string Nullable(ITypeSymbol type)
    {
        var name = Display(type.WithNullableAnnotation(NullableAnnotation.None));
        return type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? name : name + "?";
    }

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
                && !(argument.Value.Value is ITypeSymbol type && HasMissingType(type)))
            {
                return argument.Value;
            }
        }

        return null;
    }

    /// <summary>Whether the type is, or is built from, a type that does not exist, e.g. <c>List&lt;Missing[]&gt;</c>.</summary>
    private static bool HasMissingType(ITypeSymbol type) => type switch
    {
        { TypeKind: TypeKind.Error } => true,
        IArrayTypeSymbol array => HasMissingType(array.ElementType),
        IPointerTypeSymbol pointer => HasMissingType(pointer.PointedAtType),

        // The omitted type arguments of List<> are error types too, but nothing is missing.
        INamedTypeSymbol { IsUnboundGenericType: false } named =>
            named.TypeArguments.Any(HasMissingType) || (named.ContainingType is { } containing && HasMissingType(containing)),
        _ => false,
    };
}

/// <summary>An attribute argument with a value its setting cannot have. Not for a pipeline model, since it holds a <see cref="Microsoft.CodeAnalysis.Location"/>.</summary>
/// <param name="Setting">The argument's name.</param>
/// <param name="Detail">The part of the message that explains what is wrong with the argument, e.g. its value or what the project lacks for it.</param>
/// <param name="Location">The whole argument.</param>
internal sealed record InvalidSetting(string Setting, string Detail, Location Location)
{
    /// <summary>What to report for the setting.</summary>
    /// <param name="entityName">The Entity it is set on, or <see langword="null"/> for the Entity defaults.</param>
    public EntityProblem ToProblem(string? entityName) => Setting switch
    {
        DeclaredSettings.TimestampTypeSetting => entityName is null
            ? new(Diagnostics.UnsupportedDefaultTimestampType, Location, Detail)
            : new(Diagnostics.UnsupportedTimestampType, Location, entityName, Detail),
        DeclaredSettings.SetterAccessSetting => entityName is null
            ? new(Diagnostics.UnavailableDefaultInit, Location, Detail)
            : new(Diagnostics.UnavailableInit, Location, entityName, Detail),
        _ when DeclaredSettings.IsNameSetting(Setting) => entityName is null
            ? new(Diagnostics.InvalidDefaultNameTemplate, Location, Setting, Detail)
            : new(Diagnostics.InvalidNameTemplate, Location, entityName, Setting, Detail),
        _ => throw new InvalidOperationException($"No diagnostic covers the setting {Setting}."),
    };
}
