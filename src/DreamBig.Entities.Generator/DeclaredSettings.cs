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
/// <param name="UseIdEquality">Whether the Entity gets Id equality.</param>
/// <param name="IdType">The type of <c>Id</c>, as the generated code writes it.</param>
/// <param name="TimestampType">The type of <c>CreatedAt</c>, and of <c>UpdatedAt</c> and <c>DeletedAt</c> without its nullable mark, as the generated code writes it.</param>
/// <param name="ActorType">The type of <c>CreatedBy</c>, <c>UpdatedBy</c> and <c>DeletedBy</c>, as the generated code writes it, already nullable.</param>
/// <param name="ConcurrencyTokenType">The type of the Concurrency token, as the generated code writes it, already nullable if it is a reference type.</param>
/// <param name="Virtual">Whether the generated members are virtual.</param>
/// <param name="SetterAccess">Who can set the generated members.</param>
/// <param name="NameTemplates">The Name templates that are set, at most one per setting.</param>
/// <param name="Unusable">The arguments that are written but count as not set, because the value does not compile or is a type or Name template the setting cannot have.</param>
internal sealed record DeclaredSettings(
    bool? UseId,
    bool? UseTimestamps,
    bool? UseActor,
    bool? UseSoftDelete,
    bool? UseConcurrencyToken,
    bool? UseIdEquality,
    SettingType? IdType,
    SettingType? TimestampType,
    SettingType? ActorType,
    SettingType? ConcurrencyTokenType,
    bool? Virtual,
    SetterAccess? SetterAccess,
    EquatableArray<NameTemplate> NameTemplates,
    EquatableArray<UnusableSetting> Unusable)
{
    /// <summary>Nothing set, as when the assembly has no Entity defaults.</summary>
    public static DeclaredSettings None { get; } = new(null, null, null, null, null, null, null, null, null, null, null, null, default, default);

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
    public const string UseIdSetting = "UseId";
    public const string UseTimestampsSetting = "UseTimestamps";
    public const string UseActorSetting = "UseActor";
    public const string UseSoftDeleteSetting = "UseSoftDelete";
    public const string UseConcurrencyTokenSetting = "UseConcurrencyToken";
    public const string UseIdEqualitySetting = "UseIdEquality";
    public const string IdTypeSetting = "IdType";
    public const string ActorTypeSetting = "ActorType";
    public const string ConcurrencyTokenTypeSetting = "ConcurrencyTokenType";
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
    /// The settings that take any type a generated member can have, which <see cref="UnusableType"/> decides;
    /// <c>TimestampType</c> takes only two.
    /// </summary>
    private static readonly string[] MemberTypeSettings = [IdTypeSetting, ActorTypeSetting, ConcurrencyTokenTypeSetting];

    /// <param name="attribute">The attribute to read.</param>
    /// <param name="project">The assembly being compiled.</param>
    /// <param name="isReferenced">
    /// Whether the attribute is in a referenced assembly. A type that does not exist is then one whose assembly the
    /// project does not reference. Nothing reports that, so the type is kept, and the compiler reports it where the
    /// generated code needs it.
    /// </param>
    /// <param name="isInObsoleteCode">Whether the attribute is on obsolete code, where the compiler reports no obsolete type.</param>
    public static DeclaredSettings From(AttributeData attribute, IAssemblySymbol project, bool isReferenced = false, bool isInObsoleteCode = false)
    {
        // It reports none on an attribute in a referenced assembly either, since it does not compile that one.
        var reportsObsoleteTypes = !isReferenced && !isInObsoleteCode;
        return new(
            Argument(attribute, UseIdSetting) as bool?,
            Argument(attribute, UseTimestampsSetting) as bool?,
            Argument(attribute, UseActorSetting) as bool?,
            Argument(attribute, UseSoftDeleteSetting) as bool?,
            Argument(attribute, UseConcurrencyTokenSetting) as bool?,
            Argument(attribute, UseIdEqualitySetting) as bool?,
            TypeArgument(attribute, IdTypeSetting, project, TypeNames.Uninitialised, TypeNames.ComparisonKey, isReferenced, reportsObsoleteTypes),
            TypeArgument(attribute, TimestampTypeSetting, project, TypeNames.Display, TypeNames.ComparisonKey, isReferenced, reportsObsoleteTypes),
            TypeArgument(attribute, ActorTypeSetting, project, TypeNames.Nullable, TypeNames.NullableComparisonKey, isReferenced, reportsObsoleteTypes),
            TypeArgument(attribute, ConcurrencyTokenTypeSetting, project, TypeNames.Uninitialised, TypeNames.ComparisonKey, isReferenced, reportsObsoleteTypes),
            Argument(attribute, VirtualSetting) as bool?,

            // A number cast to the enum that is none of its choices counts as not set.
            Argument(attribute, SetterAccessSetting) is int access && Enum.IsDefined(typeof(SetterAccess), access) ? (SetterAccess)access : null,
            new([.. NameSettings
                .Select(setting => (Setting: setting, Pattern: Argument(attribute, setting) as string))
                .Where(template => template.Pattern is not null)
                .Select(template => new NameTemplate(template.Setting, template.Pattern!))]),
            new([.. attribute.NamedArguments
                .Where(argument => Find(attribute, argument.Key, isReferenced) is not { } value || !IsSupported(argument.Key, value))
                .Select(argument => new UnusableSetting(
                    argument.Key,
                    argument.Value is { Kind: TypedConstantKind.Type, Value: ITypeSymbol type } ? TypeNames.MissingTypes(type) : null))]));
    }

    /// <summary>The Name template of one setting, or <see langword="null"/> when it is not set.</summary>
    public string? NamePattern(string setting) => NameTemplates.FirstOrDefault(template => template.Setting == setting)?.Pattern;

    /// <summary>Whether the setting holds a Name template.</summary>
    public static bool IsNameSetting(string setting) => NameSettings.Contains(setting);

    /// <summary>Whether the compiler reports the type as an error on one of the settings, whichever it is; see <see cref="SettingType.IsReportedAsError"/>.</summary>
    public bool ReportsAsError(SettingType type) =>
        new[] { IdType, TimestampType, ActorType, ConcurrencyTokenType }
            .Any(declared => declared is { IsReportedAsError: true } && declared.ComparisonKey == type.ComparisonKey);

    /// <summary>Whether the attribute itself sets the given type, Name template or <c>SetterAccess</c>, rather than leaving it to a default.</summary>
    public bool Sets(string setting) => setting switch
    {
        SetterAccessSetting => SetterAccess is not null,
        _ => TypeOf(setting) is not null || NamePattern(setting) is not null,
    };

    /// <summary>The type of one setting, or <see langword="null"/> when it is not set or the setting holds no type.</summary>
    public SettingType? TypeOf(string setting) => setting switch
    {
        IdTypeSetting => IdType,
        TimestampTypeSetting => TimestampType,
        ActorTypeSetting => ActorType,
        ConcurrencyTokenTypeSetting => ConcurrencyTokenType,
        _ => null,
    };

    /// <summary>
    /// The arguments with a value the setting cannot have: a <c>TimestampType</c> that is not a supported type, another
    /// type setting with a type that no generated member can have, a <c>SetterAccess</c> of <c>Init</c> in a project that
    /// cannot have init accessors, and Name templates that do not give an identifier. The flags do not matter: a setting
    /// is wrong even when its Member group is off.
    /// </summary>
    public static IEnumerable<InvalidSetting> FindInvalid(AttributeData attribute, Compilation compilation, CancellationToken cancellationToken)
    {
        if (Find(attribute, TimestampTypeSetting) is { } timestampType && !IsSupported(TimestampTypeSetting, timestampType))
        {
            yield return new(TimestampTypeSetting, timestampType.Value is ITypeSymbol given ? TypeNames.ForMessage(given) : "null", LocationOf(attribute, TimestampTypeSetting, cancellationToken));
        }

        foreach (var setting in MemberTypeSettings)
        {
            if (Find(attribute, setting)?.Value is ITypeSymbol type && UnusableType.FindReason(type) is { } reason)
            {
                yield return new(setting, TypeNames.ForMessage(type), LocationOf(attribute, setting, cancellationToken)) { Reason = reason };
            }
        }

        if (Find(attribute, SetterAccessSetting)?.Value is (int)Generator.SetterAccess.Init
            && MissingForInit(compilation, ((CSharpParseOptions)attribute.ApplicationSyntaxReference!.SyntaxTree.Options).LanguageVersion) is { Length: > 0 } missing)
        {
            yield return new(SetterAccessSetting, missing, LocationOf(attribute, SetterAccessSetting, cancellationToken));
        }

        foreach (var setting in NameSettings)
        {
            if (Find(attribute, setting) is { } template && !IsSupported(setting, template))
            {
                yield return new(setting, template.Value as string ?? "null", LocationOf(attribute, setting, cancellationToken));
            }
        }
    }

    /// <summary>Where each setting on the attribute is, for a problem found only once the settings of other Entities are known.</summary>
    public static IEnumerable<SettingLocation> FindLocations(AttributeData attribute, CancellationToken cancellationToken) =>
        attribute.NamedArguments
            .Where(argument => Find(attribute, argument.Key) is not null)
            .Select(argument => new SettingLocation(argument.Key, LocationInfo.From(LocationOf(attribute, argument.Key, cancellationToken))));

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

    /// <summary>Where the setting is on an attribute in the project that has it: the whole argument.</summary>
    public static Location LocationOf(AttributeData attribute, string setting, CancellationToken cancellationToken)
    {
        var syntax = (AttributeSyntax)attribute.ApplicationSyntaxReference!.GetSyntax(cancellationToken);
        return syntax.ArgumentList!.Arguments.First(argument => argument.NameEquals?.Name.Identifier.ValueText == setting).GetLocation();
    }

    /// <summary>Whether the setting can have the value, as far as the value alone tells: <c>Init</c> also depends on the project.</summary>
    private static bool IsSupported(string setting, TypedConstant value) => setting switch
    {
        TimestampTypeSetting => IsTimestamp(value.Value as ITypeSymbol),
        _ when MemberTypeSettings.Contains(setting) => value.Value is not ITypeSymbol type || UnusableType.FindReason(type) is null,
        _ when IsNameSetting(setting) => value.Value is string pattern && NameTemplate.IsValid(pattern),
        _ => true,
    };

    /// <summary>Whether <c>TimestampType</c> can have the type.</summary>
    public static bool IsTimestamp(ITypeSymbol? type) =>
        type is { SpecialType: SpecialType.System_DateTime }
            or { Name: "DateTimeOffset", ContainingType: null, ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } };

    /// <summary>The value of a named argument, or <see langword="null"/> when it is not set or cannot be used.</summary>
    private static object? Argument(AttributeData attribute, string name, bool keepMissingType = false) =>
        Find(attribute, name, keepMissingType) is { } value && IsSupported(name, value) ? value.Value : null;

    private static SettingType? TypeArgument(AttributeData attribute, string name, IAssemblySymbol project, Func<ITypeSymbol, string> write, Func<ITypeSymbol, string> comparisonKey, bool isReferenced, bool reportsObsoleteTypes) =>
        Argument(attribute, name, isReferenced) is ITypeSymbol type
            ? SettingType.From(type, project, write, comparisonKey) with { IsReportedAsError = reportsObsoleteTypes && ObsoleteAttributes.IsErrorToUse(type) }
            : null;

    /// <summary>
    /// A named argument. One that does not compile counts as not set, so the Consumer sees only the compiler's own error
    /// for it, or for a type that does not exist only for the generator, what <see cref="UnseenTypeAnalyzer"/> reports.
    /// <paramref name="keepMissingType"/> is for an attribute where there is neither.
    /// </summary>
    private static TypedConstant? Find(AttributeData attribute, string name, bool keepMissingType = false)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == name
                && argument.Value.Kind != TypedConstantKind.Error
                && (keepMissingType || !(argument.Value.Value is ITypeSymbol type && TypeNames.HasMissingType(type))))
            {
                return argument.Value;
            }
        }

        return null;
    }
}

