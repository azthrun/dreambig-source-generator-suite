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

    private const string GlobalUsing = " because the setting needs a global using that another source generator emits, which DreamBig.Entities cannot see; use the type's full name or write the using in your project (an alias under another name)";

    private const string TypeOrGlobalUsing = " because the setting needs a type or global using that another source generator emits, which DreamBig.Entities cannot see; declare the type in your project or in an assembly it references; for a global using, use the type's full name or write the using in your project (an alias under another name); or use another type";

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

            AssertOnlyMissingWithoutSecondGenerator(source);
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
    [InlineData("[Entity(ActorType = typeof(Gen), UseSoftDelete = true)] public partial class Dog;", "ActorType = typeof(Gen)", "has ActorType 'Gen', but DreamBig.Entities uses 'string?'")]
    [InlineData("[Entity(UseConcurrencyToken = true, ConcurrencyTokenType = typeof(Gen))] public partial class Dog;", "ConcurrencyTokenType = typeof(Gen)", "has ConcurrencyTokenType 'Gen', but DreamBig.Entities uses 'byte[]?'")]
    [InlineData("[Entity(TimestampType = typeof(Gen))] public partial class Dog;", "TimestampType = typeof(Gen)", "because the setting needs a type or global using that another source generator emits, which DreamBig.Entities cannot see; use System.DateTimeOffset or System.DateTime")]
    [InlineData("[Entity(IdType = typeof(Gen))] public partial class Dog;", "IdType = typeof(Gen)", "because the setting needs a type or global using that another source generator emits, which DreamBig.Entities cannot see; declare the type in your project or in an assembly it references; for a global using, use the type's full name or write the using in your project (an alias under another name); or use another type")]
    [InlineData("[assembly: EntityDefaults(IdType = typeof(long))] [Entity(IdType = typeof(Gen))] public partial class Dog;", "IdType = typeof(Gen)", "uses 'long'")]
    [InlineData("[assembly: EntityDefaults(ActorType = typeof(Gen))] [Entity] public partial class Dog;", "ActorType = typeof(Gen)", "The Entity defaults have ActorType 'Gen', but DreamBig.Entities uses 'string?'")]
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

            AssertOnlyMissingWithoutSecondGenerator(source);
        }
    }

    /// <summary>Two settings that have nothing to do with each other are two errors, as are a setting and a member.</summary>
    [Fact]
    public void Each_setting_and_member_is_reported_on_its_own()
    {
        foreach (var (source, output, diagnostics) in RunWithEmitted("[assembly: EntityDefaults(ActorType = typeof(Gen))] [Entity(UseConcurrencyToken = true, ConcurrencyTokenType = typeof(Gen))] public partial class Dog { public Gen? Id { get; set; } }"))
        {
            Assert.Collection(
                diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start),
                actor => AssertReported(actor, "DBENT017", source, "ActorType = typeof(Gen)"),
                token => AssertReported(token, "DBENT017", source, "ConcurrencyTokenType = typeof(Gen)"),
                id => AssertReported(id, "DBENT009", source, "Id"));
            Assert.Empty(GeneratorHarness.Problems(output));
        }
    }

    /// <summary>
    /// Another generator can emit a global using instead of a type. The member then has the type of the generated one, so
    /// the message does not ask for a type that matches.
    /// </summary>
    [Theory]
    [InlineData("global using Key = System.Guid;", "[Entity] public partial class Dog { public Key Id { get; set; } }", "Id", "System.Guid")]
    [InlineData("global using System;", "[Entity] public partial class Dog { public Guid Id { get; set; } }", "Id", "System.Guid")]
    [InlineData("global using Key = System.Guid;", "public class Plain<T> { public T? Id { get; set; } } [Entity] public partial class Dog : Plain<Key>;", "Id", "System.Guid")]
    [InlineData("global using Key = System.Guid;", "[Entity] public partial class Dog : ThatBase<Key>;", "Dog", "System.Guid")]
    [InlineData("global using Key = System.Int32;", "[assembly: EntityDefaults(IdType = typeof(int))] [Entity] public partial class Dog { public Key Id { get; set; } }", "Id", "int")]
    [InlineData("global using Key = System.Int32;", "[Entity(IdType = typeof(System.Collections.Generic.List<int>))] public partial class Dog { public System.Collections.Generic.List<Key>? Id { get; set; } }", "Id", "System.Collections.Generic.List<int>?")]
    [InlineData("global using Key = System.String;", "[Entity] public partial class Dog { public Key? CreatedBy { get; set; } }", "CreatedBy", "string?")]
    [InlineData("global using Key = System.String;", "[Entity] public partial class Dog { public Key CreatedBy { get; set; } = string.Empty; }", "CreatedBy", "string")]
    public void A_member_of_the_generated_type_through_a_global_using_from_another_generator_is_reported(string emitted, string entity, string reportedOn, string type)
    {
        foreach (var (source, output, diagnostics) in RunWithEmitted(entity, emitted))
        {
            var diagnostic = Assert.Single(diagnostics);
            AssertReported(diagnostic, "DBENT009", source, reportedOn);
            var name = reportedOn == "Dog" ? "Id" : reportedOn;
            Assert.Equal($"The Entity 'Dog' already has a member '{name}' with the generated member's type '{type}', but DreamBig.Entities cannot see that because the type needs a global using that another source generator emits; use the type's full name or write the using in your project (an alias under another name)", Message(diagnostic));
            Assert.Empty(GeneratorHarness.Problems(output));
            AssertOnlyMissingWithoutSecondGenerator(source);
        }
    }

    /// <summary>When the types really differ, how the Consumer's code finds the member's type does not matter.</summary>
    [Fact]
    public void A_member_of_another_type_through_a_global_using_from_another_generator_is_reported_as_such()
    {
        foreach (var (source, output, diagnostics) in RunWithEmitted("[Entity] public partial class Dog { public Key Id { get; set; } }", "global using Key = System.Int32;"))
        {
            var diagnostic = Assert.Single(diagnostics);
            AssertReported(diagnostic, "DBENT009", source, "Id");
            Assert.Equal("The Entity 'Dog' already has a member 'Id' of type 'int', but the generated member of that name has type 'System.Guid'; change the type of either one so they match, or use a Name template to give the generated member another name", Message(diagnostic));
            Assert.Empty(GeneratorHarness.Problems(output));
        }
    }

    /// <summary>An Entity that gets the interface without the generator loses nothing, so there is nothing to report.</summary>
    [Theory]
    [InlineData("global using Key = System.Guid;", "[Entity] public partial class Dog : IHasId<Key> { public Key? Id { get; set; } Key IHasId<Key>.Id { get; set; } }", "IHasId<System.Guid>")]
    [InlineData("global using Key = System.Guid;", "[Entity] public partial class Dog : IHasId<Key> { public Key Id { get; set; } Key IHasId<Key>.Id { get; set; } }", "IHasId<System.Guid>")]
    [InlineData("global using Key = System.Guid;", "[Entity] public partial class Dog : IHasId<Key> { public Key Id { get; set; } }", "IHasId<System.Guid>")]
    [InlineData("global using Key = System.Guid;", "public class Plain : IHasId<Key> { public Key Id { get; set; } } [Entity] public partial class Dog : Plain;", "IHasId<System.Guid>")]
    [InlineData("global using Key = System.Guid;", "[Entity(IdType = typeof((System.Guid, int)))] public partial class Dog : IHasId<(Key Shop, int Number)> { public (Key Shop, int Number) Id { get; set; } }", "IHasId<(System.Guid Shop, int Number)>")]
    [InlineData("global using Key = System.DateTimeOffset;", "[Entity] public partial class Dog : ITimestamped<Key> { public Key? UpdatedAt { get; set; } }", "ITimestamped<System.DateTimeOffset>")]
    [InlineData("global using Key = System.DateTimeOffset;", "[Entity(UseSoftDelete = true)] public partial class Dog : ISoftDeletable<Key> { public Key? DeletedAt { get; set; } }", "ISoftDeletable<System.DateTimeOffset>")]
    [InlineData("global using Key = System.Boolean;", "[Entity(UseSoftDelete = true)] public partial class Dog : ISoftDeletable<System.DateTimeOffset> { public Key IsDeleted { get; set; } }", "ISoftDeletable<System.DateTimeOffset>")]
    [InlineData("global using Key = System.Int32;", "[Entity(ActorType = typeof(int))] public partial class Dog : IActorStamped<Key?> { public Key? CreatedBy { get; set; } }", "IActorStamped<int?>")]
    [InlineData("global using Key = System.String;", "[Entity(UseSoftDelete = true)] public partial class Dog : IDeletionActorStamped<Key> { public Key DeletedBy { get; set; } = string.Empty; }", "IDeletionActorStamped<string>")]
    [InlineData("global using Key = System.Guid;", "[Entity(IdName = \"DogId\")] public partial class Dog : IHasId<Key> { public Key DogId { get; set; } Key IHasId<Key>.Id { get => DogId; set => DogId = value; } }", "IHasId<System.Guid>")]
    [InlineData("global using Key = System.DateTimeOffset;", "[Entity(CreatedAtName = \"Made\")] public partial class Dog : ITimestamped<Key> { Key ITimestamped<Key>.CreatedAt { get => Made; set => Made = value; } public Key? UpdatedAt { get; set; } }", "ITimestamped<System.DateTimeOffset>")]
    public void A_member_is_not_reported_when_the_Entity_has_the_interface_through_a_global_using_from_another_generator(string emitted, string entity, string expectedInterface)
    {
        foreach (var (_, output, diagnostics) in RunWithEmitted(entity, emitted))
        {
            Assert.Empty(diagnostics);
            Assert.Empty(GeneratorHarness.Problems(output));
            Assert.Contains(output.GetTypeByMetadataName("Dog")!.AllInterfaces, candidate => candidate.ToDisplayString() == $"DreamBig.Entities.{expectedInterface}");
        }
    }

    /// <summary>The interface with another type argument is not that of the Member group, and without the group's own there is no Id equality.</summary>
    [Theory]
    [InlineData("global using Key = System.Int32;", "[Entity] public partial class Dog : IHasId<Key> { public Key Id { get; set; } }", "Id")]
    [InlineData("global using Key = System.Int32;", "[Entity(UseSoftDelete = true, ActorType = typeof(long))] public partial class Dog : IDeletionActorStamped<Key?> { public Key? DeletedBy { get; set; } }", "DeletedBy")]
    [InlineData("global using Key = System.DateTime;", "public class Plain : ITimestamped<Key> { Key ITimestamped<Key>.CreatedAt { get; set; } public Key? UpdatedAt { get; set; } } [Entity] public partial class Dog : Plain;", "UpdatedAt")]
    [InlineData("global using Key = System.Guid;", "[Entity(UseIdEquality = true)] public partial class Dog : IHasId<Key> { public Key Id { get; set; } }", "Id")]
    public void A_member_is_reported_when_the_interface_the_Entity_has_does_not_give_it_all(string emitted, string entity, string reportedOn)
    {
        foreach (var (source, output, diagnostics) in RunWithEmitted(entity, emitted))
        {
            AssertReported(Assert.Single(diagnostics), "DBENT009", source, reportedOn);
            Assert.Empty(GeneratorHarness.Problems(output));
        }
    }

    /// <summary>The interface then reads and sets other data than the member that the Member group's name means inside the Entity.</summary>
    [Theory]
    [InlineData("global using Key = System.Guid;", "public class Plain : IHasId<System.Guid> { public System.Guid Id { get; set; } } [Entity] public partial class Dog : Plain { public new Key Id { get; set; } }", "Id")]
    [InlineData("public class Gen;", "public class Plain : IHasId<System.Guid> { public System.Guid Id { get; set; } } [Entity] public partial class Dog : Plain { public new Gen? Id { get; set; } }", "Id")]
    [InlineData("global using Key = System.Guid;", "[Entity(IdName = \"DogId\")] public partial class Dog : IHasId<Key> { public Key Id { get; set; } public Key DogId { get; set; } }", "DogId")]
    [InlineData("global using Key = System.DateTimeOffset;", "[Entity(CreatedAtName = \"Made\")] public partial class Dog : ITimestamped<Key> { public Key CreatedAt { get; set; } public Key? UpdatedAt { get; set; } }", "UpdatedAt")]
    [InlineData("global using Key = System.DateTimeOffset;", "public class Plain : ITimestamped<Key> { Key ITimestamped<Key>.CreatedAt { get; set; } public Key? UpdatedAt { get; set; } } [Entity] public partial class Dog : Plain;", "UpdatedAt")]
    public void A_member_is_reported_when_the_interface_the_Entity_has_does_not_reach_its_members(string emitted, string entity, string reportedOn)
    {
        foreach (var (source, output, diagnostics) in RunWithEmitted(entity, emitted))
        {
            AssertReported(Assert.Single(diagnostics), "DBENT009", source, reportedOn);
            Assert.Empty(GeneratorHarness.Problems(output));
        }
    }

    /// <summary>Listing the interface is not enough: the compiler's error does not say why the Entity does not implement it.</summary>
    [Fact]
    public void A_member_is_reported_when_the_Entity_lists_the_interface_but_does_not_implement_it()
    {
        foreach (var (source, output, diagnostics) in RunWithEmitted("[Entity] public partial class Dog : IHasId<System.Guid> { public Gen? Id { get; set; } }"))
        {
            AssertReported(Assert.Single(diagnostics), "DBENT009", source, "Id");
            Assert.Equal("CS0738", Assert.Single(GeneratorHarness.Problems(output)).Id);
        }
    }

    /// <summary>
    /// For a type from a library, only a global using can be what the generator did not see. One from the project can be
    /// emitted itself, which nothing in the final compilation shows. The type that is used is named only when it is another.
    /// </summary>
    [Theory]
    [InlineData("global using Key = System.Guid;", "[Entity(IdType = typeof(Key))] public partial class Dog;", "IdType = typeof(Key)", "The Entity 'Dog' has IdType 'System.Guid', but DreamBig.Entities ignores the setting", GlobalUsing)]
    [InlineData("global using System;", "[Entity(IdType = typeof(Guid))] public partial class Dog;", "IdType = typeof(Guid)", "The Entity 'Dog' has IdType 'System.Guid', but DreamBig.Entities ignores the setting", GlobalUsing)]
    [InlineData("global using Key = System.Guid;", "[Entity(IdType = typeof(Key))] public partial class Dog { public Key Id { get; set; } }", "IdType = typeof(Key)", "The Entity 'Dog' has IdType 'System.Guid', but DreamBig.Entities ignores the setting", GlobalUsing)]
    [InlineData("global using Key = System.Int32;", "[Entity(IdType = typeof(Key))] public partial class Dog;", "IdType = typeof(Key)", "The Entity 'Dog' has IdType 'int', but DreamBig.Entities uses 'System.Guid' instead", GlobalUsing)]
    [InlineData("global using Key = System.Int32;", "[Entity(IdType = typeof(System.Collections.Generic.List<Key>))] public partial class Dog;", "IdType = typeof(System.Collections.Generic.List<Key>)", "The Entity 'Dog' has IdType 'System.Collections.Generic.List<int>', but DreamBig.Entities uses 'System.Guid' instead", GlobalUsing)]
    [InlineData("global using Key = System.String;", "[Entity(ActorType = typeof(Key))] public partial class Dog;", "ActorType = typeof(Key)", "The Entity 'Dog' has ActorType 'string', but DreamBig.Entities ignores the setting", GlobalUsing)]
    [InlineData("global using Key = System.Int32;", "[assembly: EntityDefaults(ActorType = typeof(int))] [Entity(ActorType = typeof(Key))] public partial class Dog;", "ActorType = typeof(Key)", "The Entity 'Dog' has ActorType 'int', but DreamBig.Entities ignores the setting", GlobalUsing)]
    [InlineData("global using Key = System.Int32;", "[assembly: EntityDefaults(ActorType = typeof(int?))] [Entity(ActorType = typeof(Key))] public partial class Dog;", "ActorType = typeof(Key)", "The Entity 'Dog' has ActorType 'int', but DreamBig.Entities ignores the setting", GlobalUsing)]
    [InlineData("global using Key = System.Int32;", "[assembly: EntityDefaults(IdType = typeof(int?))] [Entity(IdType = typeof(Key))] public partial class Dog;", "IdType = typeof(Key)", "The Entity 'Dog' has IdType 'int', but DreamBig.Entities uses 'int?' instead", GlobalUsing)]
    [InlineData("global using Key = System.UInt64;", "[assembly: EntityDefaults(ConcurrencyTokenType = typeof(ulong?))] [Entity(UseConcurrencyToken = true, ConcurrencyTokenType = typeof(Key))] public partial class Dog;", "ConcurrencyTokenType = typeof(Key)", "The Entity 'Dog' has ConcurrencyTokenType 'ulong', but DreamBig.Entities uses 'ulong?' instead", GlobalUsing)]
    [InlineData("global using Key = System.Guid;", "[assembly: EntityDefaults(IdType = typeof(Key))] [Entity] public partial class Dog;", "IdType = typeof(Key)", "The Entity defaults have IdType 'System.Guid', but DreamBig.Entities ignores the setting", GlobalUsing)]
    [InlineData("global using System;", "[Entity(TimestampType = typeof(DateTime))] public partial class Dog;", "TimestampType = typeof(DateTime)", "The Entity 'Dog' has TimestampType 'System.DateTime', but DreamBig.Entities uses 'System.DateTimeOffset' instead", GlobalUsing)]
    [InlineData("global using System;", "[assembly: EntityDefaults(TimestampType = typeof(DateTimeOffset))] [Entity] public partial class Dog;", "TimestampType = typeof(DateTimeOffset)", "The Entity defaults have TimestampType 'System.DateTimeOffset', but DreamBig.Entities ignores the setting", GlobalUsing)]
    [InlineData("global using Key = System.Guid;", "[Entity(TimestampType = typeof(Key))] public partial class Dog;", "TimestampType = typeof(Key)", "The Entity 'Dog' has TimestampType 'System.Guid', but DreamBig.Entities uses 'System.DateTimeOffset' instead", " because the setting needs a global using that another source generator emits, which DreamBig.Entities cannot see; use System.DateTimeOffset or System.DateTime")]
    [InlineData("global using Key = Shop.CustomerKey;", "[Entity(IdType = typeof(Key))] public partial class Dog; namespace Shop { public struct CustomerKey; }", "IdType = typeof(Key)", "The Entity 'Dog' has IdType 'Shop.CustomerKey', but DreamBig.Entities uses 'System.Guid' instead", TypeOrGlobalUsing)]
    public void A_setting_that_needs_a_global_using_from_another_generator_is_reported(string emitted, string entity, string reportedOn, string outcome, string causeAndAdvice)
    {
        foreach (var (source, output, diagnostics) in RunWithEmitted(entity, emitted))
        {
            var diagnostic = Assert.Single(diagnostics);
            AssertReported(diagnostic, "DBENT017", source, reportedOn);
            Assert.Equal(outcome + causeAndAdvice, Message(diagnostic));
            Assert.Empty(GeneratorHarness.Problems(output));
            AssertOnlyMissingWithoutSecondGenerator(source);
        }
    }

    /// <summary>What the messages about a global using say to do works while the other generator still emits it.</summary>
    [Theory]
    [InlineData("global using Key = System.Guid;", "[Entity(IdType = typeof(System.Guid))] public partial class Dog { public System.Guid Id { get; set; } }")]
    [InlineData("global using Key = System.Guid;", "[Entity(IdType = typeof(OwnKey))] public partial class Dog { public OwnKey Id { get; set; } }", "global using OwnKey = System.Guid;")]
    [InlineData("global using System;", "[Entity(IdType = typeof(Guid))] public partial class Dog { public Guid Id { get; set; } }", "global using System;")]
    public void The_advice_about_a_global_using_works(string emitted, string entity, string ownUsing = "")
    {
        var compilation = GeneratorHarness.Compile(Source(entity), ownUsing);

        var (output, diagnostics) = GeneratorHarness.RunWithAnalyzer(compilation, new SecondGenerator(emitted));

        Assert.Equal("DBENT008", Assert.Single(diagnostics).Id);
        Assert.Contains(output.GetTypeByMetadataName("Dog")!.AllInterfaces, candidate => candidate.Name == "IHasId");
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    private static string Source(string code) => $"#pragma warning disable CS1591\nusing DreamBig.Entities;\n{code}";

    private static CSharpCompilation Compile(string source, MetadataReference? library = null) =>
        GeneratorHarness.Compile(source).AddReferences(library ?? Library[0]);

    private static MetadataReference[] Library { get; } =
        GeneratorHarness.LibraryReferences("#pragma warning disable CS1591\npublic class ThatBase<T> { public T? Id { get; set; } }");

    /// <summary>Runs the code next to a generator that emits what it needs, once for each way to reference the library with <c>ThatBase</c>.</summary>
    private static IEnumerable<(string Source, Compilation Output, ImmutableArray<Diagnostic> Diagnostics)> RunWithEmitted(string code, string emitted = Emitted)
    {
        var source = Source(code);
        foreach (var library in Library)
        {
            var (output, diagnostics) = GeneratorHarness.RunWithAnalyzer(Compile(source, library), new SecondGenerator(emitted));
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

    /// <summary>When nothing emits what the code needs, the compiler's error is the only one.</summary>
    private static void AssertOnlyMissingWithoutSecondGenerator(string source)
    {
        var (missing, diagnostics) = GeneratorHarness.RunWithAnalyzer(Compile(source));
        Assert.Empty(diagnostics);
        Assert.Equal(["CS0246"], GeneratorHarness.Problems(missing).Select(problem => problem.Id).Distinct());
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
