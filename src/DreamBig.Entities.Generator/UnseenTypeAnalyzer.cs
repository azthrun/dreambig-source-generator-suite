using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DreamBig.Entities.Generator;

/// <summary>
/// Reports what the generator could not: an Entity with a type that another source generator emits, or that is found only
/// through a global using it emits. Generators cannot see each other's output, but an analyzer sees all of it (ADR 0012).
/// A type that is still missing here is the compiler's to report.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnseenTypeAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        [Diagnostics.MemberHasAnotherType, Diagnostics.MemberNeedsUnseenUsing, Diagnostics.UnseenSettingType, Diagnostics.UnseenDefaultSettingType];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();

        // The generator reports on an Entity in a generated file too.
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.RegisterCompilationStartAction(static start =>
        {
            // The Entities that rely on the Entity defaults each have the comment, but the setting is one mistake.
            var reportedDefaults = new ConcurrentDictionary<string, bool>(StringComparer.Ordinal);
            start.RegisterSymbolAction(symbol => Analyze(symbol, reportedDefaults), SymbolKind.NamedType);
        });
    }

    private static void Analyze(SymbolAnalysisContext context, ConcurrentDictionary<string, bool> reportedDefaults)
    {
        var entity = (INamedTypeSymbol)context.Symbol;
        if (BaseEntity.FindAttribute(entity) is not { ApplicationSyntaxReference: { } reference } attribute)
        {
            return;
        }

        var unseenTypes = entity.DeclaringSyntaxReferences.SelectMany(part => UnseenType.FindAll(part.GetSyntax(context.CancellationToken)));
        foreach (var unseen in unseenTypes)
        {
            if (unseen.Owner == UnseenTypeOwner.Member)
            {
                AnalyzeMember(context, entity, reference, unseen);
            }
            else if (FindEmittedType(attribute, unseen.Name) is { } type)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Diagnostics.UnseenSettingType,
                    DeclaredSettings.LocationOf(attribute, unseen.Name, context.CancellationToken),
                    [entity.ToDisplayString(), .. MessageArguments(unseen, type, context.Compilation)]));
            }
            else if (!HasSetting(attribute, unseen.Name)
                && BaseEntity.FindDefaultsAttribute(context.Compilation.Assembly) is { } defaults
                && FindEmittedType(defaults, unseen.Name) is { } defaultType
                && reportedDefaults.TryAdd(unseen.Name, true))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Diagnostics.UnseenDefaultSettingType,
                    DeclaredSettings.LocationOf(defaults, unseen.Name, context.CancellationToken),
                    [.. MessageArguments(unseen, defaultType, context.Compilation)]));
            }
        }
    }

    private static bool HasSetting(AttributeData attribute, string setting) => attribute.NamedArguments.Any(argument => argument.Key == setting);

    /// <summary>The type of a setting that the generator did not see, or <see langword="null"/> when it is still missing or the attribute does not have the setting.</summary>
    private static ITypeSymbol? FindEmittedType(AttributeData attribute, string setting) =>
        attribute.NamedArguments.FirstOrDefault(argument => argument.Key == setting).Value is { Kind: TypedConstantKind.Type, Value: ITypeSymbol type } && !TypeNames.HasMissingType(type)
            ? type
            : null;

    private static IEnumerable<string> MessageArguments(UnseenType setting, ITypeSymbol type, Compilation compilation)
    {
        // The generator sees a type from a library, so only a global using can be missing. One from the project may be
        // emitted or not: nothing in the final compilation tells.
        var needsUsing = TypeNames.NamedTypesIn(type).All(named => !SymbolEqualityComparer.Default.Equals(named.ContainingAssembly, compilation.Assembly));

        // The setting can ask for the type that is used without it. The Actor members are nullable whatever it says.
        var isSameType = ConsumerMember.IsSameType(type, setting.GeneratedType)
            || (setting.Name == DeclaredSettings.ActorTypeSetting && TypeNames.Nullable(type) == setting.GeneratedType);
        var isTimestamp = setting.Name == DeclaredSettings.TimestampTypeSetting;
        return
        [
            setting.Name,
            TypeNames.ForMessage(type),
            isSameType ? "ignores the setting" : $"uses '{TypeNames.ForMessage(setting.GeneratedType)}' instead",
            needsUsing ? "global using" : "type or global using",
            isTimestamp && !DeclaredSettings.IsTimestamp(type) ? "use System.DateTimeOffset or System.DateTime"
                : isTimestamp || needsUsing ? Diagnostics.GlobalUsingAdvice
                : $"declare the type in your project or in an assembly it references; for a global using, {Diagnostics.GlobalUsingAdvice}; or use another type",
        ];
    }

    private static void AnalyzeMember(SymbolAnalysisContext context, INamedTypeSymbol entity, SyntaxReference attribute, UnseenType unseen)
    {
        var member = ConsumerMember.Find(entity, unseen.Name, context.Compilation);
        var type = member switch
        {
            IPropertySymbol property => property.Type,
            IFieldSymbol field => field.Type,
            _ => null,
        };
        if (member is null || type is null || TypeNames.HasMissingType(type) || Implements(entity, unseen, context.Compilation))
        {
            return;
        }

        // The same place as the generator's own DBENT009.
        var isInProject = SymbolEqualityComparer.Default.Equals(member.ContainingAssembly, context.Compilation.Assembly);
        var location = isInProject ? member.Locations.FirstOrDefault(candidate => candidate.IsInSource) : null;
        location ??= attribute.GetSyntax(context.CancellationToken).FirstAncestorOrSelf<TypeDeclarationSyntax>()!.Identifier.GetLocation();
        var typeName = TypeNames.ForMessage(TypeNames.Display(type));

        // The generator sees the type of its own member, so when this is the same one, it only missed a global using.
        context.ReportDiagnostic(ConsumerMember.IsSameType(type, unseen.GeneratedType)
            ? Diagnostic.Create(Diagnostics.MemberNeedsUnseenUsing, location, entity.ToDisplayString(), member.Name, typeName)
            : Diagnostic.Create(Diagnostics.MemberHasAnotherType, location, entity.ToDisplayString(), member.Name, typeName, TypeNames.ForMessage(unseen.GeneratedType)));
    }

    /// <summary>
    /// Whether the Entity has the interface without the generator, and each of its members is an explicit implementation on
    /// the Entity itself or the member that the Member group's name means there. Any other implementation, such as that of
    /// a base class, can hold other data. An interface that the Entity only lists is the compiler's error, which does not say why.
    /// </summary>
    private static bool Implements(INamedTypeSymbol entity, UnseenType unseen, Compilation compilation)
    {
        var renamed = unseen.RenamedMembers?.Split(' ') ?? [];
        return entity.AllInterfaces.Any(candidate => TypeNames.ComparisonKey(candidate) == unseen.Interface
            && candidate.GetMembers().All(member => entity.FindImplementationForInterfaceMember(member) is { } implementation
                && (member is not IPropertySymbol || IsOwn(member.Name, implementation))));

        // An implementation that is not explicit has the interface member's name, so it is never a renamed member.
        bool IsOwn(string name, ISymbol implementation) =>
            implementation is IPropertySymbol { ExplicitInterfaceImplementations.IsEmpty: false }
                ? SymbolEqualityComparer.Default.Equals(implementation.ContainingType, entity)
                : !renamed.Contains(name) && SymbolEqualityComparer.Default.Equals(implementation, ConsumerMember.Find(entity, name, compilation));
    }
}
