namespace DreamBig.Entities.Generator;

/// <summary>A Member group: the interface that exposes it, as implemented by the Entity, and its members.</summary>
/// <param name="Interface">The interface's name, <c>global::</c>-qualified, without type parameters.</param>
/// <param name="TypeParameter">The interface's type parameter, for the <c>cref</c> in each member's docs.</param>
/// <param name="TypeArgument">The type argument the Entity implements the interface with, <c>global::</c>-qualified.</param>
/// <param name="Members">The group's members, in the order they are emitted.</param>
internal sealed record MemberGroup(string Interface, string TypeParameter, string TypeArgument, EquatableArray<MemberSpec> Members)
{
    /// <summary>Whether the Entity implements the interface: not when a member it already has cannot stand in for the group's own.</summary>
    public bool ImplementsInterface { get; init; } = true;
}

/// <summary>One member of a Member group: its docs, its type, and its names on the interface and on the Entity.</summary>
/// <param name="Summary">The XML doc summary: what the member holds.</param>
/// <param name="SetBy">The start of the XML doc remarks: who sets the member.</param>
/// <param name="Type">The member's type, <c>global::</c>-qualified.</param>
/// <param name="InterfaceName">The name of the interface's member that exposes it.</param>
/// <param name="Name">The member's name on the Entity, keywords escaped.</param>
internal sealed record MemberSpec(string Summary, string SetBy, string Type, string InterfaceName, string Name)
{
    /// <summary>Whether the generator declares the member: not when the Entity already has it.</summary>
    public bool IsGenerated { get; init; } = true;

    /// <summary>Whether the interface needs an explicit implementation to reach the member.</summary>
    public bool NeedsForwarder { get; init; } = Name != InterfaceName;

    /// <summary>Whether the member's type differs from <see cref="Type"/> in its nullable annotation, which the forwarder then has to ignore.</summary>
    public bool IgnoresNullability { get; init; }
}
