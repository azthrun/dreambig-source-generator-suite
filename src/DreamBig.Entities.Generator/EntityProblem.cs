using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace DreamBig.Entities.Generator;

/// <summary>A reason the generator cannot extend an Entity, or use the Entity defaults, kept as data in the pipeline model and reported from it.</summary>
/// <param name="DescriptorIndex">The index in <see cref="Diagnostics.All"/> of the descriptor to report.</param>
/// <param name="Location">Where to report it.</param>
/// <param name="Arguments">The message arguments.</param>
internal sealed record EntityProblem(int DescriptorIndex, LocationInfo Location, EquatableArray<string> Arguments)
{
    public EntityProblem(DiagnosticDescriptor descriptor, Location location, params string[] arguments)
        : this(IndexOf(descriptor), LocationInfo.From(location), new([.. arguments]))
    {
    }

    public Diagnostic ToDiagnostic() => Diagnostic.Create(Diagnostics.All[DescriptorIndex], Location.ToLocation(), [.. Arguments]);

    private static int IndexOf(DiagnosticDescriptor descriptor)
    {
        var index = Diagnostics.All.IndexOf(descriptor);
        return index >= 0
            ? index
            : throw new ArgumentException($"Descriptor {descriptor.Id} is missing from Diagnostics.All.", nameof(descriptor));
    }
}

/// <summary>A value-equatable stand-in for <see cref="Microsoft.CodeAnalysis.Location"/>, which holds its syntax tree.</summary>
internal sealed record LocationInfo(string FilePath, TextSpan Span, LinePositionSpan LineSpan)
{
    public static LocationInfo From(Location location) =>
        new(location.SourceTree?.FilePath ?? string.Empty, location.SourceSpan, location.GetLineSpan().Span);

    public Location ToLocation() => Location.Create(FilePath, Span, LineSpan);
}
