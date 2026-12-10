namespace RepoTooling.NewProduct;

public static partial class ProductTemplate
{
    /// <summary>
    /// The generator project: an example incremental pipeline (<c>ForAttributeWithMetadataName</c>, value-equatable model),
    /// its generated-code conventions, the example diagnostic, and analyzer release tracking.
    /// </summary>
    private static IEnumerable<ScaffoldFile> GeneratorFiles(ProductRequest request, string generatorClass)
    {
        var n = request.Name;
        var code = request.ShortCode;
        var diagnosticId = ExampleDiagnosticId(request);
        var dir = $"src/{n}.Generator";

        yield return new($"{dir}/{n}.Generator.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
            </Project>

            """);

        yield return new($"{dir}/{generatorClass}.cs", $$"""
            using System.Text;
            using Microsoft.CodeAnalysis;
            using Microsoft.CodeAnalysis.CSharp;
            using Microsoft.CodeAnalysis.Text;

            namespace {{n}}.Generator;

            /// <summary>
            /// The {{n}} source generator. Placeholder: gives each partial class or record class marked with <c>[Example]</c> a
            /// <c>Describe()</c> method. Replace it with the Product's real pipeline, keeping its shape: incremental only,
            /// <c>ForAttributeWithMetadataName</c>, a value-equatable model, and diagnostics reported from that model.
            /// </summary>
            [Generator(LanguageNames.CSharp)]
            public sealed class {{generatorClass}} : IIncrementalGenerator
            {
                /// <summary>Tracking name of the step that turns marked classes into models; the caching test asserts on it.</summary>
                public const string TargetsStep = "ExampleTargets";

                private const string AttributeMetadataName = "{{n}}.ExampleAttribute";

                /// <inheritdoc />
                public void Initialize(IncrementalGeneratorInitializationContext context)
                {
                    var targets = context.SyntaxProvider
                        .ForAttributeWithMetadataName(
                            AttributeMetadataName,
                            // Classes and record classes (`record` / `record class`); [Example] cannot target structs.
                            static (node, _) => node.IsKind(SyntaxKind.ClassDeclaration) || node.IsKind(SyntaxKind.RecordDeclaration),
                            static (attributeContext, _) => ExampleTarget.From(attributeContext))
                        .WithTrackingName(TargetsStep);

                    context.RegisterSourceOutput(targets, static (production, target) => Emit(production, target));
                }

                private static void Emit(SourceProductionContext context, ExampleTarget target)
                {
                    if (!target.IsPartialTopLevel)
                    {
                        context.ReportDiagnostic(Diagnostic.Create(Diagnostics.ExampleTargetMustBePartial, target.Location.ToLocation(), target.Name));
                        return;
                    }

                    context.AddSource(target.HintName, SourceText.From(ExampleSource.Render(target), Encoding.UTF8));
                }
            }

            """);

        yield return new($"{dir}/ExampleTarget.cs", $$"""
            using Microsoft.CodeAnalysis;
            using Microsoft.CodeAnalysis.CSharp;
            using Microsoft.CodeAnalysis.CSharp.Syntax;
            using Microsoft.CodeAnalysis.Text;

            namespace {{n}}.Generator;

            /// <summary>
            /// Pipeline model for one marked class or record class. Holds only value-equatable data (strings, booleans, spans), never symbols,
            /// syntax nodes, or a <see cref="Microsoft.CodeAnalysis.Location"/>, so an unchanged class stays cached across edits.
            /// </summary>
            /// <param name="Namespace">Containing namespace, or <see langword="null"/> for the global namespace.</param>
            /// <param name="Keyword">Declaration keyword for the generated part: <c>class</c>, or <c>record</c> for a record class.</param>
            /// <param name="Name">Simple type name, e.g. <c>Target</c>.</param>
            /// <param name="Declaration">Name as declared, with type parameters, e.g. <c>Target&lt;T&gt;</c>.</param>
            /// <param name="HintName">Generated file name, <c>&lt;TypeName&gt;.{{code}}.g.cs</c> with the namespace-qualified metadata name.</param>
            /// <param name="IsPartialTopLevel">Whether the generator can extend the class.</param>
            /// <param name="Location">Where to report a diagnostic about the class.</param>
            internal sealed record ExampleTarget(
                string? Namespace,
                string Keyword,
                string Name,
                string Declaration,
                string HintName,
                bool IsPartialTopLevel,
                LocationInfo Location)
            {
                /// <summary>
                /// Namespace display without keyword escaping: <c>namespace @class;</c> must give the hint name
                /// <c>class.Target...</c>, since <c>@</c> is not allowed in a hint name.
                /// </summary>
                private static readonly SymbolDisplayFormat HintNamespaceFormat =
                    new(typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces);

                public static ExampleTarget From(GeneratorAttributeSyntaxContext context)
                {
                    var symbol = (INamedTypeSymbol)context.TargetSymbol;
                    var syntax = (TypeDeclarationSyntax)context.TargetNode;
                    var global = symbol.ContainingNamespace.IsGlobalNamespace;

                    // Escaped (`@class`) for the generated `namespace` line, unescaped for the hint name.
                    var ns = global ? null : symbol.ContainingNamespace.ToDisplayString();
                    var qualified = global ? symbol.MetadataName : $"{symbol.ContainingNamespace.ToDisplayString(HintNamespaceFormat)}.{symbol.MetadataName}";

                    return new ExampleTarget(
                        ns,
                        syntax is RecordDeclarationSyntax ? "record" : "class",
                        symbol.Name,
                        symbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                        $"{qualified}.{{code}}.g.cs",
                        syntax.Modifiers.Any(SyntaxKind.PartialKeyword) && symbol.ContainingType is null,
                        LocationInfo.From(syntax.Identifier.GetLocation()));
                }
            }

            /// <summary>A value-equatable stand-in for <see cref="Microsoft.CodeAnalysis.Location"/>, which holds its syntax tree.</summary>
            internal sealed record LocationInfo(string FilePath, TextSpan Span, LinePositionSpan LineSpan)
            {
                public static LocationInfo From(Location location) =>
                    new(location.SourceTree?.FilePath ?? string.Empty, location.SourceSpan, location.GetLineSpan().Span);

                public Location ToLocation() => Location.Create(FilePath, Span, LineSpan);
            }

            """);

        yield return new($"{dir}/ExampleSource.cs", $$$""""
            using System.Reflection;
            using System.Text;

            namespace {{{n}}}.Generator;

            /// <summary>
            /// Renders the generated file for one <see cref="ExampleTarget"/>. Every generated file starts with the
            /// <c>&lt;auto-generated/&gt;</c> header and <c>#nullable enable</c>, carries <c>[GeneratedCode]</c>, and
            /// <c>global::</c>-qualifies every type it references. <c>[GeneratedCode]</c> goes on each emitted member when the
            /// generator extends a Consumer's partial type (marking the type would mark the Consumer's hand-written members as
            /// generated too, so analyzers would skip them); it goes on the type only when the generator wholly owns that type.
            /// </summary>
            internal static class ExampleSource
            {
                private const string Product = "{{{n}}}";

                /// <summary>The Product version without build metadata, as stamped into <c>[GeneratedCode]</c>.</summary>
                private static readonly string Version = typeof(ExampleSource).Assembly
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

                public static string Render(ExampleTarget target)
                {
                    var type = $$"""
                        partial {{target.Keyword}} {{target.Declaration}}
                        {
                            /// <summary>Describes this class. Generated by {{Product}}.</summary>
                            [global::System.CodeDom.Compiler.GeneratedCode("{{Product}}", "{{Version}}")]
                            public static string Describe() => "{{target.Name}} is marked with [Example].";
                        }
                        """;

                    var source = new StringBuilder("// <auto-generated/>\n#nullable enable\n\n");
                    var indent = string.Empty;
                    if (target.Namespace is not null)
                    {
                        source.Append("namespace ").Append(target.Namespace).Append("\n{\n");
                        indent = "    ";
                    }

                    foreach (var line in type.Split('\n'))
                    {
                        var text = line.TrimEnd('\r');
                        source.Append(text.Length == 0 ? string.Empty : indent).Append(text).Append('\n');
                    }

                    if (target.Namespace is not null)
                    {
                        source.Append("}\n");
                    }

                    return source.ToString();
                }
            }

            """");

        yield return new($"{dir}/Diagnostics.cs", $$"""
            using Microsoft.CodeAnalysis;

            namespace {{n}}.Generator;

            /// <summary>
            /// Every diagnostic the generator reports. IDs are <c>DB{{code}}</c> plus three digits; each one is listed in
            /// <c>AnalyzerReleases.Unshipped.md</c> and documented on its help-link page in the Product's <c>diagnostics/</c> folder.
            /// </summary>
            internal static class Diagnostics
            {
                private const string HelpLinkBase = "{{RepositoryUrl}}/blob/main/src/{{n}}/diagnostics/";

                public static readonly DiagnosticDescriptor ExampleTargetMustBePartial = new(
                    id: "{{diagnosticId}}",
                    title: "Class marked with [Example] must be partial and top-level",
                    messageFormat: "Class '{0}' is marked with [Example] but is not a partial top-level class, so {{n}} cannot extend it",
                    category: "Usage",
                    defaultSeverity: DiagnosticSeverity.Error,
                    isEnabledByDefault: true,
                    description: "{{n}} adds members to classes marked with [Example], so each must be declared partial and not be nested in another type.",
                    helpLinkUri: HelpLinkBase + "{{diagnosticId}}.md");
            }

            """);

        yield return new($"{dir}/AnalyzerReleases.Shipped.md", """
            ; Shipped analyzer releases
            ; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

            """);

        yield return new($"{dir}/AnalyzerReleases.Unshipped.md", $"""
            ; Unshipped analyzer release
            ; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

            ### New Rules

            Rule ID | Category | Severity | Notes
            --------|----------|----------|-------
            {diagnosticId} | Usage | Error | Diagnostics

            """);

        yield return new($"src/{n}/diagnostics/{diagnosticId}.md", $"""
            # {diagnosticId}: Class marked with [Example] must be partial and top-level

            | Property | Value |
            | --- | --- |
            | Severity | Error |
            | Category | Usage |
            | Product | {n} |

            ## Cause

            A class (or record class) marked with `[Example]` is not declared `partial`, or is nested inside another type.

            ## Rule description

            {n} adds members to every class marked with `[Example]` by generating another part of that class. That is only possible when the class is declared `partial` and is not nested in another type.

            ## How to fix

            Declare the class `partial` and move it out of its containing type.

            ```csharp
            [Example]
            public partial class Target;
            ```

            """);
    }
}
