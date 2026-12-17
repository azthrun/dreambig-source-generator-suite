using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace DreamBig.Entities.Tests;

/// <summary>
/// What the Consumer sees when a type comes from another source generator: the Product's generator runs next to a second
/// real one, and its analyzer over the result, as in a build.
/// </summary>
public class UnseenTypeAnalyzerTests
{
    private const string Emitted = "public class Gen; namespace Other { public class Nested<T>; }";

    /// <summary>
    /// The member of the project or of a library's generic base class costs the Entity the interface, so it is reported
    /// like any other member of another type.
    /// </summary>
    [Theory]
    [InlineData("[Entity] public partial class Dog { public Gen? Id { get; set; } }", "Id", "Gen?", "System.Guid", "IHasId")]
    [InlineData("[Entity] public partial class Dog { public Gen? Id; }", "Id", "Gen?", "System.Guid", "IHasId")]
    [InlineData("[Entity] public partial class Dog { public Gen? Id { get; } }", "Id", "Gen?", "System.Guid", "IHasId")]
    [InlineData("[Entity] public partial class Dog { public System.Collections.Generic.List<Gen>? Id { get; set; } }", "Id", "System.Collections.Generic.List<Gen>?", "System.Guid", "IHasId")]
    [InlineData("[Entity] public partial class Dog { public Other.Nested<int>? Id { get; set; } }", "Id", "Other.Nested<int>?", "System.Guid", "IHasId")]
    [InlineData("[Entity] public partial class Dog { public Gen? CreatedBy { get; set; } }", "CreatedBy", "Gen?", "string?", "IActorStamped")]
    [InlineData("[Entity(UseSoftDelete = true)] public partial class Dog { public Gen? IsDeleted { get; set; } }", "IsDeleted", "Gen?", "bool", "ISoftDeletable")]
    [InlineData("[Entity(UseSoftDelete = true, ActorType = typeof(int))] public partial class Dog { public Gen? DeletedBy { get; set; } }", "DeletedBy", "Gen?", "int?", "IDeletionActorStamped")]
    [InlineData("[Entity(UseIdEquality = true)] public partial class Dog { public Gen? Id { get; set; } }", "Id", "Gen?", "System.Guid", "IHasId")]
    [InlineData("[Entity(IdName = \"class\")] public partial class Dog { public Gen? @class { get; set; } }", "@class", "Gen?", "System.Guid", "IHasId")]
    [InlineData("public class Plain { public Gen? Id { get; set; } } [Entity] public partial class Dog : Plain;", "Id", "Gen?", "System.Guid", "IHasId")]
    [InlineData("[Entity] public partial class Dog : ThatBase<Gen>;", "Dog", "Gen?", "System.Guid", "IHasId")]
    [InlineData("namespace Shop { public partial class Outer { [Entity] public partial class Dog { public Gen? Id { get; set; } } } }", "Id", "Gen?", "System.Guid", "IHasId")]
    public void A_member_of_a_type_from_another_generator_is_reported(string entity, string reportedOn, string type, string generatedType, string lostInterface)
    {
        foreach (var (source, output, diagnostics) in RunWithEmitted(entity))
        {
            var diagnostic = Assert.Single(diagnostics);
            AssertReported(diagnostic, "DBENT009", source, reportedOn);
            Assert.Contains($"of type '{type}', but the generated member of that name has type '{generatedType}'", Message(diagnostic), StringComparison.Ordinal);
            Assert.Empty(GeneratorHarness.Problems(output));
            Assert.DoesNotContain(output.GetSymbolsWithName("Dog", cancellationToken: TestContext.Current.CancellationToken).OfType<INamedTypeSymbol>().Single().AllInterfaces, candidate => candidate.Name == lostInterface);

            // When nothing emits the type, the compiler's error is the only one.
            var (missing, missingDiagnostics) = GeneratorHarness.RunWithAnalyzer(Compile(source));
            Assert.Empty(missingDiagnostics);
            Assert.Equal(["CS0246"], GeneratorHarness.Problems(missing).Select(problem => problem.Id).Distinct());
        }
    }

    /// <summary>A member or setting that decides nothing about the generated members gives nothing to report.</summary>
    [Theory]
    [InlineData("[Entity(UseId = false)] public partial class Dog { public Gen? Id { get; set; } }")]
    [InlineData("[Entity] public partial class Dog { public Gen? Other { get; set; } }")]
    [InlineData("[Entity(UseId = false, IdType = typeof(Gen))] public partial class Dog;")]
    [InlineData("[assembly: EntityDefaults(IdType = typeof(Gen))] [Entity(IdType = typeof(long))] public partial class Dog;")]
    public void A_type_from_another_generator_that_is_in_the_way_of_nothing_is_not_reported(string entity)
    {
        foreach (var (_, output, diagnostics) in RunWithEmitted(entity))
        {
            Assert.Empty(diagnostics);
            Assert.Empty(GeneratorHarness.Problems(output));
        }
    }