/// <summary>A type that a setting gives, or its built-in default.</summary>
/// <param name="Name">The type of the member, as the generated code writes it.</param>
/// <param name="ComparisonKey">What tells whether two settings give the same type; see <see cref="TypeNames.ComparisonKey"/>.</param>
/// <param name="KeyName">The same type without the nullable annotations of reference types; see <see cref="TypeNames.WithoutNullability"/>.</param>
/// <param name="DisplayName">The type as a message shows it.</param>
internal sealed record SettingType(string Name, string ComparisonKey, string KeyName, string DisplayName)
{
    /// <summary>What tells whether a signature with the type of the member is the same to C#. Unlike <see cref="ComparisonKey"/>, it always keeps <c>int</c> and <c>int?</c> apart.</summary>
    public string SignatureKey { get; init; } = ComparisonKey;

    /// <summary>The custom IDs under which the compiler reports every use of the type; see <see cref="ObsoleteAttributes.FindCustomIds"/>.</summary>
    public EquatableArray<string> CustomIds { get; init; }

    /// <summary>Whether the compiler reports an error on the setting itself because the type is obsolete, which generated code that uses the type would only repeat.</summary>
    public bool IsReportedAsError { get; init; }

    /// <summary>Whether it is, or is built from, a type with the <c>file</c> modifier, which generated code can never use.</summary>
    public bool IsFileLocal { get; init; }

