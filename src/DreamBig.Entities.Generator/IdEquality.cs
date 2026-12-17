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

    /// <summary>The names of the generated methods and operators, as the Entity's members have them.</summary>
    private static readonly string[] MemberNames = ["Equals", "GetHashCode", WellKnownMemberNames.EqualityOperatorName, WellKnownMemberNames.InequalityOperatorName];

    /// <summary>What a message calls the members that can be in the way, in the order it lists them.</summary>
    private static readonly string[] MessageNames = ["Equals", "GetHashCode", "==", "!=", WellKnownMemberNames.EqualityOperatorName, WellKnownMemberNames.InequalityOperatorName];

    /// <summary>Whether the name is that of a generated operator. Beside that, only a method with another signature can have the name.</summary>
    public static bool IsOperatorName(string name) => name is WellKnownMemberNames.EqualityOperatorName or WellKnownMemberNames.InequalityOperatorName;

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
        };
    }

    /// <summary>
    /// What the Entity has without the generator that the generated equality would collide with or replace, as a message
    /// lists it: each of <c>Equals</c>, <c>GetHashCode</c>, <c>==</c> and <c>!=</c> that is there, its own or inherited,
    /// and whatever else of the Entity has the name of one. An overload with other parameters does not count, nor does an
    /// abstract override in a base class: it has no code to keep, and the generated method implements it. Any other
    /// abstract method of a base class does count. An inherited method that only has the name of an operator counts when
    /// it is virtual, abstract or an override.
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
                if (NameOf(member, entity) is not { } name
                    || !(isEntity || IsExplicit(member) || compilation.IsSymbolAccessibleWithin(member, entity, throughType: member.IsStatic ? null : entity)))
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

        return MessageNames.Where(found.Contains).Select(name => $"'{name}'")
            .Concat(entity.TypeParameters.Where(parameter => MemberNames.Contains(parameter.Name)).Select(parameter => $"the type parameter '{parameter.Name}'"))
            .Concat(MemberNames.Where(name => name == entity.Name).Select(name => $"the name '{name}'"));
    }

    /// <summary>What a message calls the member if it is in the way of a generated one, else <see langword="null"/>.</summary>
    private static string? NameOf(ISymbol member, INamedTypeSymbol entity)
    {
        if (member is not IMethodSymbol method)
        {
            // A property, field or type of that name leaves no room for the method. An operator hides an inherited one.
            return member.Name is "Equals" or "GetHashCode"
                || (IsOperatorName(member.Name) && SymbolEqualityComparer.Default.Equals(member.ContainingType, entity)) ? member.Name : null;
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

        // An operator is the Entity's own equality, also with "in" parameters. A method only counts if it clashes with the generated operator.
        bool ComparesEntities() =>
            method is { Arity: 0, Parameters.Length: 2 }
            && method.Parameters.All(parameter => IsEntity(parameter.Type))
            && (method.MethodKind == MethodKind.UserDefinedOperator
                || (method.Parameters.All(parameter => parameter.RefKind == RefKind.None) && !IsHiddenByOperator()));

        // The compiler lets an operator hide an inherited method, unless that could be overridden (CS0114, CS0533).
        bool IsHiddenByOperator() =>
            method is { IsVirtual: false, IsAbstract: false, IsOverride: false } && !SymbolEqualityComparer.Default.Equals(method.ContainingType, entity);

        bool IsEntity(ITypeSymbol type) => SymbolEqualityComparer.Default.Equals(type, entity);

        bool IsEquatableOfEntity(IMethodSymbol implemented) =>
            implemented.ContainingType is { Name: "IEquatable", TypeArguments.Length: 1, ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } }
            && IsEntity(implemented.ContainingType.TypeArguments[0]);
    }

    private static bool IsExplicit(ISymbol member) => member is IMethodSymbol { MethodKind: MethodKind.ExplicitInterfaceImplementation };
}
