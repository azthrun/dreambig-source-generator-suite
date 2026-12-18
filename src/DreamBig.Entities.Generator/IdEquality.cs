using Microsoft.CodeAnalysis;

namespace DreamBig.Entities.Generator;

/// <summary>The Id equality generated for an Entity: <c>IEquatable</c>, <c>Equals</c>, <c>GetHashCode</c>, <c>==</c> and <c>!=</c>.</summary>
/// <param name="EntityType">The Entity's type, as the generated code refers to it.</param>
/// <param name="IdType">The type of its Id, likewise.</param>
/// <param name="IdInterface">
/// The interface the Id is read through, likewise. Unlike the member, it is there when the Entity implements the
/// interface itself, and reading it gives no warning when the Consumer's own <c>Id</c> is obsolete.
/// </param>
/// <param name="ImplementedInterface">The <c>IEquatable</c> it implements, likewise.</param>
internal sealed record IdEquality(string EntityType, string IdType, string IdInterface, string ImplementedInterface)
{
    private const string Equatable = "global::System.IEquatable";

    /// <summary>Whether <see cref="IdType"/> has the nullability of an interface the Entity lists itself, so that it may not allow the default value.</summary>
    public bool IgnoresNullability { get; init; }

    /// <summary>
    /// The Entity's type with the nullability of the listed <c>IEquatable</c>, when that differs inside its type arguments,
    /// as in <c>Target&lt;T?&gt;</c>; else <see langword="null"/>. The public <c>Equals</c> does not implement that
    /// interface without a warning, so it needs a forwarder.
    /// </summary>
    public string? ForwardedType { get; init; }

    private static readonly string[] OperatorNames = [WellKnownMemberNames.EqualityOperatorName, WellKnownMemberNames.InequalityOperatorName];

    /// <summary>The names of the generated methods and operators, as the Entity's members have them.</summary>
    private static readonly string[] MemberNames = ["Equals", "GetHashCode", .. OperatorNames];

    /// <summary>What a message calls the members that can be in the way, in the order it lists them.</summary>
    private static readonly string[] MessageNames = ["Equals", "GetHashCode", "==", "!=", .. OperatorNames];

    /// <summary>Whether the name is that of a generated operator. Beside that, only a method with another signature can have the name.</summary>
    public static bool IsOperatorName(string name) => OperatorNames.Contains(name);

    /// <summary>
    /// Decides whether the Entity gets Id equality: only the root of a hierarchy does. The settings of an Entity below it
    /// are checked against the root's by <see cref="InheritedGroups.FindProblems"/>.
    /// </summary>
    /// <param name="target">The Entity.</param>
    /// <param name="settings">Its effective settings.</param>
    /// <param name="identity">Its Identity Member group, or <see langword="null"/> when that is off or inherited.</param>
    /// <param name="problems">Gets what to report when the Entity asks for an equality it cannot have.</param>
    public static IdEquality? Resolve(EntityTarget target, EntitySettings settings, MemberGroup? identity, ICollection<EntityProblem> problems)
    {
        var isRoot = target.Bases.IsEmpty;

        // Below a root, only the Entity's own setting is at fault: the root is where the Entity defaults are reported.
        var isOn = isRoot ? settings.UseIdEquality : target.IsRecord && target.Settings.UseIdEquality is true;
        if (!isOn)
        {
            return null;
        }

        // The Entity's name when the setting comes from the Entity defaults, which are fine for other Entities.
        var location = target.LocationOf(DeclaredSettings.UseIdEqualitySetting);
        if (target.IsRecord)
        {
            problems.Add(new(Diagnostics.IdEqualityOnRecord, location, target.DisplayName));
        }

        if (isRoot && settings.IdType is null)
        {
            problems.Add(new(Diagnostics.IdEqualityWithoutIdentity, location, target.DisplayName));
        }

        if (target.IsRecord || identity is null)
        {
            return null;
        }

        if (!target.EqualityObstacles.IsEmpty)
        {
            problems.Add(new(Diagnostics.EqualityAlreadyDeclared, location, target.DisplayName, string.Join(", ", target.EqualityObstacles)));
            return null;
        }

        // Without the interface the Id itself is an error, which is already reported.
        if (!identity.ImplementsInterface)
        {
            return null;
        }

        var equatable = target.FindListed($"{Equatable}<{target.TypeName}>")?.TypeArgument ?? target.TypeName;
        return new(target.TypeName, identity.TypeArgument, identity.ImplementedInterface, $"{Equatable}<{equatable}>")
        {
            IgnoresNullability = identity.TypeArgument != settings.IdType?.Name,

            // The parameter of Equals is nullable anyway, so a "?" on the Entity itself makes no difference.
            ForwardedType = equatable.TrimEnd('?') is var listed && listed != target.TypeName ? listed : null,
        };
    }