    /// <summary>What limits where the type can be used; none when it is public.</summary>
    public EquatableArray<AccessLimit> AccessLimits { get; init; }

    /// <param name="type">The type the Consumer gives.</param>
    /// <param name="project">The assembly being compiled.</param>
    /// <param name="write">Writes the type of the member for it, which may be its nullable form.</param>
    /// <param name="comparisonKey">Gives its <see cref="ComparisonKey"/>.</param>
    public static SettingType From(ITypeSymbol type, IAssemblySymbol project, Func<ITypeSymbol, string> write, Func<ITypeSymbol, string> comparisonKey)
    {
        var name = write(type);
        var key = TypeNames.WithoutNullability(type);
        var signatureKey = TypeNames.ComparisonKey(type);

        // The nullable form of a value type is another type, so there the mark counts.
        var isNullableForm = !type.IsReferenceType && name.EndsWith("?", StringComparison.Ordinal) && !key.EndsWith("?", StringComparison.Ordinal);
        return new(name, comparisonKey(type), isNullableForm ? key + "?" : key, TypeNames.ForMessage(type))
        {
            SignatureKey = isNullableForm ? TypeNames.KeyOfNullable(signatureKey) : signatureKey,
            CustomIds = new([.. ObsoleteAttributes.FindCustomIds(type)]),
            IsFileLocal = TypeNames.NamedTypesIn(type).Any(named => named.IsFileLocal),
            AccessLimits = new([.. AccessLimit.FindAll(type, project)]),
        };
    }
}

