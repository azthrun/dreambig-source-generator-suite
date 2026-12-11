using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace DreamBig.Entities.Generator;

/// <summary>A reason the generator cannot extend an Entity, kept as data in the pipeline model and reported from it.</summary>
/// <param name="DiagnosticId">The ID of the diagnostic to report, one of <see cref="Diagnostics"/>.</param>
/// <param name="Location">Where to report it.</param>
/// <param name="Arguments">The message arguments.</param>
internal sealed record EntityProblem(string DiagnosticId, LocationInfo Location, EquatableArray<string> Arguments)
{
    public EntityProblem(DiagnosticDescriptor descriptor, Location location, params string[] arguments)
        : this(descriptor.Id, LocationInfo.From(location), new([.. arguments]))
    {
    }

    public Diagnostic ToDiagnostic() => Diagnostic.Create(Diagnostics.ById(DiagnosticId), Location.ToLocation(), [.. Arguments]);
}

/// <summary>A value-equatable stand-in for <see cref="Microsoft.CodeAnalysis.Location"/>, which holds its syntax tree.</summary>
internal sealed record LocationInfo(string FilePath, TextSpan Span, LinePositionSpan LineSpan)
{
    public static LocationInfo From(Location location) =>
        new(location.SourceTree?.FilePath ?? string.Empty, location.SourceSpan, location.GetLineSpan().Span);

    public Location ToLocation() => Location.Create(FilePath, Span, LineSpan);
}