    /// <summary>
    /// What the Entity has without the generator that the generated equality would collide with or replace, as a message
    /// lists it: each of <c>Equals</c>, <c>GetHashCode</c>, <c>==</c> and <c>!=</c> that is there, its own or inherited,
    /// and whatever else of the Entity has the name of one. An overload with other parameters does not count, nor does an
    /// abstract override in a base class: it has no code to keep, and the generated method implements it. Any other
    /// abstract method of a base class does count. An inherited member that only has the name of an operator counts when
    /// an operator cannot hide it: see <see cref="FindOperatorObstacle"/>.
    /// </summary>
    public static IEnumerable<string> FindObstacles(INamedTypeSymbol entity, Compilation compilation, CancellationToken cancellationToken)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        var abstractMethods = new HashSet<string>(StringComparer.Ordinal);
        for (var type = entity; type is not null && type.SpecialType != SpecialType.System_Object; type = type.BaseType)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var isEntity = SymbolEqualityComparer.Default.Equals(type, entity);
            foreach (var member in type.GetMembers())
            {
                if (IsOperatorName(member.Name)
                    || NameOf(member, entity) is not { } name
                    || !(isEntity || IsExplicit(member) || IsAccessible(member, entity, compilation)))
                {
                    continue;
                }

                // What an abstract override hides further up cannot be reached, so it is no code to keep either.
                var isOverride = member is IMethodSymbol { IsOverride: true };
                if (!isEntity && isOverride && member.IsAbstract)
                {
                    abstractMethods.Add(name);
                }
                else if (!isOverride || !abstractMethods.Contains(name))
                {
                    found.Add(name);
                }
            }
        }

        foreach (var operatorName in OperatorNames)
        {
            if (FindOperatorObstacle(operatorName, entity, compilation, cancellationToken) is { } name)
            {
                found.Add(name);
            }
        }

        return MessageNames.Where(found.Contains).Select(name => $"'{name}'")
            .Concat(entity.TypeParameters.Where(parameter => MemberNames.Contains(parameter.Name)).Select(parameter => $"the type parameter '{parameter.Name}'"))
            .Concat(MemberNames.Where(name => name == entity.Name).Select(name => $"the name '{name}'"));
    }

    /// <summary>
    /// What a message calls the member that is in the way of a generated operator, or <see langword="null"/>. As for the
    /// compiler, only the nearest type with a member that the operator would hide decides: that one hides those further up.
    /// </summary>
    private static string? FindOperatorObstacle(string operatorName, INamedTypeSymbol entity, Compilation compilation, CancellationToken cancellationToken)
    {
        for (var type = entity; type is not null; type = type.BaseType)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var isEntity = SymbolEqualityComparer.Default.Equals(type, entity);

            // An inherited generic type has another arity than the operator, so neither hides the other.
            var nearest = type.GetMembers(operatorName)
                .Where(member => NameOf(member, entity) is not null
                    && (isEntity || (member is not INamedTypeSymbol { Arity: > 0 } && IsAccessible(member, entity, compilation))))
                .ToList();
            if (nearest.Count > 0)
            {
                return nearest.Where(member => isEntity || !CanBeHiddenByOperator(member)).Select(member => NameOf(member, entity)).FirstOrDefault();
            }
        }

        return null;
    }

    /// <summary>
    /// The compiler lets an operator hide an inherited member, unless that is abstract (CS0533) or a method that could be
    /// overridden (CS0114). A nested type can be hidden also when it is abstract.
    /// </summary>
    private static bool CanBeHiddenByOperator(ISymbol inherited) => inherited switch
    {
        IMethodSymbol method => method is { IsVirtual: false, IsAbstract: false, IsOverride: false },
        INamedTypeSymbol => true,
        _ => !inherited.IsAbstract,
    };

    private static bool IsAccessible(ISymbol inherited, INamedTypeSymbol entity, Compilation compilation) =>
        compilation.IsSymbolAccessibleWithin(inherited, entity, throughType: inherited.IsStatic ? null : entity);

    /// <summary>
    /// What a message calls the member if it has the name, and for a method the signature, of a generated one, else
    /// <see langword="null"/>.
    /// </summary>
    private static string? NameOf(ISymbol member, INamedTypeSymbol entity)
    {
        if (member is not IMethodSymbol method)
        {
            // A property, field, event or type of that name leaves no room for the method.
            return MemberNames.Contains(member.Name) ? member.Name : null;
        }

        if (IsExplicit(method))
        {
            return method.ExplicitInterfaceImplementations.Any(IsEquatableOfEntity) ? "Equals" : null;
        }

        return method switch
        {
            { Name: "GetHashCode", Arity: 0, Parameters.Length: 0 } => "GetHashCode",
            { Name: "Equals", Arity: 0, Parameters.Length: 1 }
                when method.Parameters[0] is { RefKind: RefKind.None, Type: var type } && (type.SpecialType == SpecialType.System_Object || type.TypeKind == TypeKind.Dynamic || IsEntity(type)) => "Equals",
            { Name: WellKnownMemberNames.EqualityOperatorName } when ComparesEntities() => "==",
            { Name: WellKnownMemberNames.InequalityOperatorName } when ComparesEntities() => "!=",
            _ => null,
        };

        // An operator is the Entity's own equality, also with "in" parameters. A method needs the signature of the generated operator.
        bool ComparesEntities() =>
            method is { Arity: 0, Parameters.Length: 2 }
            && method.Parameters.All(parameter => IsEntity(parameter.Type))
            && (method.MethodKind == MethodKind.UserDefinedOperator
                || method.Parameters.All(parameter => parameter.RefKind == RefKind.None));

        bool IsEntity(ITypeSymbol type) => SymbolEqualityComparer.Default.Equals(type, entity);

        bool IsEquatableOfEntity(IMethodSymbol implemented) =>
            implemented.ContainingType is { Name: "IEquatable", TypeArguments.Length: 1, ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } }
            && IsEntity(implemented.ContainingType.TypeArguments[0]);
    }

    private static bool IsExplicit(ISymbol member) => member is IMethodSymbol { MethodKind: MethodKind.ExplicitInterfaceImplementation };
}