/// <summary>An argument that is written but counts as not set.</summary>
/// <param name="Setting">The argument's name.</param>
/// <param name="MissingTypes">The types in its value that do not exist, or <see langword="null"/> when that is not what is wrong; see <see cref="TypeNames.MissingTypes"/>.</param>
internal sealed record UnusableSetting(string Setting, string? MissingTypes);

/// <summary>The place in the Consumer's code of one argument of <c>[Entity]</c>.</summary>
/// <param name="Setting">The argument's name.</param>
/// <param name="Location">The whole argument.</param>
internal sealed record SettingLocation(string Setting, LocationInfo Location);

/// <summary>An attribute argument with a value its setting cannot have. Not for a pipeline model, since it holds a <see cref="Microsoft.CodeAnalysis.Location"/>.</summary>
/// <param name="Setting">The argument's name.</param>
/// <param name="Detail">The part of the message that explains what is wrong with the argument, e.g. its value or what the project lacks for it.</param>
/// <param name="Location">The whole argument.</param>
internal sealed record InvalidSetting(string Setting, string Detail, Location Location)
{
    /// <summary>Why no generated member can have the type in <see cref="Detail"/>, for a setting that can have most types; see <see cref="UnusableType.FindReason"/>.</summary>
    public string? Reason { get; init; }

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
        _ when Reason is not null => entityName is null
            ? new(Diagnostics.UnusableDefaultMemberType, Location, Setting, Detail, Reason)
            : new(Diagnostics.UnusableMemberType, Location, entityName, Setting, Detail, Reason),
        _ when DeclaredSettings.IsNameSetting(Setting) => entityName is null
            ? new(Diagnostics.InvalidDefaultNameTemplate, Location, Setting, Detail)
            : new(Diagnostics.InvalidNameTemplate, Location, entityName, Setting, Detail),
        _ => throw new InvalidOperationException($"No diagnostic covers the setting {Setting}."),
    };
}