    /// <summary>An Entity that implements the interface's member itself needs nothing from its own member of that name.</summary>
    [Fact]
    public void A_member_is_not_reported_when_the_Entity_implements_the_interface_explicitly()
    {
        foreach (var (_, output, diagnostics) in RunWithEmitted("[Entity] public partial class Dog { public Gen? Id { get; set; } System.Guid IHasId<System.Guid>.Id { get; set; } }"))
        {
            Assert.Equal("DBENT008", Assert.Single(diagnostics).Id);
            Assert.Contains(output.GetTypeByMetadataName("Dog")!.AllInterfaces, candidate => candidate.Name == "IHasId");
            Assert.Empty(GeneratorHarness.Problems(output));
        }
    }

    /// <summary>A mismatch that the generator sees itself is not reported a second time.</summary>
    [Theory]
    [InlineData("[Entity] public partial class Dog { public int Id { get; set; } }")]
    [InlineData("[Entity] public partial class Dog { public Early? Id { get; set; } }")]
    public void A_member_of_another_type_that_the_generator_sees_is_reported_once(string entity)
    {
        var source = Source(entity);

        var (output, diagnostics) = GeneratorHarness.RunWithAnalyzer(Compile(source), new SecondGenerator(Emitted, early: "public class Early;"));

        AssertReported(Assert.Single(diagnostics), "DBENT009", source, "Id");
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    /// <summary>What another generator emits before the generators run, every generator sees.</summary>
    [Fact]
    public void A_type_from_the_post_initialization_output_of_another_generator_can_be_used()
    {
        var source = Source("[Entity(IdType = typeof(Early), ActorType = typeof(Early))] public partial class Dog { public Early? Id { get; set; } }");

        var (output, diagnostics) = GeneratorHarness.RunWithAnalyzer(Compile(source), new SecondGenerator(Emitted, early: "public class Early;"));

        Assert.Equal("DBENT008", Assert.Single(diagnostics).Id);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("Early?", output.GetTypeByMetadataName("Dog")!.GetMembers("CreatedBy").OfType<IPropertySymbol>().Single().Type.ToDisplayString());
    }

    /// <summary>
    /// A setting gives way to a fallback type, so it is reported where it is written. That goes before a member of the
    /// same type, which matches what the setting asks for.
    /// </summary>
    [Theory]
    [InlineData("[Entity(IdType = typeof(Gen))] public partial class Dog;", "IdType = typeof(Gen)", "The Entity 'Dog' has IdType 'Gen', but DreamBig.Entities uses 'System.Guid'")]
    [InlineData("[Entity(IdType = typeof(Gen))] public partial class Dog { public Gen? Id { get; set; } }", "IdType = typeof(Gen)", "The Entity 'Dog' has IdType 'Gen', but DreamBig.Entities uses 'System.Guid'")]
    [InlineData("[Entity(IdType = typeof(Gen))] public partial class Dog : ThatBase<Gen>;", "IdType = typeof(Gen)", "The Entity 'Dog' has IdType 'Gen', but DreamBig.Entities uses 'System.Guid'")]
    [InlineData("[Entity(IdType = typeof(System.Collections.Generic.List<Gen>))] public partial class Dog;", "IdType = typeof(System.Collections.Generic.List<Gen>)", "has IdType 'System.Collections.Generic.List<Gen>', but DreamBig.Entities uses 'System.Guid'")]
    [InlineData("[Entity(ActorType = typeof(Gen), UseSoftDelete = true)] public partial class Dog;", "ActorType = typeof(Gen)", "has ActorType 'Gen', but DreamBig.Entities uses 'string'")]
    [InlineData("[Entity(UseConcurrencyToken = true, ConcurrencyTokenType = typeof(Gen))] public partial class Dog;", "ConcurrencyTokenType = typeof(Gen)", "has ConcurrencyTokenType 'Gen', but DreamBig.Entities uses 'byte[]'")]
    [InlineData("[Entity(TimestampType = typeof(Gen))] public partial class Dog;", "TimestampType = typeof(Gen)", "because another source generator emits the type and DreamBig.Entities cannot see it; use System.DateTimeOffset or System.DateTime")]
    [InlineData("[Entity(IdType = typeof(Gen))] public partial class Dog;", "IdType = typeof(Gen)", "because another source generator emits the type and DreamBig.Entities cannot see it; declare the type in your project or in an assembly it references, or use another type")]
    [InlineData("[assembly: EntityDefaults(IdType = typeof(long))] [Entity(IdType = typeof(Gen))] public partial class Dog;", "IdType = typeof(Gen)", "uses 'long'")]
    [InlineData("[assembly: EntityDefaults(ActorType = typeof(Gen))] [Entity] public partial class Dog;", "ActorType = typeof(Gen)", "The Entity defaults have ActorType 'Gen', but DreamBig.Entities uses 'string'")]
    [InlineData("[assembly: EntityDefaults(ActorType = typeof(Gen))] [Entity] public partial class Cat; [Entity] public partial class Cow; [Entity] public partial class Dog;", "ActorType = typeof(Gen)", "The Entity defaults have ActorType 'Gen'")]
    [InlineData("[Entity(ActorType = typeof(Gen))] public partial class Animal; [Entity(UseSoftDelete = true)] public partial class Dog : Animal { public Gen? DeletedBy { get; set; } }", "ActorType = typeof(Gen)", "The Entity 'Animal' has ActorType 'Gen'")]
    public void A_setting_with_a_type_from_another_generator_is_reported(string entities, string reportedOn, string message)
    {
        foreach (var (source, output, diagnostics) in RunWithEmitted(entities))
        {
            var diagnostic = Assert.Single(diagnostics);
            AssertReported(diagnostic, "DBENT017", source, reportedOn);
            Assert.Contains(message, Message(diagnostic), StringComparison.Ordinal);
            Assert.Empty(GeneratorHarness.Problems(output));

            var (missing, missingDiagnostics) = GeneratorHarness.RunWithAnalyzer(Compile(source));
            Assert.Empty(missingDiagnostics);
            Assert.Equal(["CS0246"], GeneratorHarness.Problems(missing).Select(problem => problem.Id).Distinct());
        }
    }

    /// <summary>Two settings that have nothing to do with each other are two errors, as are a setting and a member.</summary>
    [Fact]
    public void Each_setting_and_member_is_reported_on_its_own()
    {
        foreach (var (source, _, diagnostics) in RunWithEmitted("[assembly: EntityDefaults(ActorType = typeof(Gen))] [Entity(UseConcurrencyToken = true, ConcurrencyTokenType = typeof(Gen))] public partial class Dog { public Gen? Id { get; set; } }"))
        {
            Assert.Equal(
                ["DBENT009 Id", "DBENT017 ActorType = typeof(Gen)", "DBENT017 ConcurrencyTokenType = typeof(Gen)"],
                diagnostics.Select(diagnostic => $"{diagnostic.Id} {source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length)}").Order(StringComparer.Ordinal));
        }
    }

    private static string Source(string code) => $"#pragma warning disable CS1591\nusing DreamBig.Entities;\n{code}";

    private static CSharpCompilation Compile(string source, MetadataReference? library = null) =>
        GeneratorHarness.Compile(source).AddReferences(library ?? Library[0]);

    private static MetadataReference[] Library { get; } =
        GeneratorHarness.LibraryReferences("#pragma warning disable CS1591\npublic class ThatBase<T> { public T? Id { get; set; } }");

    /// <summary>Runs the code next to a generator that emits its types, once for each way to reference the library with <c>ThatBase</c>.</summary>
    private static IEnumerable<(string Source, Compilation Output, ImmutableArray<Diagnostic> Diagnostics)> RunWithEmitted(string code)
    {
        var source = Source(code);
        foreach (var library in Library)
        {
            var (output, diagnostics) = GeneratorHarness.RunWithAnalyzer(Compile(source, library), new SecondGenerator(Emitted));
            yield return (source, output, diagnostics);
        }
    }

    /// <summary>Asserts an error of the given ID on the last place in the source that has the text as a whole word.</summary>
    private static void AssertReported(Diagnostic diagnostic, string id, string source, string text)
    {
        Assert.Equal(id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal("Source0.cs", diagnostic.Location.GetLineSpan().Path);
        var span = diagnostic.Location.SourceSpan;
        Assert.Equal(text, source.Substring(span.Start, span.Length));
        Assert.Equal(source.LastIndexOf(text, StringComparison.Ordinal), span.Start);
        Assert.Equal($"https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/{id}.md", diagnostic.Descriptor.HelpLinkUri);
    }

    private static string Message(Diagnostic diagnostic) => diagnostic.GetMessage(CultureInfo.InvariantCulture);

    /// <summary>Another Product's generator in the same build.</summary>
    /// <param name="emitted">What it emits as normal output, which no other generator sees.</param>
    /// <param name="early">What it emits as post-initialization output, which every generator sees.</param>
    private sealed class SecondGenerator(string emitted, string early = "") : IIncrementalGenerator
    {
        private const string Header = "// <auto-generated/>\n#pragma warning disable CS1591\n";

        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            context.RegisterPostInitializationOutput(output => output.AddSource("Early.g.cs", Header + early));
            context.RegisterSourceOutput(context.CompilationProvider, (output, _) => output.AddSource("Emitted.g.cs", Header + emitted));
        }
    }
}
