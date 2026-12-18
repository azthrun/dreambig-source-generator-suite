using System.Collections.Immutable;
using DreamBig.Entities.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace DreamBig.Entities.Tests;

/// <summary>
/// Edge cases are tested by compiling and running the output or by targeted assertions, diagnostics by ID and
/// location, and caching as plain checks; snapshots are kept for the main shape only (see the snapshot tests).
/// </summary>
public sealed class EntitiesGeneratorTests
{
    /// <summary>
    /// Stamps an Entity through each interface, then reads every value back through both the interface and the
    /// generated member, after showing that a new Entity starts with default values (no initialisers).
    /// </summary>
    private const string Probe = """

        internal static class Probe
        {
            public static string Run()
            {
                var entity = new Target();
                var fresh = $"{entity.Id}|{entity.CreatedAt:O}|{entity.UpdatedAt is null}|{entity.CreatedBy is null}|{entity.UpdatedBy is null}";

                global::DreamBig.Entities.IHasId<global::System.Guid> identity = entity;
                global::DreamBig.Entities.ITimestamped<global::System.DateTimeOffset> timestamps = entity;
                global::DreamBig.Entities.IActorStamped<string?> actors = entity;
                identity.Id = new global::System.Guid("6f1c1a52-6a4e-4d43-9c2b-6a1f8b7f0c11");
                timestamps.CreatedAt = new global::System.DateTimeOffset(2026, 1, 2, 3, 4, 5, global::System.TimeSpan.Zero);
                timestamps.UpdatedAt = new global::System.DateTimeOffset(2026, 6, 7, 8, 9, 10, global::System.TimeSpan.Zero);
                actors.CreatedBy = "alice";
                actors.UpdatedBy = "bob";

                return fresh
                    + $"\n{identity.Id}|{timestamps.CreatedAt:O}|{timestamps.UpdatedAt:O}|{actors.CreatedBy}|{actors.UpdatedBy}"
                    + $"\n{entity.Id}|{entity.CreatedAt:O}|{entity.UpdatedAt:O}|{entity.CreatedBy}|{entity.UpdatedBy}";
            }
        }
        """;

    private const string Expected =
        "00000000-0000-0000-0000-000000000000|0001-01-01T00:00:00.0000000+00:00|True|True|True\n"
        + "6f1c1a52-6a4e-4d43-9c2b-6a1f8b7f0c11|2026-01-02T03:04:05.0000000+00:00|2026-06-07T08:09:10.0000000+00:00|alice|bob\n"
        + "6f1c1a52-6a4e-4d43-9c2b-6a1f8b7f0c11|2026-01-02T03:04:05.0000000+00:00|2026-06-07T08:09:10.0000000+00:00|alice|bob";

    [Fact]
    public void A_default_Entity_gets_the_members_and_interfaces_and_can_be_stamped_through_them()
    {
        const string Source = """
            /// <summary>A public Entity, so a generated member without XML docs would be reported.</summary>
            [global::DreamBig.Entities.Entity]
            public partial class Target
            {
            }
            """ + Probe;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("Target.ENT.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));
        Assert.Equal(Expected, GeneratorHarness.Invoke(output, "Probe", "Run"));
    }

    [Fact]
    public void A_partial_record_class_Entity_gets_the_members_and_interfaces()
    {
        const string Source = """
            /// <summary>A positional record Entity.</summary>
            /// <param name="Name">A Consumer member.</param>
            [global::DreamBig.Entities.Entity]
            public partial record class Target(string Name)
            {
                /// <summary>Lets the probe create the record.</summary>
                public Target() : this("name") { }
            }
            """ + Probe;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Contains("partial record Target", Assert.Single(driver.GetRunResult().GeneratedTrees).ToString(), StringComparison.Ordinal);
        Assert.Equal(Expected, GeneratorHarness.Invoke(output, "Probe", "Run"));
    }

    [Fact]
    public void An_Entity_in_a_keyword_namespace_generates_and_compiles()
    {
        const string Source = """
            namespace @class.@event;

            /// <summary>An Entity in a namespace made of keywords.</summary>
            [global::DreamBig.Entities.Entity]
            public partial class Target;
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("class.event.Target.ENT.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));
        Assert.Equal(5, EntityInterfaces(output, "class.event.Target").Count());
    }

    [Fact]
    public void A_nested_generic_Entity_inside_generic_and_value_containing_types_generates_and_compiles()
    {
        const string Source = """
            namespace Consumer
            {
                /// <summary>A generic containing class.</summary>
                /// <typeparam name="TKey">A type parameter.</typeparam>
                public static partial class Outer<TKey>
                    where TKey : notnull
                {
                    /// <summary>A containing record struct.</summary>
                    public partial record struct Middle
                    {
                        /// <summary>A generic nested Entity with a keyword type parameter.</summary>
                        /// <typeparam name="event">A type parameter.</typeparam>
                        [global::DreamBig.Entities.Entity]
                        public sealed partial class @class<@event>
                            where @event : class
                        {
                            /// <summary>A Consumer member using both type parameters.</summary>
                            public global::System.Collections.Generic.Dictionary<TKey, @event>? Items { get; set; }
                        }
                    }
                }
            }
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("Consumer.Outer`1+Middle+class`1.ENT.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));
        Assert.Equal(5, EntityInterfaces(output, "Consumer.Outer`1+Middle+class`1").Count());
    }

    [Theory]
    [InlineData("ref partial struct")]
    [InlineData("readonly ref partial struct")]
    [InlineData("readonly partial struct")]
    [InlineData("readonly partial record struct")]
    public void An_Entity_nested_in_a_struct_with_modifiers_compiles_and_runs(string containing)
    {
        var source = $$"""
            /// <summary>A containing struct declared with modifiers that come before <c>partial</c>.</summary>
            public {{containing}} Outer
            {
                /// <summary>A nested Entity.</summary>
                [global::DreamBig.Entities.Entity]
                public partial class Target { }
            }
            """ + Probe.Replace("new Target()", "new Outer.Target()", StringComparison.Ordinal);

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Single(driver.GetRunResult().GeneratedTrees);
        Assert.Equal(Expected, GeneratorHarness.Invoke(output, "Probe", "Run"));
    }

    [Theory]
    [InlineData("UseId = false", "ITimestamped<DateTimeOffset>, IActorStamped<string?>", "CreatedAt, UpdatedAt, CreatedBy, UpdatedBy")]
    [InlineData("UseTimestamps = false", "IHasId<Guid>, IActorStamped<string?>", "Id, CreatedBy, UpdatedBy")]
    [InlineData("UseActor = false", "IHasId<Guid>, ITimestamped<DateTimeOffset>", "Id, CreatedAt, UpdatedAt")]
    [InlineData("UseId = false, UseTimestamps = false, UseActor = false", "", "")]
    [InlineData("UseId = true, UseTimestamps = true, UseActor = true", "IHasId<Guid>, ITimestamped<DateTimeOffset>, IActorStamped<string?>", "Id, CreatedAt, UpdatedAt, CreatedBy, UpdatedBy")]
    public void An_opt_out_flag_removes_only_its_own_members_and_interface(string settings, string interfaces, string members)
    {
        var type = CompileEntity(settings);

        Assert.Equal(interfaces, string.Join(", ", type.Interfaces.Select(ShortName)));
        Assert.Equal(members, string.Join(", ", type.GetMembers().OfType<IPropertySymbol>().Select(property => property.Name)));
    }

    /// <summary>
    /// Soft delete is opt-in and does not need Timestamps, whose type it shares; only <c>DeletedBy</c> depends on
    /// another Member group, Actor.
    /// </summary>
    [Theory]
    [InlineData("UseSoftDelete = false", "IHasId<Guid>, ITimestamped<DateTimeOffset>, IActorStamped<string?>", "Guid Id, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt, string? CreatedBy, string? UpdatedBy")]
    [InlineData("UseSoftDelete = true", "IHasId<Guid>, ITimestamped<DateTimeOffset>, IActorStamped<string?>, ISoftDeletable<DateTimeOffset>, IDeletionActorStamped<string?>", "Guid Id, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt, string? CreatedBy, string? UpdatedBy, bool IsDeleted, DateTimeOffset? DeletedAt, string? DeletedBy")]
    [InlineData("UseSoftDelete = true, UseId = false, UseActor = false", "ITimestamped<DateTimeOffset>, ISoftDeletable<DateTimeOffset>", "DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt, bool IsDeleted, DateTimeOffset? DeletedAt")]
    [InlineData("UseSoftDelete = true, UseId = false, UseTimestamps = false, UseActor = false", "ISoftDeletable<DateTimeOffset>", "bool IsDeleted, DateTimeOffset? DeletedAt")]
    [InlineData("UseSoftDelete = true, UseId = false, UseTimestamps = false, UseActor = false, TimestampType = typeof(DateTime), ActorType = typeof(Guid)", "ISoftDeletable<DateTime>", "bool IsDeleted, DateTime? DeletedAt")]
    [InlineData("UseSoftDelete = true, UseId = false, UseTimestamps = false, TimestampType = typeof(DateTime), ActorType = typeof(Guid)", "IActorStamped<Guid?>, ISoftDeletable<DateTime>, IDeletionActorStamped<Guid?>", "Guid? CreatedBy, Guid? UpdatedBy, bool IsDeleted, DateTime? DeletedAt, Guid? DeletedBy")]
    public void UseSoftDelete_adds_the_Soft_delete_members_and_interfaces(string settings, string interfaces, string members)
    {
        var type = CompileEntity(settings);

        Assert.Equal(interfaces, string.Join(", ", type.Interfaces.Select(ShortName)));
        Assert.Equal(members, string.Join(", ", type.GetMembers().OfType<IPropertySymbol>().Select(property => $"{ShortName(property.Type)} {property.Name}")));
    }

    /// <summary>
    /// A reference type is nullable on a member that has no initial value, so the Consumer's compiler reports nothing;
    /// an actor is always nullable, since it may be unknown. A type that is already nullable stays as it is.
    /// </summary>
    [Theory]
    [InlineData("IdType = typeof(long)", "IHasId<long>", "long Id")]
    [InlineData("IdType = typeof(int?)", "IHasId<int?>", "int? Id")]
    [InlineData("IdType = typeof(string)", "IHasId<string?>", "string? Id")]
    [InlineData("IdType = typeof(byte[])", "IHasId<byte[]?>", "byte[]? Id")]
    [InlineData("IdType = typeof(List<string?>)", "IHasId<List<string?>?>", "List<string?>? Id")]
    [InlineData("IdType = typeof(@class.@event)", "IHasId<@event>", "@event Id")]
    [InlineData("ActorType = typeof(Guid)", "IActorStamped<Guid?>", "Guid? CreatedBy", "Guid? UpdatedBy")]
    [InlineData("ActorType = typeof(Guid?)", "IActorStamped<Guid?>", "Guid? CreatedBy", "Guid? UpdatedBy")]
    [InlineData("ActorType = typeof(UserName)", "IActorStamped<UserName?>", "UserName? CreatedBy", "UserName? UpdatedBy")]
    [InlineData("TimestampType = typeof(DateTime)", "ITimestamped<DateTime>", "DateTime CreatedAt", "DateTime? UpdatedAt")]
    [InlineData("TimestampType = typeof(DateTimeOffset)", "ITimestamped<DateTimeOffset>", "DateTimeOffset CreatedAt", "DateTimeOffset? UpdatedAt")]
    public void A_member_type_setting_changes_the_members_and_the_interface(string settings, string expectedInterface, params string[] expectedMembers)
    {
        var type = CompileEntity(settings);

        Assert.Equal(3, type.Interfaces.Length);
        Assert.Contains(expectedInterface, type.Interfaces.Select(ShortName));
        var members = type.GetMembers().OfType<IPropertySymbol>().Select(property => $"{ShortName(property.Type)} {property.Name}").ToList();
        Assert.Equal(5, members.Count);
        Assert.Subset(members.ToHashSet(), expectedMembers.ToHashSet());
    }

    /// <summary>
    /// Each case gives the two settings, the interfaces' type arguments, the values stamped through them, and the
    /// Entity's Id and CreatedBy as printed. C# 8 has no <c>nint</c>, so <see cref="IntPtr"/> has to keep its full name.
    /// </summary>
    [Theory]
    [InlineData("long", "long", "42", "0", "42", "Guid", "Guid?", "Guid.Empty", "00000000-0000-0000-0000-000000000000")]
    [InlineData("string", "string?", "\"42\"", "", "42", "string", "string?", "\"alice\"", "alice")]
    [InlineData("int?", "int?", "42", "", "42", "Guid?", "Guid?", "Guid.Empty", "00000000-0000-0000-0000-000000000000")]
    [InlineData("IntPtr", "IntPtr", "new IntPtr(42)", "0", "42", "UIntPtr", "UIntPtr?", "new UIntPtr(7)", "7")]
    [InlineData("List<IntPtr>", "List<IntPtr>?", "new List<IntPtr>()", "", "System.Collections.Generic.List`1[System.IntPtr]", "UIntPtr[]", "UIntPtr[]?", "new UIntPtr[0]", "System.UIntPtr[]")]
    public void A_retyped_Entity_can_be_stamped_through_its_interfaces_in_a_CSharp_8_project(
        string idType,
        string idArgument,
        string idValue,
        string unsetId,
        string stampedId,
        string actorType,
        string actorArgument,
        string actorValue,
        string stampedActor)
    {
        var source = $$"""
            using System;
            using System.Collections.Generic;
            using DreamBig.Entities;

            namespace Consumer
            {
                /// <summary>An Entity whose groups all have another type.</summary>
                [Entity(IdType = typeof({{idType}}), TimestampType = typeof(DateTime), ActorType = typeof({{actorType}}))]
                public partial class Target { }

                internal static class Probe
                {
                    public static string Run()
                    {
                        var entity = new Target();
                        var fresh = $"{entity.Id}|{entity.UpdatedAt is null}|{entity.CreatedBy is null}|{entity.UpdatedBy is null}";

                        ((IHasId<{{idArgument}}>)entity).Id = {{idValue}};
                        ((ITimestamped<DateTime>)entity).UpdatedAt = new DateTime(2026, 6, 7);
                        ((IActorStamped<{{actorArgument}}>)entity).CreatedBy = {{actorValue}};

                        return fresh + $"\n{entity.Id}|{entity.UpdatedAt:yyyy-MM-dd}|{entity.CreatedBy}|{entity.UpdatedBy is null}";
                    }
                }
            }
            """;

        var options = GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(LanguageVersion.CSharp8);
        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(options, source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal($"{unsetId}|True|True|True\n{stampedId}|2026-06-07|{stampedActor}|True", GeneratorHarness.Invoke(output, "Consumer.Probe", "Run"));
    }

    /// <summary>
    /// The interface's member has another name than the generated one, so it is forwarded to even without a Name
    /// template. A token of a reference type is nullable, since a new Entity has none until it is first saved.
    /// </summary>
    [Fact]
    public void A_Concurrency_token_is_opt_in_and_its_interface_forwards_to_RowVersion()
    {
        const string Source = """
            using DreamBig.Entities;

            namespace Consumer
            {
                /// <summary>An Entity with a Concurrency token.</summary>
                [Entity(UseConcurrencyToken = true)]
                public partial class Target { }

                /// <summary>An Entity that does not opt in.</summary>
                [Entity]
                public partial class Other { }

                internal static class Probe
                {
                    public static string Run()
                    {
                        var entity = new Target();
                        IHasConcurrencyToken<byte[]?> token = entity;
                        var fresh = $"{entity.RowVersion is null}|{token.ConcurrencyToken is null}";

                        token.ConcurrencyToken = new byte[] { 1, 2 };
                        var stamped = $"{entity.RowVersion?.Length}|{ReferenceEquals(entity.RowVersion, token.ConcurrencyToken)}";

                        entity.RowVersion = new byte[] { 3 };
                        return $"{fresh}\n{stamped}\n{token.ConcurrencyToken?.Length}";
                    }
                }
            }
            """;

        foreach (var version in new[] { LanguageVersion.CSharp8, LanguageVersion.Latest })
        {
            var options = GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(version);
            var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(options, Source));

            Assert.Empty(diagnostics);
            Assert.Empty(GeneratorHarness.Problems(output));
            Assert.Equal("True|True\n2|True\n1", GeneratorHarness.Invoke(output, "Consumer.Probe", "Run"));
            Assert.Equal(["Id", "CreatedAt", "UpdatedAt", "CreatedBy", "UpdatedBy", "RowVersion"], PublicPropertyNames(output.GetTypeByMetadataName("Consumer.Target")!));
            Assert.Equal(["Id", "CreatedAt", "UpdatedAt", "CreatedBy", "UpdatedBy"], PublicPropertyNames(output.GetTypeByMetadataName("Consumer.Other")!));
            Assert.Equal(["IHasId<Guid>", "ITimestamped<DateTimeOffset>", "IActorStamped<string?>"], output.GetTypeByMetadataName("Consumer.Other")!.Interfaces.Select(ShortName));
        }
    }

    /// <summary>A value type is used as the Consumer wrote it, since it has a default; a reference type becomes nullable.</summary>
    [Theory]
    [InlineData("long", "long")]
    [InlineData("uint", "uint")]
    [InlineData("Guid", "Guid")]
    [InlineData("long?", "long?")]
    [InlineData("string", "string?")]
    [InlineData("byte[]", "byte[]?")]
    [InlineData("List<string?>", "List<string?>?")]
    [InlineData("@class.@event", "@event")]
    public void ConcurrencyTokenType_changes_the_member_and_the_interface(string tokenType, string expected)
    {
        var type = CompileEntity($"UseId = false, UseTimestamps = false, UseActor = false, UseConcurrencyToken = true, ConcurrencyTokenType = typeof({tokenType})");

        Assert.Equal($"IHasConcurrencyToken<{expected}>", ShortName(Assert.Single(type.Interfaces)));
        Assert.Equal($"{expected} RowVersion", Assert.Single(PublicProperties(type).Select(property => $"{ShortName(property.Type)} {property.Name}")));
    }

    /// <summary>
    /// Whatever the member is called, also by the interface's own name, the token is reached through the interface.
    /// </summary>
    [Theory]
    [InlineData("xmin", "xmin")]
    [InlineData("{Entity}Version", "TargetVersion")]
    [InlineData("ConcurrencyToken", "ConcurrencyToken")]
    [InlineData("event", "@event")]
    public void ConcurrencyTokenName_renames_the_member_and_the_interface_still_reaches_it(string template, string member)
    {
        var source = $$"""
            using DreamBig.Entities;

            /// <summary>An Entity with a renamed Concurrency token.</summary>
            [Entity(UseConcurrencyToken = true, ConcurrencyTokenType = typeof(uint), ConcurrencyTokenName = "{{template}}")]
            public partial class Target { }

            internal static class Probe
            {
                public static string Run()
                {
                    var entity = new Target();
                    IHasConcurrencyToken<uint> token = entity;
                    token.ConcurrencyToken = 7;
                    var stamped = entity.{{member}};
                    entity.{{member}} = 8;
                    return $"{stamped}|{token.ConcurrencyToken}";
                }
            }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("7|8", GeneratorHarness.Invoke(output, "Probe", "Run"));
        Assert.Equal(["Id", "CreatedAt", "UpdatedAt", "CreatedBy", "UpdatedBy", member.TrimStart('@')], PublicPropertyNames(output.GetTypeByMetadataName("Target")!));
    }

    /// <summary>
    /// <c>{Entity}</c> is the Entity's own name: no type parameters, no containing types and no <c>@</c>. A name that is
    /// a C# keyword is escaped in the generated code, so it needs no care from the Consumer.
    /// </summary>
    [Theory]
    [InlineData("IdName = \"{Entity}Id\"", "TargetId, CreatedAt, UpdatedAt, CreatedBy, UpdatedBy")]
    [InlineData("CreatedAtName = \"Created{Entity}On\"", "Id, CreatedTargetOn, UpdatedAt, CreatedBy, UpdatedBy")]
    [InlineData("UpdatedAtName = \"{Entity}_{Entity}\"", "Id, CreatedAt, Target_Target, CreatedBy, UpdatedBy")]
    [InlineData("CreatedByName = \"Author\"", "Id, CreatedAt, UpdatedAt, Author, UpdatedBy")]
    [InlineData("UpdatedByName = \"_éditeur2\"", "Id, CreatedAt, UpdatedAt, CreatedBy, _éditeur2")]
    [InlineData("IdName = \"event\", CreatedAtName = \"value\", UpdatedAtName = \"field\", CreatedByName = \"record\", UpdatedByName = \"required\"", "event, value, field, record, required")]
    [InlineData("IdName = \"UpdatedAt\", UpdatedAtName = \"Id\"", "UpdatedAt, CreatedAt, Id, CreatedBy, UpdatedBy")]
    [InlineData("IdName = \"Id\"", "Id, CreatedAt, UpdatedAt, CreatedBy, UpdatedBy")]
    public void A_Name_template_renames_only_its_own_member(string settings, string members)
    {
        var type = CompileEntity(settings);

        Assert.Equal(3, type.Interfaces.Length);
        Assert.Equal(members, string.Join(", ", PublicPropertyNames(type)));
    }

    [Theory]
    [InlineData("Order", "public partial class Order<TKey, TValue>;", "Order`2")]
    [InlineData("class", "public partial class @class;", "class")]
    [InlineData("Order", "public partial record Order(string Name);", "Order")]
    public void The_Entity_placeholder_is_the_name_without_type_parameters_or_escaping(string name, string declaration, string metadataName)
    {
        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile($$"""
            #pragma warning disable CS1591 // The Consumer's own type has no docs here.
            #pragma warning disable CS1712, CS1573
            [DreamBig.Entities.Entity(IdName = "{Entity}Id")]
            {{declaration}}
            """));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Contains(name + "Id", PublicPropertyNames(output.GetTypeByMetadataName(metadataName)!));
    }

    /// <summary>
    /// The Entity has an unrelated <c>Id</c> of its own and an Id type with the same name as the renamed member; neither
    /// may get in the way of the interface. The names of the actors are keywords inside an accessor.
    /// </summary>
    [Fact]
    public void Renamed_members_can_be_stamped_through_their_interfaces_under_the_canonical_names()
    {
        const string Source = """
            using System;
            using DreamBig.Entities;

            namespace Consumer
            {
                /// <summary>A strongly typed Id.</summary>
                public struct OrderId
                {
                    /// <summary>The value.</summary>
                    public int Value;
                }

                /// <summary>An Entity with every member renamed.</summary>
                [Entity(IdType = typeof(OrderId), IdName = "{Entity}Id", CreatedAtName = "{Entity}Created", UpdatedAtName = "Modified", CreatedByName = "value", UpdatedByName = "field")]
                public partial class Order
                {
                    /// <summary>A Consumer member that happens to have the canonical name.</summary>
                    public string Id { get; set; } = "mine";
                }

                internal static class Probe
                {
                    public static string Run()
                    {
                        var entity = new Order();
                        IHasId<OrderId> identity = entity;
                        ITimestamped<DateTimeOffset> timestamps = entity;
                        IActorStamped<string?> actors = entity;
                        identity.Id = new OrderId { Value = 42 };
                        timestamps.CreatedAt = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero);
                        timestamps.UpdatedAt = new DateTimeOffset(2026, 6, 7, 0, 0, 0, TimeSpan.Zero);
                        actors.CreatedBy = "alice";
                        actors.UpdatedBy = "bob";

                        return $"{entity.OrderId.Value}|{entity.OrderCreated:yyyy-MM-dd}|{entity.Modified:yyyy-MM-dd}|{entity.value}|{entity.field}|{entity.Id}"
                            + $"\n{identity.Id.Value}|{timestamps.CreatedAt:yyyy-MM-dd}|{timestamps.UpdatedAt:yyyy-MM-dd}|{actors.CreatedBy}|{actors.UpdatedBy}";
                    }
                }
            }
            """;

        foreach (var version in new[] { LanguageVersion.CSharp8, LanguageVersion.Latest })
        {
            var options = GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(version);
            var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(options, Source));

            Assert.Empty(diagnostics);
            Assert.Empty(GeneratorHarness.Problems(output));
            Assert.Equal("42|2026-01-02|2026-06-07|alice|bob|mine\n42|2026-01-02|2026-06-07|alice|bob", GeneratorHarness.Invoke(output, "Consumer.Probe", "Run"));
        }
    }

    /// <summary>The subclass overrides every member, so the Entity does not compile unless all of them are virtual.</summary>
    [Fact]
    public void Virtual_members_can_be_overridden_and_stamping_reaches_the_overrides()
    {
        const string Source = """
            using System;
            using DreamBig.Entities;

            namespace Consumer
            {
                /// <summary>An Entity for a proxying ORM, with one renamed member.</summary>
                [Entity(Virtual = true, CreatedByName = "Author")]
                public partial class Target { }

                /// <summary>What a lazy-loading proxy does: override each member.</summary>
                public class Proxy : Target
                {
                    /// <summary>The setters that ran.</summary>
                    public string Log { get; private set; } = "";

                    /// <inheritdoc />
                    public override Guid Id { get => base.Id; set { Log += "Id "; base.Id = value; } }

                    /// <inheritdoc />
                    public override DateTimeOffset CreatedAt { get => base.CreatedAt; set { Log += "CreatedAt "; base.CreatedAt = value; } }

                    /// <inheritdoc />
                    public override DateTimeOffset? UpdatedAt { get => base.UpdatedAt; set { Log += "UpdatedAt "; base.UpdatedAt = value; } }

                    /// <inheritdoc />
                    public override string? Author { get => base.Author; set { Log += "Author "; base.Author = value; } }

                    /// <inheritdoc />
                    public override string? UpdatedBy { get => base.UpdatedBy; set { Log += "UpdatedBy "; base.UpdatedBy = value; } }
                }

                internal static class Probe
                {
                    public static string Run()
                    {
                        var entity = new Proxy();
                        ((IHasId<Guid>)entity).Id = Guid.Empty;
                        ((ITimestamped<DateTimeOffset>)entity).CreatedAt = default;
                        ((ITimestamped<DateTimeOffset>)entity).UpdatedAt = default;
                        ((IActorStamped<string?>)entity).CreatedBy = "alice";
                        ((IActorStamped<string?>)entity).UpdatedBy = "bob";
                        return entity.Log + entity.Author + " " + entity.UpdatedBy;
                    }
                }
            }
            """;

        var options = GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(LanguageVersion.CSharp8);
        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(options, Source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("Id CreatedAt UpdatedAt Author UpdatedBy alice bob", GeneratorHarness.Invoke(output, "Consumer.Probe", "Run"));
    }

    /// <summary>A sealed type cannot have virtual members (CS0549) and has no subclass to override them, so there the flag does nothing.</summary>
    [Theory]
    [InlineData("", "public partial class Target;", false)]
    [InlineData("Virtual = false", "public partial class Target;", false)]
    [InlineData("Virtual = true", "public partial class Target;", true)]
    [InlineData("Virtual = true", "public partial record Target;", true)]
    [InlineData("Virtual = true", "public abstract partial class Target;", true)]
    [InlineData("Virtual = true", "public sealed partial class Target;", false)]
    [InlineData("Virtual = true", "public partial record Target; public sealed partial record Target;", false)]
    public void Members_are_virtual_only_when_asked_and_possible(string settings, string declaration, bool expected)
    {
        var members = CompileEntity(settings, declaration: declaration).GetMembers().OfType<IPropertySymbol>()
            .Where(property => property.DeclaredAccessibility == Accessibility.Public)
            .ToList();

        Assert.Equal(5, members.Count);
        Assert.All(members, member => Assert.Equal(expected, member.IsVirtual));
    }

    /// <summary>
    /// The setter of every member has the chosen access, as reflection sees it, and setting each member through its
    /// interface changes what the Entity itself gives, also when the member is virtual or renamed. Nobody can derive
    /// from a sealed Entity, and the compiler warns about a protected member there (CS0628), so it gets a private setter.
    /// </summary>
    [Theory]
    [InlineData("", "class", "public")]
    [InlineData("SetterAccess = SetterAccess.Public", "class", "public")]
    [InlineData("SetterAccess = SetterAccess.Protected", "class", "protected")]
    [InlineData("SetterAccess = SetterAccess.Private", "class", "private")]
    [InlineData("SetterAccess = SetterAccess.Init", "class", "public init")]
    [InlineData("SetterAccess = SetterAccess.Public, Virtual = true", "class", "public")]
    [InlineData("SetterAccess = SetterAccess.Protected, Virtual = true", "class", "protected")]
    [InlineData("SetterAccess = SetterAccess.Private, Virtual = true", "class", "private")]
    [InlineData("SetterAccess = SetterAccess.Init, Virtual = true", "class", "public init")]
    [InlineData("SetterAccess = SetterAccess.Protected", "record", "protected")]
    [InlineData("SetterAccess = SetterAccess.Init", "record", "public init")]
    [InlineData("SetterAccess = SetterAccess.Protected, Virtual = true", "sealed", "private")]
    [InlineData("SetterAccess = SetterAccess.Init, Virtual = true", "sealed", "public init")]
    public void SetterAccess_sets_the_setter_of_every_member_and_stamping_still_works(string settings, string kind, string expected)
    {
        var declaration = kind switch { "record" => "partial record", "sealed" => "sealed partial class", _ => "partial class" };
        var source = $$"""
            using System;
            using System.Linq;
            using System.Reflection;
            using DreamBig.Entities;

            namespace Consumer
            {
                /// <summary>An Entity with two renamed members, one with a name that means something else in an accessor.</summary>
                [Entity(IdName = "{Entity}Id", UpdatedByName = "value"{{(settings.Length > 0 ? ", " + settings : "")}})]
                public {{declaration}} Target { }

                internal static class Probe
                {
                    public static string Run()
                    {
                        var entity = new Target();
                        IHasId<Guid> identity = entity;
                        ITimestamped<DateTimeOffset> timestamps = entity;
                        IActorStamped<string?> actors = entity;
                        identity.Id = new Guid("6f1c1a52-6a4e-4d43-9c2b-6a1f8b7f0c11");
                        timestamps.CreatedAt = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero);
                        timestamps.UpdatedAt = new DateTimeOffset(2026, 6, 7, 0, 0, 0, TimeSpan.Zero);
                        actors.CreatedBy = "alice";
                        actors.UpdatedBy = "bob";

                        return string.Join(", ", typeof(Target).GetProperties().Select(property => property.Name + ": " + Access(property.SetMethod!)))
                            + $"\n{entity.TargetId}|{entity.CreatedAt:yyyy-MM-dd}|{entity.UpdatedAt:yyyy-MM-dd}|{entity.CreatedBy}|{entity.value}"
                            + $"\n{identity.Id}|{timestamps.CreatedAt:yyyy-MM-dd}|{timestamps.UpdatedAt:yyyy-MM-dd}|{actors.CreatedBy}|{actors.UpdatedBy}";
                    }

                    private static string Access(MethodInfo setter) =>
                        (setter.IsPublic ? "public" : setter.IsFamily ? "protected" : setter.IsPrivate ? "private" : "other")
                        + (setter.ReturnParameter.GetRequiredCustomModifiers().Any(type => type.Name == "IsExternalInit") ? " init" : "");
                }
            }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        const string Values = "6f1c1a52-6a4e-4d43-9c2b-6a1f8b7f0c11|2026-01-02|2026-06-07|alice|bob";
        Assert.Equal(
            $"TargetId: {expected}, CreatedAt: {expected}, UpdatedAt: {expected}, CreatedBy: {expected}, value: {expected}\n{Values}\n{Values}",
            GeneratorHarness.Invoke(output, "Consumer.Probe", "Run"));
    }

    /// <summary>Sets every member where the case says. The compiler reports all five, or none.</summary>
    [Theory]
    [InlineData("Public", "outside", null)]
    [InlineData("Protected", "outside", "CS0272")]
    [InlineData("Private", "outside", "CS0272")]
    [InlineData("Init", "outside", "CS8852")]
    [InlineData("Protected", "subclass", null)]
    [InlineData("Private", "subclass", "CS0272")]
    [InlineData("Init", "subclass", "CS8852")]
    [InlineData("Private", "entity", null)]
    [InlineData("Init", "entity", "CS8852")]
    [InlineData("Protected", "initializer", "CS0272")]
    [InlineData("Private", "initializer", "CS0272")]
    [InlineData("Init", "initializer", null)]
    public void SetterAccess_decides_where_Consumer_code_can_set_the_members(string access, string where, string? error)
    {
        const string Assignments = "Id = default; CreatedAt = default; UpdatedAt = null; CreatedBy = null; UpdatedBy = null;";
        var outside = where switch
        {
            "outside" => Assignments.Replace("; ", "; entity.", StringComparison.Ordinal).Insert(0, "entity."),
            "initializer" => "_ = new Target { " + Assignments.Replace(';', ',') + " };",
            _ => "",
        };
        var source = $$"""
            using DreamBig.Entities;

            /// <summary>An Entity.</summary>
            [Entity(SetterAccess = SetterAccess.{{access}})]
            public partial class Target
            {
                internal void Set() { {{(where == "entity" ? Assignments : "")}} }
            }

            internal class Derived : Target
            {
                internal void SetInherited() { {{(where == "subclass" ? Assignments : "")}} }
            }

            internal static class Other
            {
                internal static void Set(Target entity) { {{outside}} }
            }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        Assert.Equal(error is null ? [] : Enumerable.Repeat(error, 5), GeneratorHarness.Problems(output).Select(problem => problem.Id));
    }

    /// <summary>
    /// Stamps both Soft delete interfaces and reads the values back through them and through the members, under the
    /// canonical names and renamed. Timestamps is off, which must not matter.
    /// </summary>
    [Theory]
    [InlineData("", "IsDeleted", "DeletedAt", "DeletedBy")]
    [InlineData(", IsDeletedName = \"Is{Entity}Gone\"", "IsOrderGone", "DeletedAt", "DeletedBy")]
    [InlineData(", DeletedAtName = \"{Entity}Deleted\"", "IsDeleted", "OrderDeleted", "DeletedBy")]
    [InlineData(", DeletedByName = \"Remover\"", "IsDeleted", "DeletedAt", "Remover")]
    [InlineData(", IsDeletedName = \"value\", DeletedAtName = \"field\", DeletedByName = \"event\"", "@value", "@field", "@event")]
    public void Soft_delete_can_be_stamped_through_its_interfaces_whatever_its_members_are_called(string names, string isDeleted, string deletedAt, string deletedBy)
    {
        var source = $$"""
            using System;
            using DreamBig.Entities;

            namespace Consumer
            {
                /// <summary>An Entity with Soft delete and without Timestamps.</summary>
                [Entity(UseSoftDelete = true, UseTimestamps = false, TimestampType = typeof(DateTime), ActorType = typeof(int){{names}})]
                public partial class Order { }

                internal static class Probe
                {
                    public static string Run()
                    {
                        var entity = new Order();
                        var fresh = $"{entity.{{isDeleted}}}|{entity.{{deletedAt}} is null}|{entity.{{deletedBy}} is null}";

                        ISoftDeletable<DateTime> deletion = entity;
                        IDeletionActorStamped<int?> actor = entity;
                        deletion.IsDeleted = true;
                        deletion.DeletedAt = new DateTime(2026, 6, 7);
                        actor.DeletedBy = 42;

                        return fresh
                            + $"\n{deletion.IsDeleted}|{deletion.DeletedAt:yyyy-MM-dd}|{actor.DeletedBy}"
                            + $"\n{entity.{{isDeleted}}}|{entity.{{deletedAt}}:yyyy-MM-dd}|{entity.{{deletedBy}}}";
                    }
                }
            }
            """;

        foreach (var version in new[] { LanguageVersion.CSharp8, LanguageVersion.Latest })
        {
            var options = GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(version);
            var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(options, source));

            Assert.Empty(diagnostics);
            Assert.Empty(GeneratorHarness.Problems(output));
            Assert.Equal("False|True|True\nTrue|2026-06-07|42\nTrue|2026-06-07|42", GeneratorHarness.Invoke(output, "Consumer.Probe", "Run"));
        }
    }

    /// <summary><c>Virtual</c> and <c>SetterAccess</c> apply to the members of the opt-in Member groups too, and Stamping still reaches them.</summary>
    [Theory]
    [InlineData("Public", Accessibility.Public, false)]
    [InlineData("Protected", Accessibility.Protected, false)]
    [InlineData("Private", Accessibility.Private, false)]
    [InlineData("Init", Accessibility.Public, true)]
    public void Opt_in_members_follow_Virtual_and_SetterAccess(string access, Accessibility setter, bool isInit)
    {
        var source = $$"""
            using System;
            using DreamBig.Entities;

            namespace Consumer
            {
                /// <summary>An Entity with Soft delete, one of its members renamed, and a Concurrency token.</summary>
                [Entity(UseSoftDelete = true, DeletedAtName = "Removed", UseConcurrencyToken = true, ConcurrencyTokenType = typeof(long), Virtual = true, SetterAccess = SetterAccess.{{access}})]
                public partial class Order { }

                internal static class Probe
                {
                    public static string Run()
                    {
                        var entity = new Order();
                        ((ISoftDeletable<DateTimeOffset>)entity).IsDeleted = true;
                        ((ISoftDeletable<DateTimeOffset>)entity).DeletedAt = new DateTimeOffset(2026, 6, 7, 0, 0, 0, TimeSpan.Zero);
                        ((IDeletionActorStamped<string?>)entity).DeletedBy = "alice";
                        ((IHasConcurrencyToken<long>)entity).ConcurrencyToken = 42;
                        return $"{entity.IsDeleted}|{entity.Removed:yyyy-MM-dd}|{entity.DeletedBy}|{entity.RowVersion}";
                    }
                }
            }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("True|2026-06-07|alice|42", GeneratorHarness.Invoke(output, "Consumer.Probe", "Run"));
        var type = output.GetTypeByMetadataName("Consumer.Order")!;
        Assert.All(["IsDeleted", "Removed", "DeletedBy", "RowVersion"], name =>
        {
            var member = type.GetMembers(name).OfType<IPropertySymbol>().Single();
            Assert.True(member.IsVirtual);
            Assert.Equal(setter, member.SetMethod!.DeclaredAccessibility);
            Assert.Equal(isInit, member.SetMethod.IsInitOnly);
        });
    }

    /// <summary>
    /// Each setting comes from <c>[Entity]</c> if set there, else from the Entity defaults, else it is the built-in
    /// default, also when the value set on <c>[Entity]</c> is the built-in one.
    /// </summary>
    [Theory]
    [InlineData("UseId = false", "", "CreatedAt: DateTimeOffset, UpdatedAt: DateTimeOffset?, CreatedBy: string?, UpdatedBy: string?")]
    [InlineData("UseTimestamps = false", "", "Id: Guid, CreatedBy: string?, UpdatedBy: string?")]
    [InlineData("UseActor = false", "", "Id: Guid, CreatedAt: DateTimeOffset, UpdatedAt: DateTimeOffset?")]
    [InlineData("IdType = typeof(string), TimestampType = typeof(DateTime), ActorType = typeof(Guid)", "", "Id: string?, CreatedAt: DateTime, UpdatedAt: DateTime?, CreatedBy: Guid?, UpdatedBy: Guid?")]
    [InlineData("IdType = typeof(long)", "UseActor = false", "Id: long, CreatedAt: DateTimeOffset, UpdatedAt: DateTimeOffset?")]
    [InlineData("UseId = false, UseTimestamps = false, UseActor = false", "UseId = true, UseTimestamps = true, UseActor = true", "Id: Guid, CreatedAt: DateTimeOffset, UpdatedAt: DateTimeOffset?, CreatedBy: string?, UpdatedBy: string?")]
    [InlineData("UseId = true, UseTimestamps = true, UseActor = true", "UseId = false, UseTimestamps = false, UseActor = false", "")]
    [InlineData("IdType = typeof(long), TimestampType = typeof(DateTime), ActorType = typeof(int)", "IdType = typeof(Guid), TimestampType = typeof(DateTimeOffset), ActorType = typeof(string)", "Id: Guid, CreatedAt: DateTimeOffset, UpdatedAt: DateTimeOffset?, CreatedBy: string?, UpdatedBy: string?")]
    [InlineData("UseId = false, IdType = typeof(long)", "UseId = true", "Id: long, CreatedAt: DateTimeOffset, UpdatedAt: DateTimeOffset?, CreatedBy: string?, UpdatedBy: string?")]
    [InlineData("UseId = false, UseTimestamps = false, UseSoftDelete = true, TimestampType = typeof(DateTime), ActorType = typeof(Guid)", "", "CreatedBy: Guid?, UpdatedBy: Guid?, IsDeleted: bool, DeletedAt: DateTime?, DeletedBy: Guid?")]
    [InlineData("UseId = false, UseTimestamps = false, UseSoftDelete = true", "UseActor = false", "IsDeleted: bool, DeletedAt: DateTimeOffset?")]
    [InlineData("UseId = false, UseTimestamps = false, UseActor = false, UseSoftDelete = true", "UseSoftDelete = false", "")]
    [InlineData("UseId = false, UseTimestamps = false, UseActor = false, UseSoftDelete = false", "UseSoftDelete = true", "IsDeleted: bool, DeletedAt: DateTimeOffset?")]
    [InlineData("UseId = false, UseTimestamps = false, UseSoftDelete = true, IsDeletedName = \"Gone\", DeletedAtName = \"{Entity}Gone\", DeletedByName = \"Remover\"", "UseActor = true, IsDeletedName = \"IsDeleted\"", "CreatedBy: string?, UpdatedBy: string?, IsDeleted: bool, TargetGone: DateTimeOffset?, Remover: string?")]
    [InlineData("UseId = false, UseTimestamps = false, UseActor = false, UseConcurrencyToken = true", "", "RowVersion: byte[]?")]
    [InlineData("UseId = false, UseTimestamps = false, UseActor = false, UseConcurrencyToken = true", "UseConcurrencyToken = false", "")]
    [InlineData("UseId = false, UseTimestamps = false, UseActor = false, UseConcurrencyToken = false", "UseConcurrencyToken = true", "RowVersion: byte[]?")]
    [InlineData("UseId = false, UseTimestamps = false, UseActor = false, ConcurrencyTokenType = typeof(long), ConcurrencyTokenName = \"{Entity}Version\"", "", "")]
    [InlineData("UseId = false, UseTimestamps = false, UseActor = false, ConcurrencyTokenType = typeof(long), ConcurrencyTokenName = \"{Entity}Version\"", "UseConcurrencyToken = true", "TargetVersion: long")]
    [InlineData("UseId = false, UseTimestamps = false, UseActor = false, UseConcurrencyToken = true, ConcurrencyTokenType = typeof(long), ConcurrencyTokenName = \"Version\"", "ConcurrencyTokenType = typeof(byte[]), ConcurrencyTokenName = \"RowVersion\"", "RowVersion: byte[]?")]
    [InlineData("", "", "Id: Guid, CreatedAt: DateTimeOffset, UpdatedAt: DateTimeOffset?, CreatedBy: string?, UpdatedBy: string?")]
    public void Entity_defaults_apply_to_the_settings_an_Entity_does_not_set(string defaults, string settings, string members)
    {
        var type = CompileEntity(settings, $"[assembly: DreamBig.Entities.EntityDefaults({defaults})]");

        Assert.Equal(members, string.Join(", ", PublicProperties(type).Select(property => $"{property.Name}: {ShortName(property.Type)}")));
    }

    /// <summary>A Name template on the Entity defaults is expanded for each Entity; each template is overridden on its own.</summary>
    [Fact]
    public void Name_templates_on_the_Entity_defaults_are_expanded_for_each_Entity()
    {
        const string Source = """
            [assembly: DreamBig.Entities.EntityDefaults(IdName = "{Entity}Id", CreatedAtName = "Created", UpdatedAtName = "Updated", CreatedByName = "{Entity}Author", UpdatedByName = "Editor")]

            /// <summary>An Entity that sets nothing itself.</summary>
            [DreamBig.Entities.Entity]
            public partial class Order;

            /// <summary>An Entity that overrides two names, one of them with the built-in default.</summary>
            [DreamBig.Entities.Entity(IdName = "Id", CreatedByName = "{Entity}Creator")]
            public partial class Invoice;
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["OrderId", "Created", "Updated", "OrderAuthor", "Editor"], PublicPropertyNames(output.GetTypeByMetadataName("Order")!));
        Assert.Equal(["Id", "Created", "Updated", "InvoiceCreator", "Editor"], PublicPropertyNames(output.GetTypeByMetadataName("Invoice")!));
    }

    [Fact]
    public void Entity_defaults_in_a_file_of_their_own_apply_to_every_Entity_in_the_assembly()
    {
        const string First = """
            namespace Consumer;

            /// <summary>An Entity that sets nothing itself.</summary>
            [global::DreamBig.Entities.Entity]
            public partial class First;

            /// <summary>An Entity that overrides one default.</summary>
            [global::DreamBig.Entities.Entity(UseId = true)]
            public partial class Second;
            """;
        const string Defaults = """
            using DreamBig.Entities;
            using Defaults = DreamBig.Entities.EntityDefaultsAttribute;

            [assembly: System.CLSCompliant(false)]
            [assembly: Defaults(UseId = false, UseActor = false)]
            """;
        const string Third = """
            /// <summary>An Entity in another file and namespace.</summary>
            [DreamBig.Entities.Entity]
            public partial class Third;
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(First, Defaults, Third));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["CreatedAt", "UpdatedAt"], EntityInterfaces(output, "Consumer.First"));
        Assert.Equal(["Id", "CreatedAt", "UpdatedAt"], EntityInterfaces(output, "Consumer.Second"));
        Assert.Equal(["CreatedAt", "UpdatedAt"], EntityInterfaces(output, "Third"));
    }

    [Fact]
    public void Reports_DBENT001_on_the_name_of_an_Entity_that_is_not_partial()
    {
        const string Source = """
            namespace Consumer;

            [global::DreamBig.Entities.Entity]
            public class Target;
            """;

        var (_, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        AssertReported(Assert.Single(diagnostics), "DBENT001", Source, "Target", line: 3, "public class ".Length);
        Assert.Equal("The Entity 'Consumer.Target' must be declared partial so DreamBig.Entities can add its members", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    [Fact]
    public void Reports_DBENT001_on_the_name_of_a_containing_type_that_is_not_partial()
    {
        const string Source = """
            namespace Consumer;

            public class Outer
            {
                [global::DreamBig.Entities.Entity]
                public partial class Target;
            }
            """;

        var (_, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        AssertReported(Assert.Single(diagnostics), "DBENT001", Source, "Outer", line: 2, "public class ".Length);
        Assert.Equal("Type 'Consumer.Outer' must be declared partial so DreamBig.Entities can add the members of the Entity 'Consumer.Outer.Target'", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    [Theory]
    [InlineData("partial struct")]
    [InlineData("partial record struct")]
    [InlineData("struct")]
    public void Reports_DBENT002_on_the_name_of_a_struct_or_record_struct(string declaration)
    {
        var source = $$"""
            namespace Consumer;

            [global::DreamBig.Entities.Entity]
            public {{declaration}} Target { }
            """;

        var (_, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        AssertReported(Assert.Single(diagnostics), "DBENT002", source, "Target", line: 3, $"public {declaration} ".Length);
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    [Fact]
    public void Reports_DBENT002_on_the_name_of_a_static_class_and_still_generates_the_other_Entities()
    {
        const string Source = """
            namespace Consumer;

            /// <summary>A static class.</summary>
            [global::DreamBig.Entities.Entity]
            public static partial class Target;

            /// <summary>An Entity that is not static.</summary>
            [global::DreamBig.Entities.Entity]
            public partial class Other;
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        AssertReported(Assert.Single(diagnostics), "DBENT002", Source, "Target", line: 4, "public static partial class ".Length);
        Assert.Equal("'Consumer.Target' is a static class, but [Entity] applies only to a class or record class that can have instances; remove the static modifier, or remove [Entity]", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("Consumer.Other.ENT.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));
    }

    [Fact]
    public void Reports_DBENT002_on_the_part_of_a_static_class_that_has_the_static_modifier()
    {
        const string StaticPart = "namespace Consumer;\n\n/// <summary>A static class.</summary>\npublic static partial class Target;";
        const string EntityPart = "namespace Consumer;\n\n[global::DreamBig.Entities.Entity]\npublic partial class Target;";

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(StaticPart, EntityPart));

        AssertReported(Assert.Single(diagnostics), "DBENT002", StaticPart, "Target", line: 3, "public static partial class ".Length);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    [Fact]
    public void Reports_DBENT003_on_the_name_of_an_Entity_in_a_project_below_CSharp_8()
    {
        const string Source = """
            namespace Consumer
            {
                [global::DreamBig.Entities.Entity]
                public partial class Target { }
            }
            """;

        var options = GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(LanguageVersion.CSharp7_3);
        var (_, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(options, Source));

        AssertReported(Assert.Single(diagnostics), "DBENT003", Source, "Target", line: 3, "    public partial class ".Length);
        Assert.Contains("C# 7.3", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    [Fact]
    public void Reports_DBENT004_on_the_name_of_a_file_local_Entity_and_still_generates_the_other_Entities()
    {
        const string Source = """
            namespace Consumer;

            [global::DreamBig.Entities.Entity]
            file partial class Target;

            /// <summary>An Entity that is not file-local.</summary>
            [global::DreamBig.Entities.Entity]
            public partial class Other;
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        AssertReported(Assert.Single(diagnostics), "DBENT004", Source, "Target", line: 3, "file partial class ".Length);
        Assert.Equal("The Entity 'Consumer.Target' is file-local, so DreamBig.Entities cannot add its members; remove the file modifier, for example by declaring it internal", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("Consumer.Other.ENT.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));
        Assert.Equal(5, EntityInterfaces(output, "Consumer.Other").Count());
    }

    [Fact]
    public void Reports_DBENT004_on_the_name_of_a_file_local_type_containing_an_Entity()
    {
        const string Source = """
            namespace Consumer;

            file partial class Outer
            {
                public partial class Middle
                {
                    [global::DreamBig.Entities.Entity]
                    public partial class Target;
                }
            }

            /// <summary>An Entity that is not file-local.</summary>
            [global::DreamBig.Entities.Entity]
            public partial class Other;
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        AssertReported(Assert.Single(diagnostics), "DBENT004", Source, "Outer", line: 2, "file partial class ".Length);
        Assert.Equal("Type 'Consumer.Outer' is file-local, so DreamBig.Entities cannot add the members of the Entity 'Consumer.Outer.Middle.Target'; remove the file modifier, for example by declaring it internal", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("Consumer.Other.ENT.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));
    }

    [Theory]
    [InlineData("TimestampType = typeof(long)", "long")]
    [InlineData("TimestampType = typeof(global::System.DateTime?)", "System.DateTime?")]
    [InlineData("TimestampType = typeof(global::Consumer.DateTime)", "Consumer.DateTime")]
    [InlineData("TimestampType = typeof(global::System.Collections.Generic.List<>)", "System.Collections.Generic.List<>")]
    [InlineData("TimestampType = typeof(global::System.Nullable<>)", "System.Nullable<>")]
    [InlineData("TimestampType = null!", "null")]
    public void Reports_DBENT005_on_a_TimestampType_that_is_not_a_supported_type(string argument, string type)
    {
        var source = $$"""
            namespace Consumer;

            [global::DreamBig.Entities.Entity(IdType = typeof(int), {{argument}})]
            public partial class Target;

            public struct DateTime;
            """;

        var (_, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        AssertReported(Assert.Single(diagnostics), "DBENT005", source, argument, line: 2, "[global::DreamBig.Entities.Entity(IdType = typeof(int), ".Length);
        Assert.Equal($"The Entity 'Consumer.Target' has TimestampType '{type}', but timestamps can only be System.DateTimeOffset or System.DateTime; use one of those types", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    /// <summary>
    /// The error is on the Entity defaults, once, however many Entities use them. An Entity with a
    /// <c>TimestampType</c> of its own does not use the wrong one, so it is still generated.
    /// </summary>
    [Theory]
    [InlineData("TimestampType = typeof(long)", "long")]
    [InlineData("TimestampType = null!", "null")]
    public void Reports_DBENT005_once_on_Entity_defaults_with_an_unsupported_TimestampType(string argument, string type)
    {
        var source = $$"""
            [assembly: DreamBig.Entities.EntityDefaults(UseId = false, {{argument}})]

            /// <summary>An Entity that uses the wrong default.</summary>
            [DreamBig.Entities.Entity]
            public partial class First;

            /// <summary>Another one.</summary>
            [DreamBig.Entities.Entity]
            public partial class Second;

            /// <summary>An Entity that overrides it.</summary>
            [DreamBig.Entities.Entity(TimestampType = typeof(System.DateTime))]
            public partial class Third;
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        AssertReported(Assert.Single(diagnostics), "DBENT005", source, argument, line: 0, "[assembly: DreamBig.Entities.EntityDefaults(UseId = false, ".Length);
        Assert.Equal($"The Entity defaults have TimestampType '{type}', but timestamps can only be System.DateTimeOffset or System.DateTime; use one of those types", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("Third.ENT.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));
    }

    [Theory]
    [InlineData("\"\"", "")]
    [InlineData("\" \"", " ")]
    [InlineData("null!", "null")]
    [InlineData("\"{entity}Id\"", "{entity}Id")]
    [InlineData("\"{Name}Id\"", "{Name}Id")]
    [InlineData("\"{}Id\"", "{}Id")]
    [InlineData("\"{Entity\"", "{Entity")]
    [InlineData("\"Entity}\"", "Entity}")]
    [InlineData("\"{{Entity}}Id\"", "{{Entity}}Id")]
    [InlineData("\"1{Entity}\"", "1{Entity}")]
    [InlineData("\"{Entity} Id\"", "{Entity} Id")]
    [InlineData("\"{Entity}-Id\"", "{Entity}-Id")]
    [InlineData("\"@event\"", "@event")]
    [InlineData("\"Id; }\"", "Id; }")]
    public void Reports_DBENT006_on_a_Name_template_that_does_not_give_an_identifier(string value, string pattern)
    {
        var argument = "IdName = " + value;
        var source = $$"""
            namespace Consumer;

            [global::DreamBig.Entities.Entity(UseActor = false, {{argument}})]
            public partial class Target;
            """;

        var (_, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        AssertReported(Assert.Single(diagnostics), "DBENT006", source, argument, line: 2, "[global::DreamBig.Entities.Entity(UseActor = false, ".Length);
        Assert.Equal($"The Entity 'Consumer.Target' has IdName '{pattern}', which does not give a valid C# identifier; use only letters, digits and underscores, with no digit first, and '{{Entity}}' for the Entity's name", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    /// <summary>As for <c>TimestampType</c>: the error is on the Entity defaults, once, and only Entities that use the wrong template are left out.</summary>
    [Fact]
    public void Reports_DBENT006_once_on_Entity_defaults_with_an_invalid_Name_template()
    {
        const string Source = """
            [assembly: DreamBig.Entities.EntityDefaults(UseId = false, CreatedByName = "{User}")]

            /// <summary>An Entity that uses the wrong default.</summary>
            [DreamBig.Entities.Entity]
            public partial class First;

            /// <summary>An Entity that overrides another template only.</summary>
            [DreamBig.Entities.Entity(UpdatedByName = "Editor")]
            public partial class Second;

            /// <summary>An Entity that overrides it.</summary>
            [DreamBig.Entities.Entity(CreatedByName = "Author")]
            public partial class Third;
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        AssertReported(Assert.Single(diagnostics), "DBENT006", Source, "CreatedByName = \"{User}\"", line: 0, "[assembly: DreamBig.Entities.EntityDefaults(UseId = false, ".Length);
        Assert.Equal("The Entity defaults have CreatedByName '{User}', which does not give a valid C# identifier; use only letters, digits and underscores, with no digit first, and '{Entity}' for the Entity's name", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("Third.ENT.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));
    }

    [Fact]
    public void Entity_defaults_report_every_invalid_setting_at_once()
    {
        const string Source = """
            [assembly: DreamBig.Entities.EntityDefaults(TimestampType = typeof(int), IdName = "", UpdatedAtName = "a b")]

            /// <summary>An Entity that overrides two of the three.</summary>
            [DreamBig.Entities.Entity(TimestampType = typeof(System.DateTime), IdName = "Id")]
            public partial class Target;
            """;

        var (_, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Equal(["DBENT005 TimestampType = typeof(int)", "DBENT006 IdName = \"\"", "DBENT006 UpdatedAtName = \"a b\""], Reported(diagnostics, Source));
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    private const string NeedsCSharp9 = "C# 9 or later (the project uses C# 8.0)";
    private const string NeedsIsExternalInit = "the type System.Runtime.CompilerServices.IsExternalInit (declare it in the project)";

    [Theory]
    [InlineData(LanguageVersion.CSharp8, false, NeedsCSharp9)]
    [InlineData(LanguageVersion.CSharp9, true, NeedsIsExternalInit)]
    [InlineData(LanguageVersion.CSharp8, true, NeedsCSharp9 + " and " + NeedsIsExternalInit)]
    public void Reports_DBENT007_on_SetterAccess_Init_where_init_accessors_are_not_available(LanguageVersion version, bool netStandard20, string needs)
    {
        const string Argument = "SetterAccess = DreamBig.Entities.SetterAccess.Init";
        const string Source = $$"""
            namespace Consumer
            {
                [DreamBig.Entities.Entity(UseActor = false, {{Argument}})]
                public partial class Target { }
            }
            """;

        var compilation = GeneratorHarness.Compile(GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(version), Source);
        var (_, diagnostics, driver) = GeneratorHarness.Run(netStandard20 ? GeneratorHarness.OnNetStandard20(compilation) : compilation);

        AssertReported(Assert.Single(diagnostics), "DBENT007", Source, Argument, line: 2, "    [DreamBig.Entities.Entity(UseActor = false, ".Length);
        Assert.Equal($"The Entity 'Consumer.Target' has SetterAccess 'Init', which needs {needs}; add what is missing or choose another SetterAccess", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    /// <summary>As for <c>TimestampType</c>: the error is on the Entity defaults, once, and only Entities that use the wrong value are left out.</summary>
    [Fact]
    public void Reports_DBENT007_once_on_Entity_defaults_with_SetterAccess_Init_where_init_accessors_are_not_available()
    {
        const string Source = """
            using DreamBig.Entities;

            [assembly: EntityDefaults(UseId = false, SetterAccess = SetterAccess.Init)]

            /// <summary>An Entity that uses the wrong default.</summary>
            [Entity]
            public partial class First { }

            /// <summary>Another one.</summary>
            [Entity]
            public partial class Second { }

            /// <summary>An Entity that overrides it.</summary>
            [Entity(SetterAccess = SetterAccess.Private)]
            public partial class Third { }
            """;

        var options = GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(LanguageVersion.CSharp8);
        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(options, Source));

        AssertReported(Assert.Single(diagnostics), "DBENT007", Source, "SetterAccess = SetterAccess.Init", line: 2, "[assembly: EntityDefaults(UseId = false, ".Length);
        Assert.Equal($"The Entity defaults have SetterAccess 'Init', which needs {NeedsCSharp9}; add what is missing or choose another SetterAccess", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("Third.ENT.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));
    }

    private const string InitArgument = "SetterAccess = DreamBig.Entities.SetterAccess.Init";
    private const string InitEntity = $$"""
        /// <summary>An init-only Entity.</summary>
        [DreamBig.Entities.Entity({{InitArgument}})]
        public partial class Target { }
        """;

    /// <summary>
    /// The compiler takes <c>IsExternalInit</c> from the project, else from the framework, else from the one library
    /// that has a usable one, so a project on an older framework can always declare it itself.
    /// </summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, true, "public", "public")]
    [InlineData(true, false, "public")]
    [InlineData(true, false, "public", "internal")]
    [InlineData(false, false, "public")]
    [InlineData(false, false, "public", "public")]
    public void SetterAccess_Init_works_where_the_compiler_finds_an_IsExternalInit(bool netStandard20, bool inProject, params string[] inLibraries)
    {
        var (output, diagnostics, driver) = GeneratorHarness.Run(CompileInitEntity(netStandard20, inProject, inLibraries));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Single(driver.GetRunResult().GeneratedTrees);
    }

    /// <summary>
    /// An internal one in a library is of no use to the project, and many libraries have one. Of two public ones the
    /// compiler takes neither.
    /// </summary>
    [Theory]
    [InlineData("internal")]
    [InlineData("public", "public")]
    public void Reports_DBENT007_where_the_compiler_cannot_use_the_IsExternalInit_of_the_libraries(params string[] inLibraries)
    {
        var (output, diagnostics, driver) = GeneratorHarness.Run(CompileInitEntity(netStandard20: true, inProject: false, inLibraries));

        AssertReported(Assert.Single(diagnostics), "DBENT007", InitEntity, InitArgument, line: 1, "[DreamBig.Entities.Entity(".Length);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    /// <summary>
    /// Compiles <see cref="InitEntity"/> with C# 9, with an <c>IsExternalInit</c> in the project if asked, and one of the
    /// given accessibility in each of the libraries it references.
    /// </summary>
    private static CSharpCompilation CompileInitEntity(bool netStandard20, bool inProject, string[] inLibraries)
    {
        var options = GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(LanguageVersion.CSharp9);

        return Compile(inProject ? [InitEntity, IsExternalInit("internal")] : [InitEntity])
            .AddReferences(inLibraries.Select((access, i) => Compile(IsExternalInit(access)).WithAssemblyName($"Library{i}").ToMetadataReference()));

        CSharpCompilation Compile(params string[] sources)
        {
            var compilation = GeneratorHarness.Compile(options, sources);
            return netStandard20 ? GeneratorHarness.OnNetStandard20(compilation) : compilation;
        }

        static string IsExternalInit(string access) => $$"""
            namespace System.Runtime.CompilerServices
            {
                /// <summary>Lets the compiler accept init accessors.</summary>
                {{access}} static class IsExternalInit { }
            }
            """;
    }

    /// <summary>Types for <c>IdType</c> and the settings like it, in a project that allows unsafe code.</summary>
    private const string MemberTypes = """
        public static class Tools { public class Nested; }
        public ref struct Window;
        public class Box<T> { public class Inner; }
        internal class Secret { public class Nested; }
        internal struct SecretKey;
        file class Local { public class Nested; }
        """;

    /// <summary>A type that is wrong whatever the Entity is an error on the argument, also when the setting has no effect.</summary>
    [Theory]
    [InlineData("void", "void", "'void' is not the type of a value")]
    [InlineData("List<>", "System.Collections.Generic.List<>", "'System.Collections.Generic.List<>' is a generic type without its type arguments")]
    [InlineData("Nullable<>", "System.Nullable<>", "'System.Nullable<>' is a generic type without its type arguments")]
    [InlineData("Box<>.Inner", "Box<>.Inner", "'Box<>.Inner' is a generic type without its type arguments")]
    [InlineData("Tools", "Tools", "'Tools' is a static class")]
    [InlineData("Tools[]", "Tools[]", "'Tools' is a static class")]
    [InlineData("Span<int>", "System.Span<int>", "'System.Span<int>' is a ref struct")]
    [InlineData("Window", "Window", "'Window' is a ref struct")]
    [InlineData("List<Span<int>>", "System.Collections.Generic.List<System.Span<int>>", "'System.Span<int>' is a ref struct")]
    [InlineData("TypedReference", "System.TypedReference", "'System.TypedReference' is a ref struct")]
    [InlineData("Action<TypedReference>", "System.Action<System.TypedReference>", "'System.TypedReference' is a ref struct")]
    [InlineData("int*", "int*", "'int*' is a pointer type")]
    [InlineData("delegate*<void>", "delegate*<void>", "'delegate*<void>' is a pointer type")]
    [InlineData("int*[]", "int*[]", "'int*' is a pointer type")]
    [InlineData("Box<int*[]>.Inner", "Box<int*[]>.Inner", "'int*' is a pointer type")]
    [InlineData("List<dynamic>", "System.Collections.Generic.List<dynamic>", "an interface of the Entity cannot use 'dynamic'")]
    [InlineData("dynamic[]", "dynamic[]", "an interface of the Entity cannot use 'dynamic'")]
    [InlineData("Action<Span<dynamic>>", "System.Action<System.Span<dynamic>>", "an interface of the Entity cannot use 'dynamic'")]
    public void Reports_DBENT015_on_a_type_that_no_generated_member_can_have(string type, string name, string reason)
    {
        foreach (var (setting, flag) in new[] { ("IdType", "UseId"), ("ActorType", "UseActor"), ("ConcurrencyTokenType", "UseConcurrencyToken") })
        {
            foreach (var use in new[] { "true", "false" })
            {
                var argument = $"{setting} = typeof({type})";
                var (source, output, diagnostics, driver) = RunWithMemberTypes($"[Entity({flag} = {use}, {argument})]", "public partial class Target;");

                AssertReported(Assert.Single(diagnostics), "DBENT015", source, argument, line: 4, $"[Entity({flag} = {use}, ".Length);
                Assert.Equal($"The Entity 'Target' has {setting} '{name}', which a generated member cannot have because {reason}; use another type", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
                Assert.Empty(driver.GetRunResult().GeneratedTrees);
                AssertOnlyProblemsOnLine(output, 4);
            }
        }
    }

    [Theory]
    [InlineData("IdType")]
    [InlineData("ActorType")]
    [InlineData("ConcurrencyTokenType")]
    public void Reports_DBENT015_once_on_Entity_defaults_with_a_type_that_no_generated_member_can_have(string setting)
    {
        var argument = $"{setting} = typeof(void)";
        var source = $$"""
            [assembly: DreamBig.Entities.EntityDefaults(UseConcurrencyToken = true, {{argument}})]

            /// <summary>An Entity that uses the wrong default.</summary>
            [DreamBig.Entities.Entity]
            public partial class First;

            /// <summary>Another one, although it has none of the members.</summary>
            [DreamBig.Entities.Entity(UseId = false, UseActor = false, UseConcurrencyToken = false)]
            public partial class Second;

            /// <summary>An Entity that overrides it.</summary>
            [DreamBig.Entities.Entity({{setting}} = typeof(int))]
            public partial class Third;
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        AssertReported(Assert.Single(diagnostics), "DBENT015", source, argument, line: 0, "[assembly: DreamBig.Entities.EntityDefaults(UseConcurrencyToken = true, ".Length);
        Assert.Equal($"The Entity defaults have {setting} 'void', which a generated member cannot have because 'void' is not the type of a value; use another type", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("Third.ENT.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));
    }

    private const string LessAccessible = "it is less accessible than the Entity; make it at least as accessible";
    private const string FileLocal = "it is file-local; remove the file modifier and make it at least as accessible as the Entity";

    /// <summary>A type that only this Entity cannot have is an error on the Entity's argument.</summary>
    [Theory]
    [InlineData("Secret", "Secret", LessAccessible)]
    [InlineData("List<Secret>", "System.Collections.Generic.List<Secret>", LessAccessible)]
    [InlineData("Secret[]", "Secret[]", LessAccessible)]
    [InlineData("Secret.Nested", "Secret.Nested", LessAccessible)]
    [InlineData("Box<Secret>.Inner", "Box<Secret>.Inner", LessAccessible)]
    [InlineData("(Secret, int)", "(Secret, int)", LessAccessible)]
    [InlineData("SecretKey?", "SecretKey?", LessAccessible)]
    [InlineData("Local", "Local", FileLocal)]
    [InlineData("List<Local>", "System.Collections.Generic.List<Local>", FileLocal)]
    [InlineData("Local[]", "Local[]", FileLocal)]
    [InlineData("Local.Nested", "Local.Nested", FileLocal)]
    public void Reports_DBENT015_on_a_type_that_members_of_this_Entity_cannot_have(string type, string name, string reason)
    {
        foreach (var settings in new[] { "IdType", "ActorType", "UseSoftDelete = true, ActorType", "UseConcurrencyToken = true, ConcurrencyTokenType" })
        {
            var setting = settings.Split(' ')[^1];
            var argument = $"{setting} = typeof({type})";
            var (source, output, diagnostics, driver) = RunWithMemberTypes($"[Entity({settings} = typeof({type}))]", "public partial class Target;");

            AssertReported(Assert.Single(diagnostics), "DBENT015", source, argument, line: 4, "[Entity(".Length + settings.Length - setting.Length);
            Assert.Equal($"The Entity 'Target' has {setting} '{name}', which its generated members cannot have because {reason}, or use another type", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
            Assert.Empty(driver.GetRunResult().GeneratedTrees);
            Assert.Empty(GeneratorHarness.Problems(output));
        }
    }

    [Fact]
    public void Reports_DBENT015_on_the_name_of_each_Entity_that_cannot_have_a_type_from_the_Entity_defaults()
    {
        const string Source = """
            #pragma warning disable CS1591
            using DreamBig.Entities;
            [assembly: EntityDefaults(IdType = typeof(Secret))]
            [Entity] public partial class First;
            [Entity(IdName = "Key")] public partial class Second;
            [Entity] internal partial class Internal;
            [Entity(IdType = typeof(int))] public partial class WithOwnType;
            [Entity(UseId = false)] public partial class WithoutId;
            internal partial class Outer { [Entity] public partial class Nested; }
            internal class Secret;
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Equal(["DBENT015 First", "DBENT015 Second"], Reported(diagnostics, Source));
        var first = Assert.Single(diagnostics, diagnostic => diagnostic.Location.GetLineSpan().StartLinePosition.Line == 3);
        AssertReported(first, "DBENT015", Source, "First", line: 3, "[Entity] public partial class ".Length);
        Assert.Equal($"The Entity 'First' has IdType 'Secret' from the Entity defaults, which its generated members cannot have because {LessAccessible}, or set IdType on 'First' itself", first.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(
            ["Internal.ENT.g.cs", "Outer+Nested.ENT.g.cs", "WithOwnType.ENT.g.cs", "WithoutId.ENT.g.cs"],
            driver.GetRunResult().GeneratedTrees.Select(tree => Path.GetFileName(tree.FilePath)).Order(StringComparer.Ordinal));
    }

    /// <summary>A setting that gives the Entity no member cannot break the generated code.</summary>
    [Theory]
    [InlineData("[Entity(UseId = false, IdType = typeof(Secret))]", "public partial class Target;")]
    [InlineData("[Entity(UseId = false, IdType = typeof(Local))]", "public partial class Target;")]
    [InlineData("[Entity(UseActor = false, UseSoftDelete = true, ActorType = typeof(Secret))]", "public partial class Target;")]
    [InlineData("[Entity(ConcurrencyTokenType = typeof(Secret))]", "public partial class Target;")]
    [InlineData("[Entity(IdType = typeof(Secret))]", "public partial class Target { internal Secret? Id { get; set; } }", "DBENT008")]
    [InlineData("[Entity] public partial class Animal; [Entity(IdType = typeof(Secret))]", "public partial class Target : Animal;", "DBENT010")]
    public void A_type_that_members_of_this_Entity_cannot_have_is_no_error_without_such_members(string attribute, string declaration, params string[] expected)
    {
        var (_, output, diagnostics, driver) = RunWithMemberTypes(attribute, declaration);

        Assert.Equal(expected, diagnostics.Select(diagnostic => diagnostic.Id));
        Assert.Contains(driver.GetRunResult().GeneratedTrees, tree => Path.GetFileName(tree.FilePath) == "Target.ENT.g.cs");
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    /// <summary>The base Entity decides the type of <c>DeletedBy</c>, and can itself have it in a member that is not public.</summary>
    [Theory]
    [InlineData("[Entity(UseSoftDelete = true)]", "Target", "The Entity 'Target' has ActorType 'Secret' from its base Entity 'Animal', which its generated members cannot have because " + LessAccessible + ", or change ActorType for 'Animal'")]
    [InlineData("[Entity(UseSoftDelete = true, ActorType = typeof(Secret))]", "ActorType = typeof(Secret)", "The Entity 'Target' has ActorType 'Secret' from its base Entity 'Animal', which its generated members cannot have because " + LessAccessible + ", or change ActorType for 'Animal'")]
    public void Reports_DBENT015_on_a_type_that_the_base_Entity_decides(string attribute, string text, string message)
    {
        const string Animal = "[Entity(ActorType = typeof(Secret))] public partial class Animal { internal Secret? CreatedBy { get; set; } internal Secret? UpdatedBy { get; set; } } ";

        var (source, output, diagnostics, driver) = RunWithMemberTypes(Animal + attribute, "public partial class Target : Animal;");

        Assert.Equal(["DBENT008 Animal", $"DBENT015 {text}"], Reported(diagnostics, source));
        Assert.Equal(message, Assert.Single(diagnostics, diagnostic => diagnostic.Id == "DBENT015").GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal("Animal.ENT.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    [Theory]
    [InlineData("public", "int?")]
    [InlineData("public", "string")]
    [InlineData("public", "int[]")]
    [InlineData("public", "string[,]")]
    [InlineData("public", "nint")]
    [InlineData("public", "Dictionary<string, List<int?>>")]
    [InlineData("public", "(int Number, string Name)")]
    [InlineData("public", "Action<Span<int>>")]
    [InlineData("public", "Tools.Nested")]
    [InlineData("public", "Box<int>.Inner")]
    [InlineData("internal", "Secret")]
    [InlineData("internal", "SecretKey")]
    [InlineData("internal", "List<Secret[]>")]
    public void A_type_that_the_members_can_have_is_no_error(string accessibility, string type)
    {
        foreach (var settings in new[] { "IdType", "UseSoftDelete = true, ActorType", "UseConcurrencyToken = true, ConcurrencyTokenType" })
        {
            var (_, output, diagnostics, driver) = RunWithMemberTypes($"[Entity({settings} = typeof({type}))]", $"{accessibility} partial class Target;");

            Assert.Empty(diagnostics);
            Assert.Single(driver.GetRunResult().GeneratedTrees);
            Assert.Empty(GeneratorHarness.Problems(output));
        }
    }

    /// <summary>The generator has to agree with the compiler about every mix of accessibilities, so the compiler gives the expected result here.</summary>
    [Fact]
    public void Reports_DBENT015_exactly_where_the_compiler_finds_a_property_type_less_accessible()
    {
        string[] accessibilities = ["public", "internal", "protected", "private", "protected internal", "private protected"];

        string[] types = ["Family.InFamily", "IFamily.InInterface", "Outer.InOuter", "Outer.Middle.InMiddle", "List<Outer.InOuter>"];
        string[] outerAccessibilities = ["public", "internal"];
        bool[] places = [false, true];

        // A class also inherits from the interface, but only through its base class.
        (string Outer, string Middle)[] containers = [("class", "class"), ("interface", "interface"), ("interface", "class")];
        var cases =
            from container in containers
            from outer in outerAccessibilities
            from entity in accessibilities
            from secret in accessibilities
            from type in types
            from inMiddle in places
            select (container, outer, entity, secret, type, inMiddle);
        var results = new List<(string Container, bool IsLessAccessible)>();
        foreach (var (container, outer, entity, secret, type, inMiddle) in cases)
        {
            string Source(string attribute, string property)
            {
                var target = $"{attribute} {entity} partial class Target {{ {property} }}";
                return $$"""
                    #pragma warning disable
                    using System.Collections.Generic;
                    public interface IFamily { {{secret}} class InInterface; }
                    public class Family : IFamily { {{secret}} class InFamily; }
                    {{outer}} partial {{container.Outer}} Outer : {{(container.Outer == "class" ? "Family" : "IFamily")}}
                    {
                        {{secret}} class InOuter;
                        {{(inMiddle ? string.Empty : target)}}
                        {{entity}} partial {{container.Middle}} Middle : Outer { {{secret}} class InMiddle; {{(inMiddle ? target : string.Empty)}} }
                    }
                    """;
            }

            // Where the attribute cannot name the type at all, the compiler reports that instead.
            var attribute = $"[DreamBig.Entities.Entity(UseTimestamps = false, UseActor = false, IdType = typeof({type}))]";
            if (GeneratorHarness.Problems(GeneratorHarness.Compile(Source(attribute, string.Empty))).Any())
            {
                continue;
            }

            var isLessAccessible = GeneratorHarness.Problems(GeneratorHarness.Compile(Source(string.Empty, $"public {type} Id {{ get; set; }}"))).Any(problem => problem.Id == "CS0053");
            var source = Source(attribute, string.Empty);
            var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

            Assert.True(isLessAccessible == diagnostics.Any(diagnostic => diagnostic.Id == "DBENT015"), source);
            Assert.DoesNotContain(GeneratorHarness.Problems(output), problem => problem.Severity == DiagnosticSeverity.Error);
            results.Add((container.Outer, isLessAccessible));
        }

        foreach (var container in results.GroupBy(result => result.Container, result => result.IsLessAccessible))
        {
            Assert.True(container.Count(isLessAccessible => isLessAccessible) > 50, $"Too few types that are less accessible in a {container.Key}.");
            Assert.True(container.Count(isLessAccessible => !isLessAccessible) > 50, $"Too few types that are accessible enough in a {container.Key}.");
        }
    }

    /// <summary>An internal type of a library is accessible enough for an internal Entity only when the library lets the project use it.</summary>
    [Theory]
    [InlineData("internal", false)]
    [InlineData("public", true)]
    public void An_internal_type_of_a_library_that_the_project_can_use_counts_as_internal(string accessibility, bool isReported)
    {
        const string Library = "[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"Consumer\")] internal class Secret;";
        var source = $"#pragma warning disable CS1591\n[DreamBig.Entities.Entity(IdType = typeof(Secret))] {accessibility} partial class Target;";
        foreach (var reference in GeneratorHarness.LibraryReferences(Library))
        {
            var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source).AddReferences(reference));

            Assert.Equal(isReported ? ["DBENT015 IdType = typeof(Secret)"] : [], Reported(diagnostics, source));
            Assert.Empty(GeneratorHarness.Problems(output));
        }
    }

    /// <summary>A type that does not exist counts as not set, wherever it is in the type.</summary>
    [Theory]
    [InlineData("Missing*")]
    [InlineData("delegate*<Missing, void>")]
    [InlineData("List<Missing>")]
    public void A_missing_type_inside_a_type_that_no_generated_member_can_have_is_reported_only_by_the_compiler(string type)
    {
        var (_, output, diagnostics, driver) = RunWithMemberTypes($"[Entity(IdType = typeof({type}))]", "public partial class Target;");

        Assert.Empty(diagnostics);
        Assert.Single(driver.GetRunResult().GeneratedTrees);
        AssertOnlyProblemsOnLine(output, 4);
    }

    /// <summary>A change to the accessibility of the type in another file changes what the Entity can have.</summary>
    [Fact]
    public void An_edit_in_another_file_that_makes_a_type_less_accessible_regenerates_the_Entity()
    {
        var compilation = GeneratorHarness.Compile("#pragma warning disable CS1591\n[DreamBig.Entities.Entity(IdType = typeof(Key))] public partial class Target;", "#pragma warning disable CS1591\npublic class Key;");
        var driver = GeneratorHarness.Driver().RunGenerators(compilation, TestContext.Current.CancellationToken);
        Assert.Single(driver.GetRunResult().GeneratedTrees);

        var edited = GeneratorHarness.Compile(string.Empty, "internal class Key;");
        driver = driver.RunGenerators(compilation.ReplaceSyntaxTree(compilation.SyntaxTrees[1], edited.SyntaxTrees[1]), TestContext.Current.CancellationToken);

        Assert.Equal("DBENT015", Assert.Single(driver.GetRunResult().Diagnostics).Id);
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    /// <summary>A setting that is not one of the choices counts as not set: the compiler allows the cast, and the next setting in line applies.</summary>
    [Fact]
    public void A_SetterAccess_that_is_not_a_choice_counts_as_not_set()
    {
        var type = CompileEntity("SetterAccess = (DreamBig.Entities.SetterAccess)42", "[assembly: DreamBig.Entities.EntityDefaults(SetterAccess = DreamBig.Entities.SetterAccess.Private)]");

        Assert.Equal(Accessibility.Private, type.GetMembers("Id").OfType<IPropertySymbol>().Single().SetMethod!.DeclaredAccessibility);
    }

    /// <summary>Both options come from <c>[Entity]</c> if set there, else from the Entity defaults, like every setting.</summary>
    [Theory]
    [InlineData("Virtual = true, SetterAccess = DreamBig.Entities.SetterAccess.Protected", "", true, Accessibility.Protected)]
    [InlineData("Virtual = true, SetterAccess = DreamBig.Entities.SetterAccess.Protected", "Virtual = false", false, Accessibility.Protected)]
    [InlineData("Virtual = true, SetterAccess = DreamBig.Entities.SetterAccess.Protected", "SetterAccess = DreamBig.Entities.SetterAccess.Public", true, Accessibility.Public)]
    [InlineData("SetterAccess = DreamBig.Entities.SetterAccess.Private", "Virtual = true", true, Accessibility.Private)]
    public void Entity_defaults_set_Virtual_and_SetterAccess_unless_the_Entity_does(string defaults, string settings, bool isVirtual, Accessibility setter)
    {
        var type = CompileEntity(settings, $"[assembly: DreamBig.Entities.EntityDefaults({defaults})]");

        var id = type.GetMembers("Id").OfType<IPropertySymbol>().Single();
        Assert.Equal(isVirtual, id.IsVirtual);
        Assert.Equal(setter, id.SetMethod!.DeclaredAccessibility);
    }

    /// <summary>A template that does not compile counts as not set, so only the compiler reports it.</summary>
    [Theory]
    [InlineData("IdName = Missing", "CS0103")]
    [InlineData("IdName = 5", "CS0029")]
    public void A_Name_template_that_does_not_compile_is_reported_only_by_the_compiler(string setting, string id)
    {
        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile($$"""
            /// <summary>An Entity with a mistyped setting.</summary>
            [DreamBig.Entities.Entity({{setting}})]
            public partial class Target;
            """));

        Assert.Empty(diagnostics);
        Assert.Equal(id, Assert.Single(GeneratorHarness.Problems(output)).Id);
    }

    /// <summary>The attribute's usage prevents a second one; until it is removed the first one counts, so nothing else is reported.</summary>
    [Theory]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(UseId = false)]\n[assembly: DreamBig.Entities.EntityDefaults(UseActor = false)]", "")]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(UseId = false)]", "[assembly: DreamBig.Entities.EntityDefaults(UseActor = false)]")]
    public void A_second_Entity_defaults_is_reported_only_by_the_compiler(string first, string second)
    {
        const string Entity = """
            /// <summary>An Entity that sets nothing itself.</summary>
            [DreamBig.Entities.Entity]
            public partial class Target;
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(first, second, Entity));

        Assert.Empty(diagnostics);
        Assert.Equal("CS0579", Assert.Single(GeneratorHarness.Problems(output)).Id);
        Assert.Equal(["CreatedAt", "UpdatedAt", "CreatedBy", "UpdatedBy"], EntityInterfaces(output, "Target"));
    }

    /// <summary>The two attributes have the same settings with the same built-in defaults, so none is missing from one of them.</summary>
    [Fact]
    public void Entity_defaults_have_every_setting_of_an_Entity()
    {
        static IEnumerable<string> Settings(Attribute attribute) => attribute.GetType()
            .GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly)
            .Select(property => $"{property.PropertyType} {property.Name} = {property.GetValue(attribute)}")
            .Order(StringComparer.Ordinal);

        Assert.NotEmpty(Settings(new EntityAttribute()));
        Assert.Equal(Settings(new EntityAttribute()), Settings(new EntityDefaultsAttribute()));
    }

    /// <summary>A missing type counts as missing wherever it is in the setting's type, so it causes no further errors.</summary>
    [Theory]
    [InlineData("IdType = typeof(Missing)")]
    [InlineData("TimestampType = typeof(Missing)")]
    [InlineData("ActorType = typeof(Missing)")]
    [InlineData("UseConcurrencyToken = true, ConcurrencyTokenType = typeof(Missing)")]
    [InlineData("IdType = typeof(List<Missing>)")]
    [InlineData("IdType = typeof(Dictionary<int, List<Missing[]>>)")]
    [InlineData("IdType = typeof(List<Missing>.Enumerator)")]
    [InlineData("IdType = typeof(Missing*)")]
    [InlineData("TimestampType = typeof(Missing?)")]
    [InlineData("TimestampType = typeof(List<Missing>)")]
    [InlineData("ActorType = typeof(Missing[])")]
    [InlineData("ActorType = typeof((int, Missing))")]
    public void A_member_type_that_does_not_exist_is_reported_only_by_the_compiler(string setting)
    {
        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile($$"""
            #pragma warning disable CS8500 // The compiler also warns about a pointer to a missing type.
            using System.Collections.Generic;

            /// <summary>An Entity with a mistyped setting.</summary>
            [DreamBig.Entities.Entity({{setting}})]
            public partial class Target;
            """));

        Assert.Empty(diagnostics);
        Assert.Equal("CS0246", Assert.Single(GeneratorHarness.Problems(output)).Id);
    }

    [Theory]
    [InlineData("IdType = typeof(Missing)")]
    [InlineData("TimestampType = typeof(Missing)")]
    public void A_missing_type_in_an_Entity_setting_falls_back_to_the_Entity_defaults(string setting)
    {
        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile($$"""
            [assembly: DreamBig.Entities.EntityDefaults(IdType = typeof(long), TimestampType = typeof(System.DateTime))]

            /// <summary>An Entity with a mistyped setting.</summary>
            [DreamBig.Entities.Entity({{setting}})]
            public partial class Target;
            """));

        Assert.Empty(diagnostics);
        Assert.Equal("CS0246", Assert.Single(GeneratorHarness.Problems(output)).Id);
        Assert.Equal(["IHasId<long>", "ITimestamped<DateTime>", "IActorStamped<string?>"], output.GetTypeByMetadataName("Target")!.Interfaces.Select(ShortName));
    }

    /// <summary>
    /// The Consumer's own members win: they are not generated again, one warning on the Entity lists them, and the
    /// interfaces reach them.
    /// </summary>
    [Fact]
    public void Reports_DBENT008_once_on_an_Entity_that_already_has_generated_members_and_skips_them()
    {
        const string Source = """
            /// <summary>An Entity with members of its own.</summary>
            [global::DreamBig.Entities.Entity]
            public partial class Target
            {
                /// <summary>The Consumer's own identifier.</summary>
                public global::System.Guid Id { get; set; }

                /// <summary>The Consumer's own update time.</summary>
                public global::System.DateTimeOffset? UpdatedAt { get; set; }
            }
            """ + Probe;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        var diagnostic = Assert.Single(diagnostics);
        AssertReported(diagnostic, "DBENT008", Source, "Target", 2, 21, DiagnosticSeverity.Warning);
        Assert.Contains("'Id', 'UpdatedAt'", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["CreatedAt", "CreatedBy", "UpdatedBy"], GeneratedProperties(driver));
        Assert.Equal(Expected, GeneratorHarness.Invoke(output, "Probe", "Run"));
    }

    /// <summary>
    /// A member of the same type stands in for the generated one whenever the Entity itself can read and set it, under
    /// the name from the Name template, and wherever it is declared; the interface then reaches it.
    /// </summary>
    [Theory]
    [InlineData("", "", "public string? CreatedBy { get; private set; }", "CreatedBy")]
    [InlineData("", "", "private string? CreatedBy { get; set; }", "CreatedBy")]
    [InlineData("", "", "protected internal string? CreatedBy;", "CreatedBy")]
    [InlineData("", "", "public string CreatedBy { get; set; } = \"\";", "CreatedBy")]
    [InlineData("", "", "\n#nullable disable\npublic string CreatedBy { get; set; }\n#nullable enable\n", "CreatedBy")]
    [InlineData("CreatedByName = \"Author\"", "", "public string? Author { get; set; }", "Author")]
    [InlineData("CreatedByName = \"{Entity}Author\"", "", "public string? TargetAuthor { get; set; }", "TargetAuthor")]
    [InlineData("CreatedByName = \"event\"", "", "public string? @event { get; set; }", "@event")]
    [InlineData("", "public string? CreatedBy { get; set; }", "", "CreatedBy")]
    [InlineData("", "public string? CreatedBy { get; protected set; }", "", "CreatedBy")]
    [InlineData("", "protected string? CreatedBy;", "", "CreatedBy")]
    [InlineData("CreatedByName = \"Author\"", "public T? Author { get; set; }", "", "Author")]
    [InlineData("", "public virtual string? CreatedBy { get; set; }", "public override string? CreatedBy { get => base.CreatedBy; }", "CreatedBy")]
    public void A_Consumer_member_of_the_same_type_stands_in_for_the_generated_one(string settings, string inherited, string declared, string name)
    {
        var source = $$"""
            #pragma warning disable CS0649, CS1591
            public class Root<T> where T : class { {{inherited}} }
            public class Middle : Root<string> { }

            [DreamBig.Entities.Entity({{settings}})]
            public partial class Target : Middle
            {
                {{declared}}
                public string? Own => {{name}};
            }

            public static class Probe
            {
                public static string Run()
                {
                    var entity = new Target();
                    DreamBig.Entities.IActorStamped<string?> actors = entity;
                    actors.CreatedBy = "alice";
                    actors.UpdatedBy = "bob";
                    return $"{entity.Own}|{actors.CreatedBy}|{actors.UpdatedBy}";
                }
            }
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("DBENT008", diagnostic.Id);
        Assert.Contains($"already has '{name.TrimStart('@')}',", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["Id", "CreatedAt", "UpdatedAt", "UpdatedBy"], GeneratedProperties(driver));
        Assert.Equal("alice|alice|bob", GeneratorHarness.Invoke(output, "Probe", "Run"));
    }

    /// <summary>
    /// The generated code that reaches an obsolete member gives no warning or error of its own (CS0612, CS0618, CS0619),
    /// wherever the attribute is.
    /// </summary>
    [Theory]
    [InlineData("", "[System.Obsolete] public string CreatedBy { get; set; } = \"\";")]
    [InlineData("", "[System.Obsolete(\"Use Author.\")] public string? CreatedBy { get; private set; }")]
    [InlineData("", "[System.Obsolete(\"Use Author.\", true)] public string CreatedBy { get; set; } = \"\";")]
    [InlineData("", "[System.Obsolete(\"Use Author.\", true)] private string? CreatedBy;")]
    [InlineData("", "public string CreatedBy { [System.Obsolete(\"Use Author.\", true)] get; set; } = \"\";")]
    [InlineData("", "public string CreatedBy { get; [System.Obsolete] set; } = \"\";")]
    [InlineData("[System.Obsolete(\"Use Author.\", true)] protected string? CreatedBy { get; set; }", "")]
    [InlineData("[System.Obsolete] protected virtual string? CreatedBy { get; set; }", "protected override string? CreatedBy { get; set; }")]
    public void An_obsolete_Consumer_member_stands_in_without_a_warning_in_the_generated_code(string inherited, string declared)
    {
        var source = $$"""
            #pragma warning disable CS0672, CS1591
            public class Root { {{inherited}} }
            [DreamBig.Entities.Entity] public partial class Target : Root { {{declared}} }
            public static class Probe
            {
                public static string? Run()
                {
                    DreamBig.Entities.IActorStamped<string?> actors = new Target();
                    actors.CreatedBy = "alice";
                    return actors.CreatedBy;
                }
            }
            """;

        foreach (var version in new[] { LanguageVersion.CSharp8, LanguageVersion.Latest })
        {
            var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(version), source));

            Assert.Equal(["DBENT008 Target"], Reported(diagnostics, source));
            Assert.Empty(GeneratorHarness.Problems(output));
            Assert.Equal("alice", GeneratorHarness.Invoke(output, "Probe", "Run"));
        }
    }

    /// <summary>The generated code that reaches an experimental member gives no error of its own, wherever the attribute is.</summary>
    [Theory]
    [InlineData("", "[System.Diagnostics.CodeAnalysis.Experimental(\"EXP001\")] public string? CreatedBy { get; private set; }")]
    [InlineData("", "public string CreatedBy { [System.Diagnostics.CodeAnalysis.Experimental(\"EXP001\")] get; private set; } = \"\";")]
    [InlineData("", "public string CreatedBy { get; [System.Diagnostics.CodeAnalysis.Experimental(\"EXP001\")] private set; } = \"\";")]
    [InlineData("[System.Diagnostics.CodeAnalysis.Experimental(\"EXP001\")] protected string? CreatedBy { get; set; }", "")]
    [InlineData("[System.Diagnostics.CodeAnalysis.Experimental(\"EXP001\")] protected virtual string? CreatedBy { get; set; }", "protected override string? CreatedBy { get; set; }")]
    [InlineData("protected virtual string? CreatedBy { [System.Diagnostics.CodeAnalysis.Experimental(\"EXP001\")] get; set; }", "protected override string? CreatedBy { set => base.CreatedBy = value; }")]
    public void An_experimental_Consumer_member_stands_in_without_an_error_in_the_generated_code(string inherited, string declared)
    {
        var source = $$"""
            #pragma warning disable CS1591, EXP001
            public class Root { {{inherited}} }
            [DreamBig.Entities.Entity] public partial class Target : Root { {{declared}} }
            public static class Probe
            {
                public static string? Run()
                {
                    DreamBig.Entities.IActorStamped<string?> actors = new Target();
                    actors.CreatedBy = "alice";
                    return actors.CreatedBy;
                }
            }
            """;

        foreach (var version in new[] { LanguageVersion.CSharp8, LanguageVersion.Latest })
        {
            var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(version), source));

            Assert.Equal(["DBENT008 Target"], Reported(diagnostics, source));
            Assert.Empty(GeneratorHarness.Problems(output));
            Assert.Equal("alice", GeneratorHarness.Invoke(output, "Probe", "Run"));
        }
    }

    /// <summary>A referenced assembly can be experimental as a whole, without an attribute on the member.</summary>
    [Fact]
    public void A_Consumer_member_from_an_experimental_assembly_stands_in_without_an_error_in_the_generated_code()
    {
        const string Library = "#pragma warning disable CS1591\n[assembly: System.Diagnostics.CodeAnalysis.Experimental(\"EXP001\")]\npublic class Root { public string? CreatedBy { get; protected set; } }";
        const string Source = """
            #pragma warning disable CS1591, EXP001
            [DreamBig.Entities.Entity] public partial class Target : Root { }
            public static class Probe
            {
                public static string? Run()
                {
                    DreamBig.Entities.IActorStamped<string?> actors = new Target();
                    actors.CreatedBy = "alice";
                    return actors.CreatedBy;
                }
            }
            """;
        var image = GeneratorHarness.EmitLibrary(Library);

        foreach (var version in new[] { LanguageVersion.CSharp8, LanguageVersion.Latest })
        {
            foreach (var reference in GeneratorHarness.LibraryReferences(Library))
            {
                var (output, diagnostics, _) = GeneratorHarness.Run(
                    GeneratorHarness.Compile(GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(version), Source).AddReferences(reference));

                Assert.Equal(["DBENT008 Target"], Reported(diagnostics, Source));
                Assert.Empty(GeneratorHarness.Problems(output));
                Assert.Equal("alice", GeneratorHarness.Invoke(output, "Probe", "Run", image));
            }
        }
    }

    /// <summary>
    /// The generated file disables only the experimental IDs that the compiler reports in it. It takes the member's from
    /// the property that the member overrides first, and leaves out one that <c>[Obsolete]</c> on the same symbol hides
    /// and all of them where the Entity is experimental itself.
    /// </summary>
    [Theory]
    [InlineData("", "[Exp(\"EXPB\")] protected virtual string? CreatedBy { get; set; }", "", "[Exp(\"EXPA\")] protected override string? CreatedBy { get; set; }", ", EXPB")]
    [InlineData("", "[Exp(\"EXPB\")] protected virtual string? CreatedBy { get; set; }", "", "protected override string? CreatedBy { [Exp(\"EXPA\")] get; set; }", ", EXPB")]
    [InlineData("", "protected virtual string? CreatedBy { get; set; }", "", "[Exp(\"EXPA\")] protected override string? CreatedBy { get; set; }", "")]
    [InlineData("", "[System.Obsolete] protected virtual string? CreatedBy { get; set; }", "", "[Exp(\"EXPA\")] protected override string? CreatedBy { get; set; }", "")]
    [InlineData("", "", "", "[System.Obsolete, Exp(\"EXPA\")] public string? CreatedBy { get; private set; }", "")]
    [InlineData("", "", "", "[System.Obsolete] public string? CreatedBy { [Exp(\"EXPB\")] get; private set; }", ", EXPB")]
    [InlineData("", "", "", "[Exp(\"EXPA\")] public string? CreatedBy { [Exp(\"EXPB\")] get; private set; }", ", EXPA, EXPB")]
    [InlineData("", "", "[System.Obsolete]", "[Exp(\"EXPA\")] public string? CreatedBy { get; private set; }", ", EXPA")]
    [InlineData("", "", "[Exp(\"EXPT\")]", "[Exp(\"EXPA\")] public string? CreatedBy { get; private set; }", "")]
    [InlineData("", "", "[Exp(\"EXPT\")]", "[System.Obsolete] public string? CreatedBy { [Exp(\"EXPB\")] get; private set; }", "")]
    [InlineData("[assembly: Exp(\"EXPC\")]", "", "", "[Exp(\"EXPA\")] public string? CreatedBy { get; private set; }", "")]
    [InlineData("[module: Exp(\"EXPC\")]", "", "[System.Obsolete]", "[Exp(\"EXPA\")] public string? CreatedBy { get; private set; }", "")]
    public void Only_the_experimental_IDs_that_the_compiler_reports_in_the_generated_code_are_disabled(string assembly, string inherited, string attributes, string declared, string ids)
    {
        var source = $$"""
            #pragma warning disable CS0612, CS0618, CS0672, CS1591, EXPA, EXPB, EXPC, EXPT
            using Exp = System.Diagnostics.CodeAnalysis.ExperimentalAttribute;
            {{assembly}}
            public class Root { {{inherited}} }
            {{attributes}} [DreamBig.Entities.Entity] public partial class Target : Root { {{declared}} }
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Equal(["DBENT008 Target"], Reported(diagnostics, source));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("#pragma warning disable CS0612, CS0618" + ids, PragmaLine(driver));
    }

    /// <summary>
    /// The same holds for a member from a referenced assembly: an experimental module or assembly applies only to a symbol
    /// without an attribute of its own, the module before the assembly, and to none where the Consumer's assembly is experimental.
    /// </summary>
    [Theory]
    [InlineData("[assembly: Exp(\"EXPC\")] public class Root { [Exp(\"EXPA\")] public string? CreatedBy { [Exp(\"EXPB\")] get; [Exp(\"EXPB\")] protected set; } }", "", "", ", EXPA, EXPB")]
    [InlineData("[assembly: Exp(\"EXPC\")] public class Root { [Exp(\"EXPA\")] public string? CreatedBy { get; protected set; } }", "", "", ", EXPA, EXPC")]
    [InlineData("[assembly: Exp(\"EXPC\")] [module: Exp(\"EXPM\")] public class Root { public string? CreatedBy { get; protected set; } }", "", "", ", EXPM")]
    [InlineData("[assembly: Exp(\"EXPC\")] public class Root { public virtual string? CreatedBy { get; protected set; } }", "", "[Exp(\"EXPA\")] public override string? CreatedBy { get; protected set; }", ", EXPC")]
    [InlineData("public class Root { [Exp(\"EXPA\")] public string? CreatedBy { get; protected set; } }", "[assembly: Exp(\"EXPD\")]", "", "")]
    public void Only_the_experimental_IDs_that_the_compiler_reports_for_a_member_from_a_referenced_assembly_are_disabled(string library, string assembly, string declared, string ids)
    {
        const string Usings = "using Exp = System.Diagnostics.CodeAnalysis.ExperimentalAttribute;\n";
        var source = $"#pragma warning disable CS1591, EXPA, EXPB, EXPC, EXPD, EXPM\n{Usings}{assembly}\n[DreamBig.Entities.Entity] public partial class Target : Root {{ {declared} }}";

        foreach (var reference in GeneratorHarness.LibraryReferences("#pragma warning disable CS1591\n" + Usings + library))
        {
            var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source).AddReferences(reference));

            Assert.Equal(["DBENT008 Target"], Reported(diagnostics, source));
            Assert.Empty(GeneratorHarness.Problems(output));
            Assert.Equal("#pragma warning disable CS0612, CS0618" + ids, PragmaLine(driver));
        }
    }

    /// <summary>
    /// The compiler reports a setting's obsolete or experimental type where the Consumer names it, and can be told not to
    /// there, so the generated code must not report it again.
    /// </summary>
    [Theory]
    [InlineData("", "[Entity(IdType = typeof(Old))] public partial class Target;")]
    [InlineData("", "[Entity(IdType = typeof(Old), UseIdEquality = true)] public partial class Target;")]
    [InlineData("", "[Entity(IdType = typeof(Old), SetterAccess = SetterAccess.Init)] public partial class Target;")]
    [InlineData("", "[Entity(ActorType = typeof(Old))] public partial class Target;")]
    [InlineData("", "[Entity(ActorType = typeof(Old), UseSoftDelete = true)] public partial class Target;")]
    [InlineData("", "[Entity(UseConcurrencyToken = true, ConcurrencyTokenType = typeof(Old))] public partial class Target;")]
    [InlineData("", "[Entity(IdType = typeof(System.Collections.Generic.List<Old>))] public partial class Target;")]
    [InlineData("", "[Entity(IdType = typeof(Old[]))] public partial class Target;")]
    [InlineData("", "[Entity(IdType = typeof(Old.Nested))] public partial class Target;")]
    [InlineData("[assembly: EntityDefaults(IdType = typeof(Old))]", "[Entity] public partial class Target;")]
    [InlineData("", "[Entity(ActorType = typeof(Old))] public partial class Animal; [Entity(UseSoftDelete = true)] public partial class Target : Animal;")]
    public void An_obsolete_or_experimental_type_is_reported_only_where_the_Consumer_names_it(string assemblyAttribute, string entity)
    {
        foreach (var (attribute, id) in new[]
        {
            ("[System.Obsolete]", "CS0612"),
            ("[System.Obsolete(\"Use New.\")]", "CS0618"),
            ("[System.Obsolete(\"Use New.\", DiagnosticId = \"LIB001\")]", "LIB001"),
            ("[System.Diagnostics.CodeAnalysis.Experimental(\"EXP001\")]", "EXP001"),
        })
        {
            var source = $$"""
                using DreamBig.Entities;
                #pragma warning disable CS1591
                {{assemblyAttribute}}
                {{entity}}
                #pragma warning restore {{id}}
                {{attribute}} public class Old { public class Nested; }
                """;

            var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

            Assert.Empty(diagnostics);
            Assert.NotEmpty(driver.GetRunResult().GeneratedTrees);
            var problem = Assert.Single(GeneratorHarness.Problems(output));
            Assert.Equal((id, "Source0.cs", source.IndexOf("Old", StringComparison.Ordinal)), (problem.Id, problem.Location.SourceTree!.FilePath, problem.Location.SourceSpan.Start));

            var suppressed = source.Replace("disable CS1591", $"disable CS1591, {id}", StringComparison.Ordinal);
            Assert.Empty(GeneratorHarness.Problems(GeneratorHarness.Run(GeneratorHarness.Compile(suppressed)).Output));
        }
    }

    /// <summary>A library can be experimental as a whole, without an attribute on the type.</summary>
    [Fact]
    public void A_type_from_an_experimental_library_is_reported_only_where_the_Consumer_names_it()
    {
        const string Source = "#pragma warning disable CS1591\n[DreamBig.Entities.Entity(IdType = typeof(Key))] public partial class Target;";
        var library = GeneratorHarness.LibraryReferences("#pragma warning disable CS1591\n[assembly: System.Diagnostics.CodeAnalysis.Experimental(\"EXP001\")]\npublic class Key;");

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(Source).AddReferences(library[0]));

        Assert.Empty(diagnostics);
        var problem = Assert.Single(GeneratorHarness.Problems(output));
        Assert.Equal(("EXP001", "Source0.cs"), (problem.Id, problem.Location.SourceTree!.FilePath));
    }

    /// <summary>
    /// A custom ID is free text; one that a <c>#pragma</c> cannot name stays reported in the generated code too, and adds no
    /// problem of its own. The compiler treats an empty one as not set.
    /// </summary>
    [Theory]
    [InlineData("LIB-001", "LIB-001", true)]
    [InlineData("LIB 001", "LIB 001", true)]
    [InlineData("restore", "restore", true)]
    [InlineData("", "CS0618", false)]
    public void A_custom_ID_that_a_pragma_cannot_name_does_not_break_the_generated_code(string id, string reportedId, bool isReportedInGeneratedCode)
    {
        var source = $$"""
            #pragma warning disable CS1591
            [DreamBig.Entities.Entity(IdType = typeof(Old))] public partial class Target;
            [System.Obsolete("Use New.", DiagnosticId = "{{id}}")] public class Old;
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        var generated = Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath;
        var problems = GeneratorHarness.Problems(output).ToList();
        Assert.All(problems, problem => Assert.Equal(reportedId, problem.Id));
        Assert.Single(problems, problem => problem.Location.SourceTree!.FilePath == "Source0.cs");
        Assert.Equal(
            isReportedInGeneratedCode ? ["Source0.cs", generated] : ["Source0.cs"],
            problems.Select(problem => problem.Location.SourceTree!.FilePath).Distinct().Order(StringComparer.Ordinal).Reverse());
    }

    /// <summary>
    /// An experimental Consumer member with an ID that a <c>#pragma</c> cannot name stays reported in the generated code,
    /// and adds no problem of its own. The compiler takes only an identifier, so that ID is a preprocessor keyword.
    /// </summary>
    [Fact]
    public void An_experimental_ID_of_a_Consumer_member_that_a_pragma_cannot_name_does_not_break_the_generated_code()
    {
        const string Id = "restore";
        var source = $$"""
            #pragma warning disable CS1591
            [DreamBig.Entities.Entity] public partial class Target { [System.Diagnostics.CodeAnalysis.Experimental("{{Id}}")] public string? CreatedBy { get; private set; } }
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Equal(["DBENT008 Target"], Reported(diagnostics, source));
        var generated = Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath;
        var problems = GeneratorHarness.Problems(output).ToList();
        Assert.NotEmpty(problems);
        Assert.All(problems, problem => Assert.Equal((Id, generated), (problem.Id, problem.Location.SourceTree!.FilePath)));
    }

    /// <summary>
    /// Using a type that is obsolete as an error (CS0619) cannot be suppressed, on the setting either, so the compiler's
    /// error there is the only one.
    /// </summary>
    [Theory]
    [InlineData("", "[Entity(IdType = typeof(Old))] public partial class Target;")]
    [InlineData("", "[Entity(IdType = typeof(Old), UseIdEquality = true)] public partial class Target;")]
    [InlineData("", "[Entity(ActorType = typeof(Old))] public partial class Target;")]
    [InlineData("", "[Entity(UseConcurrencyToken = true, ConcurrencyTokenType = typeof(Old))] public partial class Target;")]
    [InlineData("", "[Entity(IdType = typeof(System.Collections.Generic.List<Old>))] public partial class Target;")]
    [InlineData("", "[Entity(IdType = typeof(Old[]))] public partial class Target;")]
    [InlineData("", "[Entity(IdType = typeof(Old.Nested))] public partial class Target;")]
    [InlineData("[assembly: EntityDefaults(IdType = typeof(Old))]", "[Entity] public partial class Target;")]
    [InlineData("", "[Entity(ActorType = typeof(Old))] public partial class Animal; [Entity(UseSoftDelete = true)] public partial class Target : Animal;")]
    public void Nothing_is_generated_with_a_type_that_is_obsolete_as_an_error(string assemblyAttribute, string entity)
    {
        foreach (var (attribute, id) in new[]
        {
            ("[System.Obsolete(\"Use New.\", true)]", "CS0619"),
            ("[System.Obsolete(\"Use New.\", true, DiagnosticId = \"LIB001\")]", "LIB001"),
        })
        {
            var source = $$"""
                using DreamBig.Entities;
                #pragma warning disable CS1591, LIB001
                {{assemblyAttribute}}
                {{entity}}
                {{attribute}} public class Old { public class Nested; }
                """;

            var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

            Assert.Empty(diagnostics);
            Assert.Empty(driver.GetRunResult().GeneratedTrees);
            var problem = Assert.Single(GeneratorHarness.Problems(output));
            Assert.Equal((id, DiagnosticSeverity.Error, source.IndexOf("Old", StringComparison.Ordinal)), (problem.Id, problem.Severity, problem.Location.SourceSpan.Start));
        }
    }

    /// <summary>
    /// The generated code is kept when it would not repeat the compiler's error: it does not use the type, or the Entity is
    /// in obsolete code, which may use any obsolete type.
    /// </summary>
    [Theory]
    [InlineData("", "[Entity(UseId = false, IdType = typeof(Old))] public partial class Target;", "CreatedAt UpdatedAt CreatedBy UpdatedBy", 1)]
    [InlineData("", "[Entity(ConcurrencyTokenType = typeof(Old))] public partial class Target;", "Id CreatedAt UpdatedAt CreatedBy UpdatedBy", 1)]
    [InlineData("[assembly: EntityDefaults(IdType = typeof(Old))]", "[Entity(IdType = typeof(int))] public partial class Target;", "Id CreatedAt UpdatedAt CreatedBy UpdatedBy", 1)]
    [InlineData("[assembly: EntityDefaults(IdType = typeof(Old))]", "[System.Obsolete, Entity] public partial class Target;", "Id CreatedAt UpdatedAt CreatedBy UpdatedBy", 1)]
    [InlineData("", "[System.Obsolete, Entity(IdType = typeof(Old))] public partial class Target;", "Id CreatedAt UpdatedAt CreatedBy UpdatedBy", 0)]
    [InlineData("", "[System.Obsolete] public partial class Outer { [Entity(IdType = typeof(Old))] public partial class Target; }", "Id CreatedAt UpdatedAt CreatedBy UpdatedBy", 0)]
    public void An_Entity_that_does_not_repeat_the_error_of_an_obsolete_type_is_still_generated(string assemblyAttribute, string entity, string members, int errors)
    {
        var source = $$"""
            using DreamBig.Entities;
            #pragma warning disable CS1591
            {{assemblyAttribute}}
            {{entity}}
            [System.Obsolete("Use New.", true)] public class Old;
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        Assert.Equal(members.Split(' '), GeneratedProperties(driver));
        var problems = GeneratorHarness.Problems(output).ToList();
        Assert.Equal(errors, problems.Count);
        Assert.All(problems, problem => Assert.Equal(("CS0619", "Source0.cs"), (problem.Id, problem.Location.SourceTree!.FilePath)));
    }

    /// <summary>
    /// An obsolete base Entity may name the type without an error, so nothing but the generated code tells the Consumer why
    /// the derived Entity cannot have it.
    /// </summary>
    [Fact]
    public void A_type_that_is_obsolete_as_an_error_is_never_left_out_without_any_error()
    {
        const string Source = """
            using DreamBig.Entities;
            #pragma warning disable CS1591, CS0612
            [System.Obsolete, Entity(ActorType = typeof(Old))] public partial class Animal;
            [Entity(UseSoftDelete = true)] public partial class Target : Animal;
            [System.Obsolete("Use New.", true)] public class Old;
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Empty(diagnostics);
        var problems = GeneratorHarness.Problems(output).ToList();
        Assert.NotEmpty(problems);
        Assert.All(problems, problem => Assert.Equal("CS0619", problem.Id));
    }

    /// <summary>
    /// The compiler reports the type on the derived Entity's own setting, so the generated code must not repeat it, even
    /// though the type of its members comes from the obsolete base Entity.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nothing_is_generated_when_the_Entity_names_the_error_type_of_an_obsolete_base_Entity(bool isReferenced)
    {
        const string Base = """
            #pragma warning disable CS1591, CS0612
            [System.Obsolete, DreamBig.Entities.Entity(ActorType = typeof(Old))] public partial class Animal;
            [System.Obsolete("Use New.", true)] public class Old;
            """;
        const string Derived = """
            #pragma warning disable CS1591, CS0612
            [DreamBig.Entities.Entity(UseSoftDelete = true, ActorType = typeof(Old))] public partial class Target : Animal;
            """;
        var compilation = isReferenced
            ? GeneratorHarness.Compile(Derived).AddReferences(MetadataReference.CreateFromImage(GeneratorHarness.EmitLibrary(Base)))
            : GeneratorHarness.Compile(Derived, Base);

        var (output, diagnostics, driver) = GeneratorHarness.Run(compilation);

        Assert.Empty(diagnostics);
        Assert.DoesNotContain(driver.GetRunResult().GeneratedTrees, tree => tree.FilePath.EndsWith("Target.ENT.g.cs", StringComparison.Ordinal));
        var problem = Assert.Single(GeneratorHarness.Problems(output));
        Assert.Equal(("CS0619", "Source0.cs", Derived.IndexOf("Old", StringComparison.Ordinal)), (problem.Id, problem.Location.SourceTree!.FilePath, problem.Location.SourceSpan.Start));
    }

    /// <summary>
    /// The type of the members comes from the obsolete base Entity, where the compiler reports nothing, but it reports the
    /// same type on the Entity defaults or on another base Entity, on whichever setting, so the generated code must not
    /// repeat it.
    /// </summary>
    [Theory]
    [InlineData("[assembly: EntityDefaults(ActorType = typeof(Old))]", "", "Animal")]
    [InlineData("[assembly: EntityDefaults(ConcurrencyTokenType = typeof(Old))]", "", "Animal")]
    [InlineData("", "[Entity(ActorType = typeof(Old))] public partial class Mid : Animal;", "Mid")]
    public void Nothing_is_generated_when_the_error_type_of_an_obsolete_base_Entity_is_reported_elsewhere(string assemblyAttribute, string otherBase, string baseEntity)
    {
        var source = $$"""
            using DreamBig.Entities;
            #pragma warning disable CS1591, CS0612
            {{assemblyAttribute}}
            {{otherBase}}
            [Entity(UseSoftDelete = true)] public partial class Target : {{baseEntity}};
            [System.Obsolete, Entity(ActorType = typeof(Old))] public partial class Animal;
            [System.Obsolete("Use New.", true)] public class Old;
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        var problem = Assert.Single(GeneratorHarness.Problems(output));
        Assert.Equal(("CS0619", "Source0.cs", source.IndexOf("Old", StringComparison.Ordinal)), (problem.Id, problem.Location.SourceTree!.FilePath, problem.Location.SourceSpan.Start));
        Assert.DoesNotContain(driver.GetRunResult().GeneratedTrees, tree => tree.FilePath.EndsWith("Target.ENT.g.cs", StringComparison.Ordinal));
    }

    /// <summary>
    /// The Entity has every member of the group, so only the interface on the generated base list would use the type. The
    /// compiler already reports it on the setting and in the Consumer's own code.
    /// </summary>
    [Theory]
    [InlineData("IdType", "IHasId<Old?>", "Old? IHasId<Old?>.Id { get; set; } public int Id { get; set; }")]
    [InlineData("ActorType", "IActorStamped<Old?>", "Old? IActorStamped<Old?>.CreatedBy { get; set; } Old? IActorStamped<Old?>.UpdatedBy { get; set; } public int CreatedBy { get; set; } public int UpdatedBy { get; set; }")]
    public void Nothing_is_generated_when_only_the_interface_would_repeat_the_error_of_an_obsolete_type(string setting, string implemented, string members)
    {
        var source = $$"""
            using DreamBig.Entities;
            #pragma warning disable CS1591
            [Entity({{setting}} = typeof(Old))] public partial class Target : {{implemented}} { {{members}} }
            [System.Obsolete("Use New.", true)] public class Old;
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
        var problems = GeneratorHarness.Problems(output).ToList();
        Assert.Contains(problems, problem => problem.Location.SourceSpan.Start == source.IndexOf("Old", StringComparison.Ordinal));
        Assert.All(problems, problem => Assert.Equal(("CS0619", "Source0.cs"), (problem.Id, problem.Location.SourceTree!.FilePath)));
    }

    /// <summary>
    /// The Entity's own explicit interface implementation is not generated again, whether or not it names the interface
    /// on its base list. The interface then does not need a member of the generated one's name, so any such member is
    /// only kept.
    /// </summary>
    [Theory]
    [InlineData("", " : DreamBig.Entities.IHasId<System.Guid>", "public System.Guid Id { get; private set; }", "Id", "DBENT008 Target")]
    [InlineData("", "", "public System.Guid Id { get; private set; }", "Id", "DBENT008 Target")]
    [InlineData("", "", "public string Id => Key.ToString(); public System.Guid Key { get; set; }", "Key", "DBENT008 Target")]
    [InlineData("", "", "public System.Guid Id => Key; private System.Guid Key;", "Key", "DBENT008 Target")]
    [InlineData("IdName = \"OrderId\"", " : DreamBig.Entities.IHasId<System.Guid>", "", "OrderId")]
    [InlineData("IdName = \"OrderId\"", "", "public int OrderId => 1; private System.Guid Key;", "Key", "DBENT008 Target")]
    [InlineData("", "", "", "Id")]
    public void An_explicit_interface_implementation_of_the_Entity_is_not_generated_again(string settings, string interfaces, string members, string target, params string[] expected)
    {
        var source = $$"""
            #pragma warning disable CS1591
            [DreamBig.Entities.Entity({{settings}})]
            public partial class Target{{interfaces}}
            {
                {{members}}
                System.Guid DreamBig.Entities.IHasId<System.Guid>.Id { get => {{target}}; set => {{target}} = value; }
            }
            public static class Probe
            {
                public static string Run()
                {
                    DreamBig.Entities.IHasId<System.Guid> entity = new Target();
                    entity.Id = new System.Guid("00000000-0000-0000-0000-000000000001");
                    return entity.Id.ToString("N").TrimStart('0');
                }
            }
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Equal(expected, Reported(diagnostics, source));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("1", GeneratorHarness.Invoke(output, "Probe", "Run"));
        Assert.DoesNotContain("IHasId{TId}", Assert.Single(driver.GetRunResult().GeneratedTrees).ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// An interface the Entity lists itself, directly or through one of the Consumer's own, keeps the nullability it has
    /// there (#29). The generated members keep their types, and the interface still reaches them.
    /// </summary>
    [Theory]
    [InlineData("", "IActorStamped<string>", "CreatedBy", "string? CreatedBy", "\"x\"")]
    [InlineData("", "IActorStamped<string>", "UpdatedBy", "string? UpdatedBy", "\"x\"")]
    [InlineData("CreatedByName = \"Author\"", "IActorStamped<string>", "CreatedBy", "string? Author", "\"x\"")]
    [InlineData("", "IMine", "CreatedBy", "string? CreatedBy", "\"x\"")]
    [InlineData("", "IMine<string>", "CreatedBy", "string? CreatedBy", "\"x\"")]
    [InlineData("IdType = typeof(string)", "IHasId<string>", "Id", "string? Id", "\"x\"")]
    [InlineData("IdType = typeof(string), IdName = \"{Entity}Id\"", "IHasId<string>", "Id", "string? TargetId", "\"x\"")]
    [InlineData("IdType = typeof(string), UseIdEquality = true", "IHasId<string>", "Id", "string? Id", "\"x\"")]
    [InlineData("UseSoftDelete = true", "IDeletionActorStamped<string>", "DeletedBy", "string? DeletedBy", "\"x\"")]
    [InlineData("UseConcurrencyToken = true", "IHasConcurrencyToken<byte[]>", "ConcurrencyToken", "byte[]? RowVersion", "new byte[1]")]
    [InlineData("UseConcurrencyToken = true, ConcurrencyTokenType = typeof(string)", "IHasConcurrencyToken<string>", "ConcurrencyToken", "string? RowVersion", "\"x\"")]
    // Every group at once, each listed by the Entity.
    [InlineData("IdType = typeof(string), UseSoftDelete = true, UseConcurrencyToken = true, UseIdEquality = true", "IHasId<string>, ITimestamped<System.DateTimeOffset>, IActorStamped<string>, ISoftDeletable<System.DateTimeOffset>, IDeletionActorStamped<string>, IHasConcurrencyToken<byte[]>, System.IEquatable<Target?>", "Id", "string? Id", "\"x\"")]
    // Nullability inside the type argument.
    [InlineData("ActorType = typeof(List<string>)", "IActorStamped<List<string?>>", "CreatedBy", "List<string>? CreatedBy", "new List<string?>()")]
    [InlineData("IdType = typeof(KeyValuePair<string, string>), UseIdEquality = true", "IHasId<KeyValuePair<string, string?>>", "Id", "KeyValuePair<string, string> Id", "new KeyValuePair<string, string?>(\"x\", null)")]
    public void An_interface_the_Entity_lists_itself_keeps_its_nullability(string settings, string interfaces, string member, string visible, string value)
    {
        foreach (var access in new[] { "Public", "Protected", "Private", "Init" })
        {
            var arguments = string.Join(", ", new[] { settings, $"SetterAccess = DreamBig.Entities.SetterAccess.{access}" }.Where(argument => argument.Length > 0));
            var (type, name) = (visible[..visible.LastIndexOf(' ')], visible[(visible.LastIndexOf(' ') + 1)..]);
            var source = $$"""
                #pragma warning disable CS1591
                using System.Collections.Generic;
                using DreamBig.Entities;
                public interface IMine : IActorStamped<string> { }
                public interface IMine<T> : IActorStamped<T> { }
                [Entity({{arguments}})] public partial class Target : {{interfaces}} { }
                public static class Probe
                {
                    public static string Run()
                    {
                        var target = new Target();
                        {{interfaces.Split(", I")[0]}} listed = target;
                        var value = {{value}};
                        listed.{{member}} = value;
                        {{type}} visible = target.{{name}};
                        return $"{visible!.Equals(value)} {listed.{{member}}.Equals(value)}";
                    }
                }
                """;

            // netstandard2.0 has no IsExternalInit, which SetterAccess.Init needs.
            const string IsExternalInit = "namespace System.Runtime.CompilerServices { internal static class IsExternalInit { } }";
            foreach (var project in new[] { GeneratorHarness.Compile(source), GeneratorHarness.OnNetStandard20(GeneratorHarness.Compile(source, IsExternalInit)) })
            {
                var (output, diagnostics, _) = GeneratorHarness.Run(project);

                Assert.Empty(diagnostics);
                Assert.Empty(GeneratorHarness.Problems(output));
                Assert.Equal("True True", GeneratorHarness.Invoke(output, "Probe", "Run"));
            }
        }
    }

    /// <summary>
    /// Id equality reads the Id with the nullability the Entity has the interface with, in whichever way it has it. On
    /// netstandard2.0, <c>EqualityComparer</c> has no nullable annotations, so it takes no <see langword="null"/> there.
    /// </summary>
    [Theory]
    [InlineData("string", " : IHasId<string>", "", "\"x\"")]
    [InlineData("string", " : IMine", "", "\"x\"")]
    [InlineData("string", "", "string IHasId<string>.Id { get; set; } = null!;", "\"x\"")]
    [InlineData("string", " : IHasId<string>", "string IHasId<string>.Id { get; set; } = null!;", "\"x\"")]
    [InlineData("string", " : IHasId<string>", "public string Id { get; set; } = null!;", "\"x\"", "DBENT008 Target")]
    [InlineData("string", " : IHasId<string?>", "", "\"x\"")]
    [InlineData("List<string>", " : IHasId<List<string?>>", "", "new List<string?>()")]
    [InlineData("List<string>", " : IHasId<List<string?>?>", "", "new List<string?>()")]
    [InlineData("KeyValuePair<string, string>", " : IHasId<KeyValuePair<string, string?>>", "", "new KeyValuePair<string, string?>(\"x\", null)")]
    public void Id_equality_follows_the_nullability_of_a_listed_interface(string idType, string interfaces, string member, string value, params string[] expected)
    {
        var listed = interfaces.Length > 0 ? interfaces[" : ".Length..] : "IHasId<string>";
        var source = $$"""
            #pragma warning disable CS1591
            using System.Collections.Generic;
            using DreamBig.Entities;
            public interface IMine : IHasId<string> { }
            [Entity(IdType = typeof({{idType}}), UseIdEquality = true)] public partial class Target{{interfaces}} { {{member}} }
            public static class Probe
            {
                public static string Run()
                {
                    var (left, right) = (new Target(), new Target());
                    var unsaved = left == right;
                    var value = {{value}};
                    (({{listed}})left).Id = value;
                    var halfSaved = left == right;
                    (({{listed}})right).Id = value;
                    return $"{unsaved} {halfSaved} {left == right} {left.GetHashCode() == right.GetHashCode()}";
                }
            }
            """;

        foreach (var version in new[] { LanguageVersion.CSharp8, LanguageVersion.Latest })
        {
            var compilation = GeneratorHarness.Compile(GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(version), source);
            foreach (var project in new[] { compilation, GeneratorHarness.OnNetStandard20(compilation) })
            {
                var (output, diagnostics, _) = GeneratorHarness.Run(project);

                Assert.Equal(expected, Reported(diagnostics, source));
                Assert.Empty(GeneratorHarness.Problems(output));
                Assert.Equal("False False True True", GeneratorHarness.Invoke(output, "Probe", "Run"));
            }
        }
    }

    /// <summary>
    /// The Entity's own implementation of one member is still used when the interface differs in nullability from the
    /// generated one, whether or not the Entity also lists the interface. The other member is generated to match it.
    /// </summary>
    [Theory]
    [InlineData("", "string", "string", "string?")]
    [InlineData(" : DreamBig.Entities.IActorStamped<string>", "string", "string", "string?")]
    [InlineData(" : DreamBig.Entities.IActorStamped<string?>", "string?", "string", "string?")]
    [InlineData("", "System.Collections.Generic.List<string?>", "System.Collections.Generic.List<string>", "System.Collections.Generic.List<string>?")]
    public void An_explicit_implementation_with_another_nullability_is_not_generated_again(string interfaces, string listed, string actorType, string visible)
    {
        var value = listed.StartsWith("string", StringComparison.Ordinal) ? "\"own\"" : $"new {listed}()";
        var source = $$"""
            #pragma warning disable CS1591
            [DreamBig.Entities.Entity(ActorType = typeof({{actorType}}))]
            public partial class Target{{interfaces}}
            {
                public int Reads;
                {{listed}} DreamBig.Entities.IActorStamped<{{listed}}>.CreatedBy { get { Reads++; return {{value}}; } set { } }
            }
            public static class Probe
            {
                public static string Run()
                {
                    var target = new Target();
                    DreamBig.Entities.IActorStamped<{{listed}}> listed = target;
                    _ = listed.CreatedBy;
                    listed.UpdatedBy = {{value}};
                    {{visible}} visible = target.UpdatedBy;
                    return $"{target.Reads} {visible is null} {target.CreatedBy is null}";
                }
            }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("1 False True", GeneratorHarness.Invoke(output, "Probe", "Run"));
    }

    /// <summary>A member of the Consumer's own stands in through a forwarder only where the interface does not find it by itself.</summary>
    [Theory]
    [InlineData("public string CreatedBy { get; set; } = \"\";", "UpdatedBy")]
    [InlineData("public string? CreatedBy { get; set; }", "CreatedBy", "UpdatedBy")]
    [InlineData("public string CreatedBy { get; private set; } = \"\";", "CreatedBy", "UpdatedBy")]
    [InlineData("[System.Obsolete(\"\", true)] public string? CreatedBy { get; set; }", "CreatedBy", "UpdatedBy")]
    public void A_Consumer_member_stands_in_behind_a_listed_interface_with_another_nullability(string member, params string[] expected)
    {
        var source = $$"""
            #pragma warning disable CS1591
            [DreamBig.Entities.Entity] public partial class Target : DreamBig.Entities.IActorStamped<string> { {{member}} }
            public static class Probe
            {
                public static string Run()
                {
                    DreamBig.Entities.IActorStamped<string> listed = new Target();
                    listed.CreatedBy = "alice";
                    return listed.CreatedBy;
                }
            }
            """;

        foreach (var version in new[] { LanguageVersion.CSharp8, LanguageVersion.Latest })
        {
            var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(version), source));

            Assert.Equal(["DBENT008 Target"], Reported(diagnostics, source));
            Assert.Empty(GeneratorHarness.Problems(output));
            Assert.Equal("alice", GeneratorHarness.Invoke(output, "Probe", "Run"));
            Assert.Equal(expected, GeneratedForwarders(driver));
        }
    }

    /// <summary>
    /// The generated part is the same as without the listed interface when that has the generated nullability, comes from
    /// code without nullable annotations, or is another interface to C#.
    /// </summary>
    [Theory]
    [InlineData("", "", "IActorStamped<string?>")]
    [InlineData("", "#nullable disable", "IActorStamped<string>")]
    [InlineData("IdType = typeof(string), UseIdEquality = true", "#nullable disable", "IHasId<string>, System.IEquatable<Target>")]
    [InlineData("ActorType = typeof(List<string>)", "#nullable disable", "IActorStamped<List<string>>")]
    [InlineData("UseIdEquality = true", "", "System.IEquatable<Target>")]
    [InlineData("UseConcurrencyToken = true", "", "IHasConcurrencyToken<byte[]?>, IHasId<System.Guid>")]
    [InlineData("ActorType = typeof(int)", "", "IActorStamped<int?>")]
    [InlineData("ActorType = typeof(int)", "", "IActorStamped<int>", "int IActorStamped<int>.CreatedBy { get; set; } int IActorStamped<int>.UpdatedBy { get; set; }")]
    public void A_listed_interface_with_no_other_nullability_does_not_change_the_generated_part(string settings, string nullable, string interfaces, string members = "")
    {
        var listed = Generate($" : {interfaces}", members);
        Assert.Equal(Generate("", ""), listed);

        string Generate(string baseList, string body)
        {
            var source = $$"""
                #pragma warning disable CS1591
                using System.Collections.Generic;
                using DreamBig.Entities;
                [Entity({{settings}})]
                {{nullable}}
                public partial class Target{{baseList}} { {{body}} }
                """;
            var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));
            Assert.Empty(diagnostics);
            Assert.Empty(GeneratorHarness.Problems(output));
            return Assert.Single(driver.GetRunResult().GeneratedTrees).ToString();
        }
    }

    /// <summary>The interface can be listed on a part in a file that does not have the <c>[Entity]</c>.</summary>
    [Fact]
    public void An_edit_in_another_file_that_lists_an_interface_regenerates_the_Entity()
    {
        const string Entity = "[DreamBig.Entities.Entity] internal partial class Target { }";
        var compilation = GeneratorHarness.Compile(Entity, "internal partial class Target { }");
        var driver = GeneratorHarness.Driver().RunGeneratorsAndUpdateCompilation(compilation, out var before, out _, TestContext.Current.CancellationToken);
        Assert.Empty(GeneratorHarness.Problems(before));

        var edited = GeneratorHarness.Compile(Entity, "internal partial class Target : DreamBig.Entities.IActorStamped<string> { }");
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation.ReplaceSyntaxTree(compilation.SyntaxTrees[1], edited.SyntaxTrees[1]), out var output, out var diagnostics, TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["CreatedBy", "UpdatedBy"], GeneratedForwarders(driver));
    }

    /// <summary>
    /// Only the interface member that the generator would implement counts: the group's other members, and the same
    /// interface with another type argument, are generated as usual.
    /// </summary>
    [Theory]
    [InlineData("string? DreamBig.Entities.IActorStamped<string?>.CreatedBy { get; set; }", "UpdatedBy")]
    [InlineData("\n#nullable disable\nstring DreamBig.Entities.IActorStamped<string>.CreatedBy { get; set; }\n#nullable enable\n", "UpdatedBy")]
    [InlineData("int DreamBig.Entities.IActorStamped<int>.CreatedBy { get; set; } int DreamBig.Entities.IActorStamped<int>.UpdatedBy { get; set; }", "CreatedBy", "UpdatedBy")]
    public void Only_the_interface_members_the_Entity_implements_are_left_out(string declared, params string[] expected)
    {
        var interfaces = declared.Contains("<int>", StringComparison.Ordinal) ? " : DreamBig.Entities.IActorStamped<int>" : string.Empty;
        var source = $$"""
            #pragma warning disable CS1591
            [DreamBig.Entities.Entity(CreatedByName = "Author", UpdatedByName = "Editor", UseId = false, UseTimestamps = false)]
            public partial class Target{{interfaces}} { {{declared}} }
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["Author", "Editor"], GeneratedProperties(driver));
        Assert.Equal(expected, GeneratedForwarders(driver));
    }

    /// <summary>The name that collides can come from the Entity defaults, and differ per Entity.</summary>
    [Fact]
    public void Collisions_are_found_under_the_names_from_the_Entity_defaults()
    {
        const string Source = """
            #pragma warning disable CS1591
            [assembly: DreamBig.Entities.EntityDefaults(IdName = "{Entity}Id", UseTimestamps = false, UseActor = false)]

            [DreamBig.Entities.Entity]
            public partial class Order
            {
                public System.Guid OrderId { get; set; }
                public int Id { get; set; }
            }

            [DreamBig.Entities.Entity]
            public partial class Line
            {
                public System.Guid OrderId { get; set; }
                public string? CreatedBy { get; set; }
            }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Equal(["DBENT008 Order"], Reported(diagnostics, Source));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["OrderId", "CreatedBy", "LineId"], PublicPropertyNames(output.GetTypeByMetadataName("Line")!));
    }

    /// <summary>Soft delete's two interfaces are apart, so an error on a member of one leaves the other in place.</summary>
    [Theory]
    [InlineData("public bool IsDeleted { get; private set; } public System.DateTimeOffset? DeletedAt; public string? DeletedBy { get; set; }", "IsDeleted, DeletedAt, DeletedBy", "DBENT008 Target")]
    [InlineData("public bool? IsDeleted { get; set; }", "DeletedBy", "DBENT009 IsDeleted")]
    [InlineData("public bool IsDeleted { get; set; } public System.DateTimeOffset DeletedAt { get; set; }", "DeletedBy", "DBENT008 Target", "DBENT009 DeletedAt")]
    [InlineData("public string? DeletedBy { get; }", "IsDeleted, DeletedAt", "DBENT009 DeletedBy")]
    public void Collisions_with_Soft_delete_members_are_found(string members, string exposed, params string[] expected)
    {
        var source = $$"""
            #pragma warning disable CS1591
            [DreamBig.Entities.Entity(UseSoftDelete = true, UseId = false, UseTimestamps = false)]
            public partial class Target { {{members}} }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Equal(expected, Reported(diagnostics, source));
        Assert.Empty(GeneratorHarness.Problems(output));
        var interfaceMembers = output.GetTypeByMetadataName("Target")!.AllInterfaces.SelectMany(type => type.GetMembers().OfType<IPropertySymbol>()).Select(property => property.Name);
        Assert.Equal($"CreatedBy, UpdatedBy, {exposed}", string.Join(", ", interfaceMembers));
    }

    /// <summary>The Concurrency token collides under its own default name, <c>RowVersion</c>, or the one from its Name template.</summary>
    [Theory]
    [InlineData("", "public byte[]? RowVersion { get; private set; }", true, "DBENT008 Target")]
    [InlineData("", "public byte[] RowVersion { get; set; } = new byte[0];", true, "DBENT008 Target")]
    [InlineData("", "public byte[]? ConcurrencyToken { get; set; }", true)]
    [InlineData(", ConcurrencyTokenType = typeof(uint), ConcurrencyTokenName = \"xmin\"", "public uint xmin;", true, "DBENT008 Target")]
    [InlineData("", "public long RowVersion { get; set; }", false, "DBENT009 RowVersion")]
    [InlineData("", "public byte[]? RowVersion { get; }", false, "DBENT009 RowVersion")]
    public void Collisions_with_the_Concurrency_token_are_found(string settings, string member, bool hasInterface, params string[] expected)
    {
        var source = $$"""
            #pragma warning disable CS1591
            [DreamBig.Entities.Entity(UseConcurrencyToken = true, UseId = false, UseTimestamps = false, UseActor = false{{settings}})]
            public partial class Target { {{member}} }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Equal(expected, Reported(diagnostics, source));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(hasInterface, output.GetTypeByMetadataName("Target")!.AllInterfaces.Any(type => type.Name == "IHasConcurrencyToken"));
    }

    /// <summary>
    /// <c>Virtual</c> and <c>SetterAccess</c> shape only the generated members. A member the Entity already has stays as
    /// it is, and the interfaces set both kinds.
    /// </summary>
    [Theory]
    [InlineData("Public")]
    [InlineData("Protected")]
    [InlineData("Private")]
    [InlineData("Init")]
    public void A_Consumer_member_can_be_stamped_whatever_the_SetterAccess(string access)
    {
        var source = $$"""
            #pragma warning disable CS1591
            [DreamBig.Entities.Entity(Virtual = true, SetterAccess = DreamBig.Entities.SetterAccess.{{access}}, CreatedByName = "Author")]
            public partial class Target
            {
                public System.Guid Id { get; set; }
                public string? Author { get; private set; }
                public int CreatedAt { get; set; }
            }

            public static class Probe
            {
                public static string Run()
                {
                    var entity = new Target();
                    ((DreamBig.Entities.IHasId<System.Guid>)entity).Id = new System.Guid("6f1c1a52-6a4e-4d43-9c2b-6a1f8b7f0c11");
                    DreamBig.Entities.IActorStamped<string?> actors = entity;
                    actors.CreatedBy = "alice";
                    actors.UpdatedBy = "bob";
                    return $"{entity.Id}|{entity.Author}|{entity.UpdatedBy}";
                }
            }
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Equal(["DBENT008 Target", "DBENT009 CreatedAt"], Reported(diagnostics, source));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["UpdatedAt", "UpdatedBy"], GeneratedProperties(driver));
        Assert.DoesNotContain("IHasId<global::System.Guid>.Id", Assert.Single(driver.GetRunResult().GeneratedTrees).ToString(), StringComparison.Ordinal);
        Assert.Equal("6f1c1a52-6a4e-4d43-9c2b-6a1f8b7f0c11|alice|bob", GeneratorHarness.Invoke(output, "Probe", "Run"));
    }

    /// <summary>A member the Entity cannot access does not take the name, so the group is generated as usual.</summary>
    [Fact]
    public void A_private_member_of_a_base_class_is_not_a_collision()
    {
        const string Source = """
            #pragma warning disable CS0169, CS1591
            public class Root { private int Id; }
            [DreamBig.Entities.Entity] public partial class Target : Root { }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(5, EntityInterfaces(output, "Target").Count());
    }

    /// <summary>
    /// A member of another type cannot implement the interface: an error on its name says what to change, that group's
    /// interface is left out, and the rest is generated.
    /// </summary>
    [Theory]
    [InlineData("", "", "public int Id { get; set; }", "Id", "int", "System.Guid")]
    [InlineData("", "", "public System.Guid? Id { get; set; }", "Id", "System.Guid?", "System.Guid")]
    [InlineData("", "", "private string? Id = null;", "Id", "string?", "System.Guid")]
    [InlineData("IdName = \"{Entity}Key\"", "", "public long TargetKey { get; set; }", "TargetKey", "long", "System.Guid")]
    [InlineData("", "protected int Id { get; set; }", "", "Id", "int", "System.Guid")]
    public void Reports_DBENT009_on_a_Consumer_member_of_another_type(string settings, string inherited, string declared, string name, string type, string expectedType)
    {
        var source = $$"""
            #pragma warning disable CS0414, CS1591
            public class Root { {{inherited}} }
            [DreamBig.Entities.Entity({{settings}})]
            public partial class Target : Root { {{declared}} }
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        var diagnostic = Assert.Single(diagnostics);
        var line = declared.Length > 0 ? 3 : 1;
        AssertReported(diagnostic, "DBENT009", source, name, line, source.Split('\n')[line].IndexOf(name, StringComparison.Ordinal));
        Assert.Equal(
            $"The Entity 'Target' already has a member '{name}' of type '{type}', but the generated member of that name has type '{expectedType}'; change the type of either one so they match, or use a Name template to give the generated member another name",
            diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["CreatedAt", "UpdatedAt", "CreatedBy", "UpdatedBy"], GeneratedProperties(driver));
        Assert.Equal(["CreatedAt", "UpdatedAt", "CreatedBy", "UpdatedBy"], EntityInterfaces(output, "Target"));
    }

    /// <summary>A member that the interface could not read and set is an error too, whatever its type.</summary>
    [Theory]
    [InlineData("partial class Target { public System.Guid Id { get; } }")]
    [InlineData("partial class Target { public System.Guid Id { get; init; } }")]
    [InlineData("partial class Target { public readonly System.Guid Id; }")]
    [InlineData("partial class Target { public static System.Guid Id { get; set; } }")]
    [InlineData("partial class Target { public void Id() { } public void Id(int value) { } }")]
    [InlineData("partial class Target { public event System.Action? Id { add { } remove { } } }")]
    [InlineData("partial class Target { public sealed class Id { } }")]
    [InlineData("partial record Target(System.Guid Id);")]
    [InlineData("partial class Target : Root { } public class Root { public System.Guid Id { get; private set; } }")]
    public void Reports_DBENT009_on_a_Consumer_member_that_cannot_be_read_and_set(string declaration)
    {
        var source = "#pragma warning disable CS1591\n[DreamBig.Entities.Entity] public " + declaration;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Equal(["DBENT009 Id"], Reported(diagnostics, source));
        Assert.Equal(
            "The Entity 'Target' already has a member 'Id', but it cannot take the place of the generated member of that name because the Entity cannot both read and set it; make it a property with get and set accessors, or use a Name template to give the generated member another name",
            Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["CreatedAt", "UpdatedAt", "CreatedBy", "UpdatedBy"], EntityInterfaces(output, "Target"));
    }

    /// <summary>
    /// With one member of a group in error, its other members are still there, renamed ones too, so code that uses them
    /// gets no errors of its own; only the interface is missing. Every collision is reported at once.
    /// </summary>
    [Fact]
    public void An_error_on_one_member_leaves_out_only_the_interface_of_its_group()
    {
        const string Source = """
            /// <summary>An Entity.</summary>
            [DreamBig.Entities.Entity(UpdatedAtName = "Changed")]
            public partial class Target
            {
                /// <summary>Same type.</summary>
                public System.Guid Id { get; set; }
                /// <summary>Another type.</summary>
                public string? CreatedAt { get; set; }
                /// <summary>Another type.</summary>
                public int CreatedBy { get; set; }
                /// <summary>Same type.</summary>
                public string? UpdatedBy { get; set; }
            }
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Equal(["DBENT008 Target", "DBENT009 CreatedAt", "DBENT009 CreatedBy"], Reported(diagnostics, Source));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["Changed"], GeneratedProperties(driver));
        Assert.Equal(["Id"], EntityInterfaces(output, "Target"));
        Assert.DoesNotContain("ITimestamped", Assert.Single(driver.GetRunResult().GeneratedTrees).ToString(), StringComparison.Ordinal);
    }

    /// <summary>A member from a referenced assembly has no source to point at, so the error is on the Entity's name.</summary>
    [Fact]
    public void Reports_DBENT009_on_the_Entity_for_a_member_of_a_base_class_in_another_assembly()
    {
        const string Source = """
            /// <summary>An Entity.</summary>
            [DreamBig.Entities.Entity(IdName = "Message", UseTimestamps = false, UseActor = false)]
            public partial class Target : System.Exception;
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Equal(["DBENT009 Target"], Reported(diagnostics, Source));
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    [Theory]
    [InlineData("[DreamBig.Entities.Entity] public partial class Target { public Missing Id { get; set; } }")]
    [InlineData("public class Plain { public Missing Id { get; set; } } [DreamBig.Entities.Entity] public partial class Target : Plain;")]
    public void A_Consumer_member_whose_type_does_not_exist_is_reported_only_by_the_compiler(string source)
    {
        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile($"#pragma warning disable CS1591\n{source}"));

        Assert.Empty(diagnostics);
        Assert.Equal("CS0246", Assert.Single(GeneratorHarness.Problems(output)).Id);
    }

    /// <summary>Entity hierarchies are no collision with Consumer members, so a base Entity's own member is not reported on the derived one.</summary>
    [Fact]
    public void A_member_of_a_base_class_that_is_an_Entity_is_not_reported_as_a_collision()
    {
        const string Source = """
            #pragma warning disable CS1591
            [DreamBig.Entities.Entity] public partial class Animal { public int Id { get; set; } }
            [DreamBig.Entities.Entity] public partial class Dog : Animal { }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Equal(["DBENT009 Id"], Reported(diagnostics, Source));
        Assert.Contains("'Animal'", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);

        Assert.Empty(GeneratorHarness.Problems(output));
    }

    private const string SoftDeleteProbe = """

        internal static class Probe
        {
            public static string Run()
            {
                var dog = new Dog();
                DreamBig.Entities.IHasId<System.Guid> identity = dog;
                DreamBig.Entities.IActorStamped<string?> actors = dog;
                DreamBig.Entities.ISoftDeletable<System.DateTimeOffset> deletion = dog;
                DreamBig.Entities.IDeletionActorStamped<string?> deletionActor = dog;
                identity.Id = new System.Guid("6f1c1a52-6a4e-4d43-9c2b-6a1f8b7f0c11");
                actors.CreatedBy = "alice";
                deletion.IsDeleted = true;
                deletion.DeletedAt = System.DateTimeOffset.UnixEpoch;
                deletionActor.DeletedBy = "bob";
                return $"{dog.Id}|{dog.CreatedBy}|{dog.IsDeleted}|{dog.DeletedAt:yyyy}|{dog.DeletedBy}";
            }
        }
        """;

    private const string SoftDeleteExpected = "6f1c1a52-6a4e-4d43-9c2b-6a1f8b7f0c11|alice|True|1970|bob";

    /// <summary>The base Entity may be the direct base class or further up, and generic, nested or a record.</summary>
    [Theory]
    [InlineData("[Entity] public partial class Animal; [Entity(UseSoftDelete = true)] public partial class Dog : Animal;")]
    [InlineData("[Entity] public partial record Animal; [Entity(UseSoftDelete = true)] public sealed partial record Dog : Animal;")]
    [InlineData("[Entity] public abstract partial class Animal<T>; public class Pet : Animal<int>; [Entity(UseSoftDelete = true)] public partial class Dog : Pet;")]
    [InlineData("public partial class Zoo { [Entity] public partial class Animal; } [Entity(UseSoftDelete = true)] public partial class Dog : Zoo.Animal;")]
    public void A_derived_Entity_gets_only_the_Member_groups_its_base_lacks(string declarations)
    {
        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile("#pragma warning disable CS1591\nusing DreamBig.Entities;\n" + declarations + SoftDeleteProbe));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["IsDeleted", "DeletedAt", "DeletedBy"], PublicPropertyNames(output.GetTypeByMetadataName("Dog")!));
        Assert.Equal(SoftDeleteExpected, GeneratorHarness.Invoke(output, "Probe", "Run"));
    }

    /// <summary>The groups add up over the whole hierarchy, and the settings of the base Entity include the Entity defaults.</summary>
    [Theory]
    [InlineData("", "", "", "")]
    [InlineData("", "UseActor = false", "", "string? CreatedBy, string? UpdatedBy")]
    [InlineData("UseConcurrencyToken = true", "", "", "")]
    [InlineData("UseConcurrencyToken = true", "UseConcurrencyToken = false", "", "byte[]? RowVersion")]
    [InlineData("IdName = \"{Entity}Id\"", "UseTimestamps = false", "", "DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt")]

    // Soft delete shares the types of the base Entity's Timestamps and Actor, and the other way round.
    [InlineData("", "TimestampType = typeof(DateTime), ActorType = typeof(Guid)", "UseSoftDelete = true", "bool IsDeleted, DateTime? DeletedAt, Guid? DeletedBy")]
    [InlineData("", "TimestampType = typeof(DateTime), UseTimestamps = false, UseActor = false, UseSoftDelete = true", "", "DateTime CreatedAt, DateTime? UpdatedAt, string? CreatedBy, string? UpdatedBy, string? DeletedBy")]

    // A setting of a group the base Entity lacks is the derived Entity's own.
    [InlineData("", "UseId = false, IdType = typeof(int)", "IdType = typeof(long), IdName = \"{Entity}Id\"", "long DogId")]
    public void The_settings_of_the_base_Entity_decide_what_a_derived_Entity_gets(string defaults, string animal, string dog, string members)
    {
        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile($$"""
            #pragma warning disable CS1591
            using System;
            using DreamBig.Entities;
            [assembly: EntityDefaults({{defaults}})]
            [Entity({{animal}})] public partial class Animal;
            [Entity({{dog}})] public partial class Dog : Animal;
            [Entity] public partial class Puppy : Dog;
            """));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(members, string.Join(", ", PublicProperties(output.GetTypeByMetadataName("Dog")!).Select(property => $"{ShortName(property.Type)} {property.Name}")));
        Assert.Empty(PublicPropertyNames(output.GetTypeByMetadataName("Puppy")!));
    }

    /// <summary>The base Entity has the Entity defaults of its own assembly, not those of the derived Entity's.</summary>
    [Theory]
    [InlineData("", "", "IsDeleted, DeletedAt, DeletedBy")]
    [InlineData("[assembly: EntityDefaults(UseConcurrencyToken = true)]", "[assembly: EntityDefaults(IdType = typeof(long), IdName = \"Key\", TimestampType = typeof(System.DateTime), UseActor = false)]", "IsDeleted, DeletedAt, DeletedBy")]
    [InlineData("", "[assembly: EntityDefaults(UseConcurrencyToken = true)]", "IsDeleted, DeletedAt, DeletedBy, RowVersion")]
    public void The_base_Entity_can_be_in_a_referenced_assembly(string libraryDefaults, string defaults, string members)
    {
        var library = GeneratorHarness.EmitLibrary($"#pragma warning disable CS1591\nusing DreamBig.Entities;\n{libraryDefaults}\n[Entity] public partial class Animal;");
        var compilation = GeneratorHarness.Compile($"#pragma warning disable CS1591\nusing DreamBig.Entities;\n{defaults}\n[Entity(UseSoftDelete = true)] public partial class Dog : Animal;" + SoftDeleteProbe)
            .AddReferences(MetadataReference.CreateFromImage(library));

        var (output, diagnostics, _) = GeneratorHarness.Run(compilation);

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(members, string.Join(", ", PublicPropertyNames(output.GetTypeByMetadataName("Dog")!)));
        Assert.Equal(SoftDeleteExpected, GeneratorHarness.Invoke(output, "Probe", "Run", library));
    }

    /// <summary>A member of the base Entity, its own or generated, takes the place of one the derived Entity would get, without a warning.</summary>
    [Theory]
    [InlineData("", "public bool IsDeleted { get; protected set; }", "UseSoftDelete = true", "DeletedAt, DeletedBy")]
    [InlineData("CreatedByName = \"Person\"", "", "UseSoftDelete = true, DeletedByName = \"Person\"", "IsDeleted, DeletedAt")]
    [InlineData("CreatedByName = \"Person\", SetterAccess = SetterAccess.Protected", "", "UseSoftDelete = true, DeletedByName = \"Person\"", "IsDeleted, DeletedAt")]
    [InlineData("IdName = \"Person\"", "", "UseSoftDelete = true, DeletedByName = \"Person\"", "DBENT009 Dog")]
    [InlineData("CreatedByName = \"Person\", SetterAccess = SetterAccess.Private", "", "UseSoftDelete = true, DeletedByName = \"Person\"", "DBENT009 Dog")]
    public void A_member_of_the_base_Entity_stands_in_for_a_member_of_a_group_it_lacks(string animal, string animalMember, string dog, string expected)
    {
        var source = $$"""
            #pragma warning disable CS1591
            using DreamBig.Entities;
            [Entity({{animal}})] public partial class Animal { {{animalMember}} }
            [Entity({{dog}})] public partial class Dog : Animal { }
            """;

        foreach (var split in new[] { false, true })
        {
            var parts = source.Split("[Entity(" + dog);
            var derived = "#pragma warning disable CS1591\nusing DreamBig.Entities;\n[Entity(" + dog + parts[1];
            var compilation = split
                ? GeneratorHarness.Compile(derived).AddReferences(MetadataReference.CreateFromImage(GeneratorHarness.EmitLibrary(parts[0])))
                : GeneratorHarness.Compile(source);

            var (output, diagnostics, _) = GeneratorHarness.Run(compilation);

            Assert.Empty(GeneratorHarness.Problems(output));
            if (expected.StartsWith("DBENT", StringComparison.Ordinal))
            {
                Assert.Equal([expected], Reported(diagnostics, split ? derived : source));
            }
            else
            {
                Assert.Empty(diagnostics);
                Assert.Equal(expected, string.Join(", ", PublicPropertyNames(output.GetTypeByMetadataName("Dog")!)));
                Assert.Contains(output.GetTypeByMetadataName("Dog")!.AllInterfaces, i => i.Name == "IDeletionActorStamped");
            }
        }
    }

    /// <summary>
    /// A member of the base Entity's own that only it can use took the place of a generated one there. The derived Entity
    /// cannot see it, so it gets its own, and Entities further down get that one.
    /// </summary>
    [Theory]
    [InlineData("[Entity(CreatedByName = \"Person\")] public partial class Animal { private string? Person { get; set; } }", "Animal")]
    [InlineData("[Entity(CreatedByName = \"Person\")] public partial class Animal<T> { private string? Person { get; set; } }", "Animal<int>")]
    [InlineData("public partial class Zoo { private string? Person { get; set; } [Entity(CreatedByName = \"Person\")] public partial class Animal : Zoo; }", "Zoo.Animal")]
    [InlineData("public class Living { internal string? Person { get; set; } } [Entity(CreatedByName = \"Person\")] public partial class Animal : Living;", "Animal", true)]
    public void A_member_of_the_base_Entity_that_the_derived_one_cannot_access_does_not_stand_in(string baseEntity, string baseName, bool onlyInLibrary = false)
    {
        const string Usings = "#pragma warning disable CS1591\nusing DreamBig.Entities;\n";
        var derived = $$"""

            [Entity(UseSoftDelete = true, DeletedByName = "Person")] public partial class Dog : {{baseName}};
            [Entity(UseConcurrencyToken = true, ConcurrencyTokenType = typeof(string), ConcurrencyTokenName = "Person")] public partial class Puppy : Dog;
            internal static class Probe
            {
                public static string Run()
                {
                    var puppy = new Puppy();
                    ((IActorStamped<string?>)puppy).CreatedBy = "alice";
                    ((IDeletionActorStamped<string?>)puppy).DeletedBy = "bob";
                    return $"{((IActorStamped<string?>)puppy).CreatedBy}|{puppy.Person}|{((IHasConcurrencyToken<string?>)puppy).ConcurrencyToken}";
                }
            }
            """;

        foreach (var split in onlyInLibrary ? new[] { true } : [false, true])
        {
            byte[][] libraries = split ? [GeneratorHarness.EmitLibrary(Usings + baseEntity)] : [];
            var compilation = GeneratorHarness.Compile(Usings + (split ? string.Empty : baseEntity) + derived)
                .AddReferences(libraries.Select(library => MetadataReference.CreateFromImage(library)));

            var (output, diagnostics, _) = GeneratorHarness.Run(compilation);

            Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id != "DBENT008");
            Assert.Empty(GeneratorHarness.Problems(output));
            Assert.Equal(["IsDeleted", "DeletedAt", "Person"], PublicPropertyNames(output.GetTypeByMetadataName("Dog")!));
            Assert.Empty(PublicPropertyNames(output.GetTypeByMetadataName("Puppy")!));
            Assert.Equal("alice|bob|bob", GeneratorHarness.Invoke(output, "Probe", "Run", libraries));
        }
    }

    /// <summary>
    /// The base Entity's group stays as it is, and the groups it lacks are generated anyway, with its types, so that
    /// code using them gets no errors of its own.
    /// </summary>
    [Theory]
    [InlineData("", "", "IdType = typeof(long)", "long", "System.Guid")]
    [InlineData("", "IdType = typeof(int?)", "IdType = typeof(int)", "int", "int?")]
    [InlineData("", "IdType = typeof(System.Collections.Generic.List<int>)", "IdType = typeof(System.Collections.Generic.List<int?>)", "System.Collections.Generic.List<int?>?", "System.Collections.Generic.List<int>?")]
    [InlineData("IdType = typeof(long)", "", "IdType = typeof(System.Guid)", "System.Guid", "long")]
    [InlineData("", "", "TimestampType = typeof(System.DateTime)", "System.DateTime", "System.DateTimeOffset")]
    [InlineData("", "UseTimestamps = false, UseSoftDelete = true", "TimestampType = typeof(System.DateTime)", "System.DateTime", "System.DateTimeOffset")]
    [InlineData("", "", "ActorType = typeof(System.Guid)", "System.Guid?", "string?")]
    [InlineData("", "UseConcurrencyToken = true", "ConcurrencyTokenType = typeof(uint)", "uint", "byte[]?")]
    [InlineData("", "", "IdName = \"Key\"", "Key", "Id")]
    [InlineData("IdName = \"{Entity}Id\"", "", "IdName = \"{Entity}Id\"", "DogId", "AnimalId")]
    [InlineData("", "", "CreatedAtName = \"Created\"", "Created", "CreatedAt")]
    [InlineData("", "", "UpdatedAtName = \"Updated\"", "Updated", "UpdatedAt")]
    [InlineData("", "", "CreatedByName = \"Author\"", "Author", "CreatedBy")]
    [InlineData("", "", "UpdatedByName = \"event\"", "event", "UpdatedBy")]
    [InlineData("", "UseSoftDelete = true", "IsDeletedName = \"Gone\"", "Gone", "IsDeleted")]
    [InlineData("", "UseSoftDelete = true", "DeletedAtName = \"Gone\"", "Gone", "DeletedAt")]
    [InlineData("", "UseSoftDelete = true", "DeletedByName = \"Gone\"", "Gone", "DeletedBy")]
    [InlineData("", "UseConcurrencyToken = true", "ConcurrencyTokenName = \"Version\"", "Version", "RowVersion")]
    public void Reports_DBENT010_on_a_setting_that_conflicts_with_a_group_of_the_base_Entity(string defaults, string animal, string dog, string given, string inherited)
    {
        var source = $"using DreamBig.Entities;\n[assembly: EntityDefaults({defaults})]\n#pragma warning disable CS1591\n[Entity({animal})] public partial class Animal;\npublic class Pet : Animal;\n[Entity({dog}, UseSoftDelete = true)] public partial class Dog : Pet;";

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        var diagnostic = Assert.Single(diagnostics);
        AssertReported(diagnostic, "DBENT010", source, dog, line: 5, "[Entity(".Length);
        var setting = dog.Split(' ')[0];
        Assert.Equal(
            $"The Entity 'Dog' sets {setting}, which gives '{given}', but its base Entity 'Animal' already has '{inherited}'; remove {setting} from 'Dog', or change it on 'Animal' instead",
            diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Contains(output.GetTypeByMetadataName("Dog")!.AllInterfaces, i => i.Name == "ISoftDeletable");
    }

    [Theory]
    [InlineData("", "UseId")]
    [InlineData("", "UseTimestamps")]
    [InlineData("", "UseActor")]
    [InlineData("UseSoftDelete = true", "UseSoftDelete")]
    [InlineData("UseConcurrencyToken = true", "UseConcurrencyToken")]
    public void Reports_DBENT011_on_an_opt_out_of_a_group_of_the_base_Entity(string animal, string flag)
    {
        var source = $"using DreamBig.Entities;\n#pragma warning disable CS1591\n[Entity({animal})] public partial class Animal;\n[Entity({flag} = false)] public partial class Dog : Animal;";

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        var diagnostic = Assert.Single(diagnostics);
        AssertReported(diagnostic, "DBENT011", source, $"{flag} = false", line: 3, column: 8, DiagnosticSeverity.Warning);
        Assert.Equal(
            $"The Entity 'Dog' sets {flag} to false, which has no effect because its base Entity 'Animal' has that Member group; remove {flag} from 'Dog', or set it to false on 'Animal' instead",
            diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Empty(PublicPropertyNames(output.GetTypeByMetadataName("Dog")!));
    }

    /// <summary>The message names the base Entity that has the group, which need not be the nearest one.</summary>
    [Fact]
    public void Every_setting_that_conflicts_with_the_hierarchy_is_reported_at_once()
    {
        const string Source = """
            using DreamBig.Entities;
            #pragma warning disable CS1591
            [Entity(UseActor = false)] public partial class Animal;
            [Entity(ActorType = typeof(System.Guid))] public partial class Dog : Animal;
            [Entity(UseId = false, IdType = typeof(long), ActorType = typeof(int))] public partial class Puppy : Dog;
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Equal(["DBENT010 ActorType = typeof(int)", "DBENT010 IdType = typeof(long)", "DBENT011 UseId = false"], Reported(diagnostics, Source));
        Assert.Contains("base Entity 'Dog'", diagnostics.Single(diagnostic => diagnostic.Location.SourceSpan.Start == Source.IndexOf("ActorType = typeof(int)", StringComparison.Ordinal)).GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.All(diagnostics.Where(diagnostic => !diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture).Contains("ActorType", StringComparison.Ordinal)), diagnostic => Assert.Contains("base Entity 'Animal'", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    /// <summary>Repeating what the base Entity has is fine, and so are settings of the derived Entity's own members.</summary>
    [Theory]
    [InlineData("", "UseId = true, IdType = typeof(System.Guid), IdName = \"Id\", TimestampType = typeof(System.DateTimeOffset), ActorType = typeof(string)")]
    [InlineData("IdType = typeof(System.Collections.Generic.List<string?>)", "IdType = typeof(System.Collections.Generic.List<string?>)")]
    [InlineData("IdType = typeof((int a, int b))", "IdType = typeof((int a, int b))")]
    [InlineData("IdType = typeof((int a, int b))", "IdType = typeof((int, int))")]
    [InlineData("IdType = typeof(System.Collections.Generic.Dictionary<nint, int?[]>.KeyCollection)", "IdType = typeof(System.Collections.Generic.Dictionary<nint, int?[]>.KeyCollection)")]
    [InlineData("ActorType = typeof(int)", "ActorType = typeof(int?)")]
    [InlineData("ActorType = typeof(int?)", "ActorType = typeof(int)")]
    [InlineData("IdName = \"{Entity}Id\"", "IdName = \"AnimalId\"")]
    [InlineData("", "UseSoftDelete = false, IsDeletedName = \"Gone\", UseConcurrencyToken = false, ConcurrencyTokenType = typeof(long)")]
    [InlineData("SetterAccess = SetterAccess.Private", "SetterAccess = SetterAccess.Init, Virtual = true")]
    public void Settings_that_agree_with_the_base_Entity_are_not_reported(string animal, string dog)
    {
        var usings = "#pragma warning disable CS1591\nusing DreamBig.Entities;\n";
        var baseEntity = $"[Entity({animal})] public partial class Animal;\n";
        var derived = $"[Entity({dog})] public partial class Dog : Animal;";

        foreach (var compilation in new[]
        {
            GeneratorHarness.Compile(usings + baseEntity + derived),
            GeneratorHarness.Compile(usings + derived).AddReferences(MetadataReference.CreateFromImage(GeneratorHarness.EmitLibrary(usings + baseEntity))),
        })
        {
            var (output, diagnostics, _) = GeneratorHarness.Run(compilation);

            Assert.Empty(diagnostics);
            Assert.Empty(GeneratorHarness.Problems(output));
        }
    }

    [Theory]
    [InlineData("", "", "IdName = \"Key\"", "DBENT010 IdName = \"Key\"")]
    [InlineData("[assembly: EntityDefaults(IdType = typeof(long))]", "", "UseId = false, IdType = typeof(System.Guid)", "DBENT010 IdType = typeof(System.Guid)", "DBENT011 UseId = false")]
    public void Settings_that_conflict_with_a_base_Entity_in_a_referenced_assembly_are_reported(string libraryDefaults, string animal, string dog, params string[] expected)
    {
        var library = GeneratorHarness.EmitLibrary($"#pragma warning disable CS1591\nusing DreamBig.Entities;\n{libraryDefaults}\n[Entity({animal})] public partial class Animal;");
        var source = $"#pragma warning disable CS1591\n[DreamBig.Entities.Entity({dog})] public partial class Dog : Animal;";

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source).AddReferences(MetadataReference.CreateFromImage(library)));

        Assert.Equal(expected, Reported(diagnostics, source));
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    /// <summary>The members are nullable either way, so the type with and without <c>?</c> is one setting.</summary>
    [Theory]
    [InlineData("int", "int?")]
    [InlineData("int?", "int")]
    public void An_ActorType_agrees_with_its_nullable_form_on_the_Entity_defaults_of_the_base_Entity(string libraryType, string type)
    {
        var library = GeneratorHarness.EmitLibrary($"#pragma warning disable CS1591\nusing DreamBig.Entities;\n[assembly: EntityDefaults(ActorType = typeof({libraryType}))]\n[Entity] public partial class Animal;");
        var source = $"#pragma warning disable CS1591\n[DreamBig.Entities.Entity(ActorType = typeof({type}))] public partial class Dog : Animal;";

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source).AddReferences(MetadataReference.CreateFromImage(library)));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    /// <summary>
    /// The base Entity's type can be in an assembly that the project does not reference. The compiler then reports the
    /// missing reference on the generated member that needs the type; no other type takes its place.
    /// </summary>
    [Theory]
    [InlineData("", "ActorType = typeof(Staff.Who)")]
    [InlineData("[assembly: EntityDefaults(ActorType = typeof(Staff.Who))]", "")]
    public void A_type_of_the_base_Entity_in_an_assembly_that_is_not_referenced_is_reported_only_where_it_is_needed(string libraryDefaults, string animal)
    {
        var staff = GeneratorHarness.EmitLibrary("#pragma warning disable CS1591\nnamespace Staff { public class Who; }", "Staff");
        var library = GeneratorHarness.EmitLibrary($"#pragma warning disable CS1591\nusing DreamBig.Entities;\n{libraryDefaults}\n[Entity({animal})] public partial class Animal;", "Library", staff);

        var (missing, missingDiagnostics) = RunDog("UseSoftDelete = true");
        Assert.Empty(missingDiagnostics);
        Assert.All(GeneratorHarness.Problems(missing), problem =>
        {
            Assert.Equal("CS0400", problem.Id);
            Assert.Contains("'Staff'", problem.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        });
        Assert.NotEmpty(GeneratorHarness.Problems(missing));

        var (complete, completeDiagnostics) = RunDog("UseSoftDelete = true", staff);
        Assert.Empty(completeDiagnostics);
        Assert.Empty(GeneratorHarness.Problems(complete));
        Assert.Equal("Who?", ShortName(PublicProperties(complete.GetTypeByMetadataName("Dog")!).Single(property => property.Name == "DeletedBy").Type));

        foreach (var dog in new[] { "", "UseConcurrencyToken = true" })
        {
            var (output, diagnostics) = RunDog(dog);
            Assert.Empty(diagnostics);
            Assert.Empty(GeneratorHarness.Problems(output));
        }

        var (_, conflict) = RunDog("ActorType = typeof(string)");
        Assert.Contains("already has 'Staff.Who?'", Assert.Single(conflict).GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);

        (Compilation Output, IEnumerable<Diagnostic> Diagnostics) RunDog(string dog, params byte[][] references)
        {
            var compilation = GeneratorHarness.Compile($"#pragma warning disable CS1591\n[DreamBig.Entities.Entity({dog})] public partial class Dog : Animal;")
                .AddReferences(references.Append(library).Select(reference => MetadataReference.CreateFromImage(reference)));
            var (output, diagnostics, _) = GeneratorHarness.Run(compilation);
            return (output, diagnostics);
        }
    }

    /// <summary>
    /// The compiler does not report a missing type of a member inherited from a referenced assembly, so the generator
    /// judges the member as it does when the type is there: it is not that of the generated member.
    /// </summary>
    [Theory]
    [InlineData("public Staff.Who? DeletedBy { get; set; }", "UseSoftDelete = true", "IDeletionActorStamped")]
    [InlineData("public Staff.Who? DeletedBy;", "UseSoftDelete = true", "IDeletionActorStamped")]
    [InlineData("public System.Collections.Generic.List<Staff.Who>? DeletedBy { get; set; }", "UseSoftDelete = true", "IDeletionActorStamped")]
    [InlineData("public Staff.Who? CreatedBy { get; set; }", "", "IActorStamped")]
    [InlineData("public Staff.Who? Id { get; set; }", "", "IHasId")]
    [InlineData("public Staff.Who? Id { get; set; }", "UseIdEquality = true", "IHasId")]
    public void An_inherited_member_whose_type_is_in_an_assembly_that_is_not_referenced_is_reported(string member, string settings, string lostInterface)
    {
        var staff = MetadataReference.CreateFromImage(GeneratorHarness.EmitLibrary(StaffSource, "Staff"));
        var source = $"#pragma warning disable CS1591\n[DreamBig.Entities.Entity({settings})] public partial class Dog : ThatBase;";

        foreach (var reference in GeneratorHarness.LibraryReferences($"#pragma warning disable CS1591\npublic class ThatBase {{ {member} }}", staff))
        {
            foreach (var references in new[] { new[] { reference }, [reference, staff] })
            {
                var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source).AddReferences(references));

                var diagnostic = Assert.Single(diagnostics);
                AssertReportedOnDog(diagnostic, source);
                Assert.Contains("Who", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
                Assert.Empty(GeneratorHarness.Problems(output));
                Assert.DoesNotContain(output.GetTypeByMetadataName("Dog")!.AllInterfaces, candidate => candidate.Name == lostInterface);
            }
        }
    }

    /// <summary>
    /// A library's member can get its missing type from a base class the project writes, where the compiler reports it.
    /// </summary>
    [Theory]
    [InlineData("IdType = typeof(Missing)", "ThatBase<Missing>")]
    [InlineData("", "ThatBase<Missing>")]
    [InlineData("UseSoftDelete = true, ActorType = typeof(Missing)", "ThatActorBase<Missing>")]
    [InlineData("UseSoftDelete = true", "ThatActorBase<Missing>")]
    [InlineData("", "ThatBase<System.Collections.Generic.List<Missing>>")]
    [InlineData("", "ThatOuter<Missing>.Base")]
    [InlineData("", "Plain")]
    [InlineData("", "Plain<Missing>")]
    public void An_inherited_member_whose_missing_type_is_written_in_the_project_is_reported_only_by_the_compiler(string settings, string baseClass)
    {
        const string Library = """
            #pragma warning disable CS1591
            public class ThatBase<T> { public T? Id { get; set; } }
            public class ThatActorBase<T> { public T? DeletedBy { get; set; } }
            public class ThatOuter<T> { public class Base { public T? Id { get; set; } } }
            """;
        var plain = baseClass switch
        {
            "Plain" => "public class Plain : ThatBase<Missing>;",
            "Plain<Missing>" => "public class Plain<T> : ThatBase<T>;",
            _ => "",
        };
        var source = $"#pragma warning disable CS1591\n{plain}\n[DreamBig.Entities.Entity({settings})] public partial class Dog : {baseClass};";

        foreach (var reference in GeneratorHarness.LibraryReferences(Library))
        {
            var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source).AddReferences(reference));

            Assert.Empty(diagnostics);
            Assert.Equal(["CS0246"], GeneratorHarness.Problems(output).Select(problem => problem.Id).Distinct());
        }
    }

    /// <summary>
    /// A missing type that a library wrote in the base class of its own class is a missing reference, not a mistake in the
    /// project. The compiler asks for the reference, but adding it does not make the types match.
    /// </summary>
    [Fact]
    public void An_inherited_member_whose_missing_type_is_written_in_a_library_is_reported()
    {
        var staff = MetadataReference.CreateFromImage(GeneratorHarness.EmitLibrary(StaffSource, "Staff"));
        const string Library = "#pragma warning disable CS1591\npublic class ThatBase<T> { public T? Id { get; set; } } public class Mid : ThatBase<Staff.Who>;";
        const string Source = "#pragma warning disable CS1591\n[DreamBig.Entities.Entity] public partial class Dog : Mid;";

        foreach (var reference in GeneratorHarness.LibraryReferences(Library, staff))
        {
            var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(Source).AddReferences(reference));

            var diagnostic = Assert.Single(diagnostics);
            AssertReportedOnDog(diagnostic, Source);
            Assert.Contains("Who", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
            Assert.Equal("CS0012", Assert.Single(GeneratorHarness.Problems(output)).Id);
        }
    }

    /// <summary>
    /// When the setting for the generated member's type names the same missing type, the two do not differ. The compiler
    /// reports the setting.
    /// </summary>
    [Theory]
    [InlineData("Staff.Who? DeletedBy", "[Entity(UseSoftDelete = true, ActorType = typeof(Staff.Who))] public partial class Dog : ThatBase;")]
    [InlineData("Staff.Who? DeletedBy", "[Entity(UseSoftDelete = true, ActorType = typeof(Who))] public partial class Dog : ThatBase;", "using Staff;")]
    [InlineData("Loner? DeletedBy", "[Entity(UseSoftDelete = true, ActorType = typeof(Loner))] public partial class Dog : ThatBase;")]
    [InlineData("System.Collections.Generic.List<Staff.Who>? DeletedBy", "[Entity(UseSoftDelete = true, ActorType = typeof(System.Collections.Generic.List<Staff.Who>))] public partial class Dog : ThatBase;")]
    [InlineData("Staff.Who[]? DeletedBy", "[Entity(UseSoftDelete = true, ActorType = typeof(Who[]))] public partial class Dog : ThatBase;", "using Staff;")]
    [InlineData("System.Collections.Generic.List<Staff.Who>.Enumerator DeletedBy", "[Entity(UseSoftDelete = true, ActorType = typeof(System.Collections.Generic.List<Staff.Who>.Enumerator))] public partial class Dog : ThatBase;")]
    [InlineData("Staff.Box<Staff.Who>? DeletedBy", "[Entity(UseSoftDelete = true, ActorType = typeof(Box<Who>))] public partial class Dog : ThatBase;", "using Staff;")]
    [InlineData("Staff.Box<int>.Inner? DeletedBy", "[Entity(UseSoftDelete = true, ActorType = typeof(Staff.Box<int>.Inner))] public partial class Dog : ThatBase;")]
    [InlineData("Staff.Who? CreatedBy", "[Entity(ActorType = typeof(Staff.Who))] public partial class Dog : ThatBase;")]
    [InlineData("Staff.Who? Id", "[Entity(IdType = typeof(Staff.Who))] public partial class Dog : ThatBase;")]
    [InlineData("Staff.Who? UpdatedAt", "[Entity(TimestampType = typeof(Staff.Who))] public partial class Dog : ThatBase;")]
    [InlineData("Staff.Who? DeletedAt", "[Entity(UseSoftDelete = true, TimestampType = typeof(Staff.Who))] public partial class Dog : ThatBase;")]
    [InlineData("Staff.Who? RowVersion", "[Entity(UseConcurrencyToken = true, ConcurrencyTokenType = typeof(Staff.Who))] public partial class Dog : ThatBase;")]
    [InlineData("Staff.Who? DeletedBy", "[Entity(UseSoftDelete = true)] public partial class Dog : ThatBase;", "[assembly: EntityDefaults(ActorType = typeof(Staff.Who))]")]
    [InlineData("Staff.Who? DeletedBy", "[Entity(UseSoftDelete = true, ActorType = typeof(Staff.Who))] public partial class Dog : ThatBase;", "[assembly: EntityDefaults(ActorType = typeof(int))]")]
    [InlineData("Staff.Who? DeletedBy", "[Entity(ActorType = typeof(Staff.Who))] public partial class Animal : ThatBase; [Entity(UseSoftDelete = true)] public partial class Dog : Animal;")]
    [InlineData("Staff.Who? DeletedAt", "[Entity] public partial class Animal : ThatBase; [Entity(UseSoftDelete = true)] public partial class Dog : Animal;", "[assembly: EntityDefaults(TimestampType = typeof(Staff.Who))]")]
    public void An_inherited_member_of_a_missing_type_is_reported_only_by_the_compiler_when_the_setting_for_it_has_one_too(string member, string entities, string top = "")
    {
        foreach (var (_, output, diagnostics) in RunWithUnreferencedStaff(member, entities, top))
        {
            Assert.Empty(diagnostics);
            Assert.Equal(["CS0246"], GeneratorHarness.Problems(output).Select(problem => problem.Id).Distinct());
        }
    }

    /// <summary>
    /// A type that another generator emits is missing to this one, but the compiler finds it and reports nothing, so the
    /// error on the inherited member is the only one from the generator. The analyzer also reports the setting.
    /// </summary>
    [Theory]
    [InlineData("Staff.Who? DeletedBy", "[Entity(UseSoftDelete = true, ActorType = typeof(Gen))] public partial class Dog : ThatBase;")]
    [InlineData("Staff.Who? DeletedBy", "[Entity(UseSoftDelete = true)] public partial class Dog : ThatBase;", "[assembly: EntityDefaults(ActorType = typeof(Gen))]")]
    [InlineData("Staff.Who? DeletedBy", "[Entity(ActorType = typeof(Gen))] public partial class Animal : ThatBase; [Entity(UseSoftDelete = true)] public partial class Dog : Animal;")]
    [InlineData("System.Collections.Generic.List<Staff.Who>? DeletedBy", "[Entity(UseSoftDelete = true, ActorType = typeof(System.Collections.Generic.List<Gen>))] public partial class Dog : ThatBase;")]
    [InlineData("Staff.Who? DeletedBy", "[Entity(UseSoftDelete = true, ActorType = typeof(Who<int>))] public partial class Dog : ThatBase;")]
    [InlineData("Staff.Who? Id", "[Entity(IdType = typeof(Gen))] public partial class Dog : ThatBase;")]
    public void An_inherited_member_of_a_missing_type_is_reported_when_another_generator_emits_the_type_of_the_setting(string member, string entities, string top = "")
    {
        var generated = CSharpSyntaxTree.ParseText(
            "#pragma warning disable CS1591\npublic class Gen; public class Who<T>;",
            GeneratorHarness.ConsumerParseOptions,
            cancellationToken: TestContext.Current.CancellationToken);

        foreach (var (source, output, diagnostics) in RunWithUnreferencedStaff(member, entities, top))
        {
            AssertReportedOnDog(Assert.Single(diagnostics), source);
            Assert.Empty(GeneratorHarness.Problems(output.AddSyntaxTrees(generated)));
        }
    }

    /// <summary>A setting that cannot be used for another reason than a missing type does not hide the error on the inherited member.</summary>
    [Theory]
    [InlineData("Staff.Who? DeletedBy", "[Entity(UseSoftDelete = true, ActorType = 5)] public partial class Dog : ThatBase;")]
    [InlineData("Staff.Who? DeletedAt", "[Entity(TimestampType = typeof(int))] public partial class Animal : ThatBase; [Entity(UseSoftDelete = true)] public partial class Dog : Animal;")]
    public void An_inherited_member_of_a_missing_type_is_reported_when_the_setting_for_it_has_another_error(string member, string entities)
    {
        foreach (var (source, _, diagnostics) in RunWithUnreferencedStaff(member, entities, top: ""))
        {
            AssertReportedOnDog(Assert.Single(diagnostics, diagnostic => diagnostic.Id == "DBENT009"), source);
        }
    }

    /// <summary>
    /// A missing type in a setting that does not decide the type of the generated member changes nothing: the error on
    /// the inherited member stays, next to the compiler's on the setting.
    /// </summary>
    [Theory]
    [InlineData("Staff.Who? DeletedBy", "int?", "[Entity(UseSoftDelete = true, ActorType = typeof(int))] public partial class Dog : ThatBase;", "[assembly: EntityDefaults(ActorType = typeof(Staff.Who))]")]
    [InlineData("Staff.Who? DeletedBy", "string?", "[Entity(UseSoftDelete = true, IdType = typeof(Staff.Who))] public partial class Dog : ThatBase;")]
    [InlineData("Staff.Who? IsDeleted", "bool", "[Entity(UseSoftDelete = true, TimestampType = typeof(Staff.Who))] public partial class Dog : ThatBase;")]
    [InlineData("Staff.Who? DeletedBy", "int?", "[Entity(ActorType = typeof(int))] public partial class Animal : ThatBase; [Entity(UseSoftDelete = true, ActorType = typeof(Staff.Who))] public partial class Dog : Animal;")]
    public void An_inherited_member_of_a_missing_type_is_reported_when_another_setting_has_one(string member, string generatedType, string entities, string top = "")
    {
        foreach (var (source, output, diagnostics) in RunWithUnreferencedStaff(member, entities, top))
        {
            var diagnostic = Assert.Single(diagnostics);
            AssertReportedOnDog(diagnostic, source);
            Assert.Contains($"has type '{generatedType}'", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
            Assert.Equal(["CS0246"], GeneratorHarness.Problems(output).Select(problem => problem.Id).Distinct());
        }
    }

    /// <summary>
    /// When the missing type is also that of the generated member, the inherited member takes its place, and the compiler
    /// reports the missing reference in the generated code.
    /// </summary>
    [Fact]
    public void An_inherited_member_of_the_ActorType_that_is_not_referenced_is_reported_by_the_compiler()
    {
        var staff = GeneratorHarness.EmitLibrary("#pragma warning disable CS1591\nnamespace Staff { public class Who; }", "Staff");
        var library = GeneratorHarness.EmitLibrary(
            "#pragma warning disable CS1591\n[DreamBig.Entities.Entity(ActorType = typeof(Staff.Who))] public partial class Animal { public Staff.Who? DeletedBy { get; set; } }",
            "Library",
            staff);
        var compilation = GeneratorHarness.Compile("#pragma warning disable CS1591\n[DreamBig.Entities.Entity(UseSoftDelete = true)] public partial class Dog : Animal;")
            .AddReferences(MetadataReference.CreateFromImage(library));

        var (missing, missingDiagnostics, _) = GeneratorHarness.Run(compilation);
        Assert.Empty(missingDiagnostics);
        var problems = GeneratorHarness.Problems(missing).OrderBy(problem => problem.Id, StringComparer.Ordinal).ToList();

        // The missing reference, and the interface member that therefore does not match.
        Assert.Equal(["CS0400", "CS0738"], problems.Select(problem => problem.Id));
        Assert.Contains("'Staff'", problems[0].GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Contains("Staff.Who", problems[1].GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);

        var (complete, completeDiagnostics, _) = GeneratorHarness.Run(compilation.AddReferences(MetadataReference.CreateFromImage(staff)));
        Assert.Empty(completeDiagnostics);
        Assert.Empty(GeneratorHarness.Problems(complete));
        Assert.Contains(complete.GetTypeByMetadataName("Dog")!.AllInterfaces, candidate => candidate.Name == "IDeletionActorStamped");
    }

    /// <summary>
    /// A type of the project with the same name must not take the place of a missing one in the global namespace, also
    /// when the missing type is only a part of the setting's type.
    /// </summary>
    [Theory]
    [InlineData("G", "global::G?")]
    [InlineData("G[]", "global::G[]?")]
    [InlineData("V?", "global::V?")]
    [InlineData("G.Nested", "global::G.Nested?")]
    [InlineData("Generic<G>", "global::Generic<global::G>?")]
    [InlineData("(G, int[])", "(global::G, int[])?")]
    [InlineData("System.Collections.Generic.Dictionary<string, Staff.Who>", "global::System.Collections.Generic.Dictionary<string, global::Staff.Who>?")]
    [InlineData("System.Collections.Generic.List<G>.Enumerator", "global::System.Collections.Generic.List<global::G>.Enumerator?")]
    public void A_missing_type_of_the_base_Entity_is_never_taken_from_the_project(string actorType, string expected)
    {
        const string Types = "public class G { public class Nested; } public struct V; public class Generic<T>;";
        var staff = GeneratorHarness.EmitLibrary($"#pragma warning disable CS1591\n{Types} namespace Staff {{ public class Who; }}", "Staff");
        var library = GeneratorHarness.EmitLibrary($"#pragma warning disable CS1591\n[DreamBig.Entities.Entity(ActorType = typeof({actorType}))] public partial class Animal;", "Library", staff);
        var source = $"#pragma warning disable CS1591\nnamespace App {{ {Types} namespace Staff {{ public class Who; }} [DreamBig.Entities.Entity(UseSoftDelete = true)] public partial class Dog : Animal; }}";
        var compilation = GeneratorHarness.Compile(source).AddReferences(MetadataReference.CreateFromImage(library));

        var (missing, missingDiagnostics, _) = GeneratorHarness.Run(compilation);
        Assert.Empty(missingDiagnostics);
        Assert.Contains($" {expected} DeletedBy ", missing.SyntaxTrees.Last().ToString(), StringComparison.Ordinal);
        var problems = GeneratorHarness.Problems(missing).ToList();
        Assert.NotEmpty(problems);
        Assert.All(problems, problem => Assert.Equal("CS0400", problem.Id));

        var (complete, completeDiagnostics, _) = GeneratorHarness.Run(compilation.AddReferences(MetadataReference.CreateFromImage(staff)));
        Assert.Empty(completeDiagnostics);
        Assert.Empty(GeneratorHarness.Problems(complete));
    }

    /// <summary>
    /// A setting of the base Entity that is itself an error counts as not set and gives nothing to conflict with. The
    /// base Entity is not generated, but the derived one gets the Member groups it adds.
    /// </summary>
    [Theory]
    [InlineData("", "TimestampType = typeof(int)", "TimestampType = typeof(System.DateTime)", "DBENT005 TimestampType = typeof(int)")]
    [InlineData("", "TimestampType = typeof(string)", "", "DBENT005 TimestampType = typeof(string)")]
    [InlineData("TimestampType = typeof(string)", "", "TimestampType = typeof(System.DateTime)", "DBENT005 TimestampType = typeof(string)")]
    [InlineData("IdName = \"{x}\"", "", "IdName = \"Key\"", "DBENT006 IdName = \"{x}\"")]
    public void Only_the_invalid_setting_of_a_base_Entity_is_reported(string defaults, string animal, string dog, string expected)
    {
        var dogSettings = string.Join(", ", new[] { dog, "UseSoftDelete = true" }.Where(setting => setting.Length > 0));
        var source = $"#pragma warning disable CS1591\nusing DreamBig.Entities;\n[assembly: EntityDefaults({defaults})]\n[Entity({animal})] public partial class Animal;\n[Entity({dogSettings})] public partial class Dog : Animal;";

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Equal([expected], Reported(diagnostics, source));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Empty(PublicPropertyNames(output.GetTypeByMetadataName("Animal")!));
        Assert.Equal(
            ["bool IsDeleted", "DateTimeOffset? DeletedAt", "string? DeletedBy"],
            PublicProperties(output.GetTypeByMetadataName("Dog")!).Select(property => $"{ShortName(property.Type)} {property.Name}"));
    }

    /// <summary>A type that does not exist is the compiler's to report; what the base Entity would have is not known.</summary>
    [Theory]
    [InlineData("", "IdType = typeof(Missing)", "IdType = typeof(long)")]
    [InlineData("", "IdType = typeof(System.Collections.Generic.List<Missing>)", "IdType = typeof(long)")]
    [InlineData("", "TimestampType = typeof(Missing)", "TimestampType = typeof(System.DateTime)")]
    [InlineData("", "ActorType = typeof(Missing)", "ActorType = typeof(long)")]
    [InlineData("", "UseConcurrencyToken = true, ConcurrencyTokenType = typeof(Missing)", "ConcurrencyTokenType = typeof(long)")]
    [InlineData("IdType = typeof(Missing)", "", "IdType = typeof(long)")]
    [InlineData("IdType = typeof(long)", "IdType = typeof(Missing)", "IdType = typeof(int)")]
    public void A_setting_of_a_base_Entity_with_a_missing_type_is_no_conflict(string defaults, string animal, string dog)
    {
        var source = $"#pragma warning disable CS1591\nusing DreamBig.Entities;\n[assembly: EntityDefaults({defaults})]\n[Entity({animal})] public partial class Animal;\n[Entity({dog})] public partial class Dog : Animal;";

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        Assert.Equal("CS0246", Assert.Single(GeneratorHarness.Problems(output)).Id);
        Assert.Empty(PublicPropertyNames(output.GetTypeByMetadataName("Dog")!));
    }

    /// <summary>The base Entity sets the type itself, so a missing type on the Entity defaults does not excuse the conflict.</summary>
    [Fact]
    public void A_missing_type_on_the_Entity_defaults_does_not_hide_a_conflict_with_the_base_Entity()
    {
        const string Source = "#pragma warning disable CS1591\nusing DreamBig.Entities;\n[assembly: EntityDefaults(IdType = typeof(Missing))]\n[Entity(IdType = typeof(int))] public partial class Animal;\n[Entity(IdType = typeof(long))] public partial class Dog : Animal;";

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Equal(["DBENT010 IdType = typeof(long)"], Reported(diagnostics, Source));
        Assert.Equal("CS0246", Assert.Single(GeneratorHarness.Problems(output)).Id);
    }

    [Fact]
    public void An_edit_to_the_base_Entity_in_another_file_regenerates_the_derived_Entity()
    {
        const string Dog = "#pragma warning disable CS1591\n[DreamBig.Entities.Entity] public partial class Dog : Animal;";
        const string Animal = "#pragma warning disable CS1591\n[DreamBig.Entities.Entity] public partial class Animal;";
        var compilation = GeneratorHarness.Compile(Animal, Dog);
        var driver = GeneratorHarness.Driver().RunGenerators(compilation, TestContext.Current.CancellationToken);

        var edited = GeneratorHarness.Compile(Animal.Replace(".Entity]", ".Entity(UseActor = false)]", StringComparison.Ordinal));
        driver.RunGeneratorsAndUpdateCompilation(compilation.ReplaceSyntaxTree(compilation.SyntaxTrees[0], edited.SyntaxTrees[0]), out var output, out var diagnostics, TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["CreatedBy", "UpdatedBy"], PublicPropertyNames(output.GetTypeByMetadataName("Dog")!));
    }

    /// <summary>Both Entities of a hierarchy stay cached, also when the derived one has something to report.</summary>
    [Theory]
    [InlineData("UseSoftDelete = true")]
    [InlineData("UseId = false, IdType = typeof(long)")]
    public void An_unrelated_edit_leaves_an_Entity_hierarchy_cached(string dog)
    {
        var source = $"[DreamBig.Entities.Entity(IdName = \"Key\")] public partial class Animal {{ public bool IsDeleted {{ get; set; }} }}\n[DreamBig.Entities.Entity({dog})] public partial class Dog : Animal;";
        var compilation = GeneratorHarness.Compile(source);
        var driver = GeneratorHarness.Driver().RunGenerators(compilation, TestContext.Current.CancellationToken);

        var tree = compilation.SyntaxTrees.Single();
        var edited = CSharpSyntaxTree.ParseText(source + "\n\ninternal sealed class Unrelated;\n", GeneratorHarness.ConsumerParseOptions, tree.FilePath, cancellationToken: TestContext.Current.CancellationToken);
        driver = driver.RunGenerators(compilation.ReplaceSyntaxTree(tree, edited), TestContext.Current.CancellationToken);

        var steps = driver.GetRunResult().Results.Single().TrackedSteps;
        var outputs = steps[EntitiesGenerator.EntitiesStep].Concat(steps[EntitiesGenerator.EntityPartsStep]).SelectMany(step => step.Outputs).ToList();
        Assert.Equal(4, outputs.Count);
        Assert.All(outputs, output => Assert.Contains(output.Reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged }));
    }

    /// <summary>
    /// Every problem the Consumer has to fix is reported at once, except that a struct or static class is not an
    /// Entity at all. The last three cases are also compiler errors, and still must not make the generator throw (CS8785).
    /// </summary>
    [Theory]
    [InlineData("[global::DreamBig.Entities.Entity] file class Target { }", "DBENT001 Target", "DBENT004 Target")]
    [InlineData("file class Outer { [global::DreamBig.Entities.Entity] public class Target { } }", "DBENT001 Outer", "DBENT001 Target", "DBENT004 Outer")]
    [InlineData("[global::DreamBig.Entities.Entity] file partial struct Target { }", "DBENT002 Target")]
    [InlineData("[global::DreamBig.Entities.Entity(TimestampType = typeof(int))] public partial struct Target { }", "DBENT002 Target")]
    [InlineData("[global::DreamBig.Entities.Entity(UseTimestamps = false, TimestampType = typeof(int))] file class Target { }", "DBENT001 Target", "DBENT004 Target", "DBENT005 TimestampType = typeof(int)")]
    [InlineData("[global::DreamBig.Entities.Entity(UseId = false, IdName = \"\", UpdatedByName = \"{x}\", TimestampType = typeof(int))] public class Target { }", "DBENT001 Target", "DBENT005 TimestampType = typeof(int)", "DBENT006 IdName = \"\"", "DBENT006 UpdatedByName = \"{x}\"")]
    [InlineData("[global::DreamBig.Entities.Entity(IsDeletedName = \"\", DeletedAtName = \"a b\", DeletedByName = \"{x}\")] public partial class Target { }", "DBENT006 DeletedAtName = \"a b\"", "DBENT006 DeletedByName = \"{x}\"", "DBENT006 IsDeletedName = \"\"")]
    [InlineData("[global::DreamBig.Entities.Entity(ConcurrencyTokenName = \"{x}\")] public partial class Target { }", "DBENT006 ConcurrencyTokenName = \"{x}\"")]
    [InlineData("[global::DreamBig.Entities.Entity(IdName = \"\")] public partial struct Target { }", "DBENT002 Target")]
    [InlineData("file partial class Outer { [global::DreamBig.Entities.Entity] public partial struct Target { } }", "DBENT002 Target")]
    [InlineData("[global::DreamBig.Entities.Entity(TimestampType = typeof(int))] file static class Target { }", "DBENT002 Target")]
    [InlineData("public partial class Outer { [global::DreamBig.Entities.Entity] file partial class Target { } }", "DBENT004 Target")]
    [InlineData("[global::DreamBig.Entities.Entity] partial class Target { } file partial class Target { }", "DBENT004 Target")]
    [InlineData("partial class Outer { [global::DreamBig.Entities.Entity] public partial class Target { } } file partial class Outer { }", "DBENT004 Outer")]
    public void An_Entity_reports_every_problem_to_fix_at_once(string declaration, params string[] expected)
    {
        var (_, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(declaration));

        Assert.Equal(expected, Reported(diagnostics, declaration));
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    [Fact]
    public void A_file_local_Entity_in_a_project_below_CSharp_8_reports_DBENT003_and_DBENT004()
    {
        const string Source = "[global::DreamBig.Entities.Entity] file partial class Target { }";

        var options = GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(LanguageVersion.CSharp7_3);
        var (_, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(options, Source));

        Assert.Equal(["DBENT003 Target", "DBENT004 Target"], Reported(diagnostics, Source));
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    [Fact]
    public void An_init_only_Entity_in_a_project_below_CSharp_8_reports_DBENT003_and_DBENT007()
    {
        const string Source = "[DreamBig.Entities.Entity(SetterAccess = DreamBig.Entities.SetterAccess.Init)] public partial class Target { }";

        var options = GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(LanguageVersion.CSharp7_3);
        var (_, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(options, Source));

        Assert.Equal(["DBENT003 Target", "DBENT007 SetterAccess = DreamBig.Entities.SetterAccess.Init"], Reported(diagnostics, Source));
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    [Fact]
    public void A_default_Entity_compiles_and_runs_in_a_CSharp_8_project()
    {
        const string Source = """
            namespace Consumer
            {
                /// <summary>An Entity in a project on the C# 8 floor.</summary>
                [global::DreamBig.Entities.Entity]
                public partial class Target { }
            }
            """ + Probe;

        var options = GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(LanguageVersion.CSharp8);
        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(options, Source.Replace("new Target()", "new Consumer.Target()", StringComparison.Ordinal)));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Single(driver.GetRunResult().GeneratedTrees);
        Assert.Equal(Expected, GeneratorHarness.Invoke(output, "Probe", "Run"));
    }

    [Theory]
    [InlineData("[global::DreamBig.Entities.Entity] public partial class Target { }")]
    [InlineData("public static partial class Outer { [global::DreamBig.Entities.Entity] public partial class Target<T> { } }")]
    [InlineData("[global::DreamBig.Entities.Entity] public class Target { }")]
    [InlineData("[global::DreamBig.Entities.Entity(UseActor = false, IdType = typeof(System.Collections.Generic.List<string?>), TimestampType = typeof(System.DateTime))] public partial class Target { }")]
    [InlineData("[global::DreamBig.Entities.Entity(TimestampType = typeof(int))] public partial class Target { }")]
    [InlineData("[global::DreamBig.Entities.Entity(IdName = \"{Entity}Id\", UpdatedByName = \"Editor\")] public partial class Target { }")]
    [InlineData("[global::DreamBig.Entities.Entity(UseSoftDelete = true, DeletedAtName = \"{Entity}Deleted\")] public partial class Target { }")]
    [InlineData("[global::DreamBig.Entities.Entity(IdName = \"{Entity\")] public partial class Target { }")]
    [InlineData("public class Root { public System.Guid Id { get; set; } } [global::DreamBig.Entities.Entity] public partial class Target : Root { public int CreatedBy; public string? Name { get; set; } }")]
    [InlineData("[global::DreamBig.Entities.Entity(UseConcurrencyToken = true, ConcurrencyTokenType = typeof(long), ConcurrencyTokenName = \"Version\")] public partial class Target { }")]
    [InlineData("[global::DreamBig.Entities.Entity(Virtual = true, SetterAccess = DreamBig.Entities.SetterAccess.Init)] public partial class Target { }")]
    [InlineData("[global::DreamBig.Entities.Entity(UseIdEquality = true)] public partial class Target { }")]
    [InlineData("[global::DreamBig.Entities.Entity(UseIdEquality = true)] public partial class Target { public override int GetHashCode() => 1; }")]
    [InlineData("[global::DreamBig.Entities.Entity(IdType = typeof(void), ActorType = typeof(int[]))] public partial class Target { }")]
    [InlineData("internal class Secret; [global::DreamBig.Entities.Entity(IdType = typeof(Secret))] public partial class Target { }")]
    [InlineData("internal partial class Outer { private protected class Secret; [global::DreamBig.Entities.Entity(IdType = typeof(Secret))] private partial class Target { } }")]
    public void An_unrelated_edit_leaves_the_Entity_model_cached(string declaration)
    {
        var source = "namespace Consumer;\n\n" + declaration;
        var compilation = GeneratorHarness.Compile(source);
        var driver = GeneratorHarness.Driver().RunGenerators(compilation, TestContext.Current.CancellationToken);

        // Re-parse the same file with an unrelated addition: the generator re-runs its transform for this file,
        // and the model must compare equal, so nothing downstream runs again.
        var tree = compilation.SyntaxTrees.Single();
        var edited = CSharpSyntaxTree.ParseText(source + "\n\ninternal sealed class Unrelated;\n", GeneratorHarness.ConsumerParseOptions, tree.FilePath, cancellationToken: TestContext.Current.CancellationToken);
        driver = driver.RunGenerators(compilation.ReplaceSyntaxTree(tree, edited), TestContext.Current.CancellationToken);

        var steps = driver.GetRunResult().Results.Single().TrackedSteps;
        var outputs = steps[EntitiesGenerator.EntitiesStep].Concat(steps[EntitiesGenerator.EntityPartsStep]).SelectMany(step => step.Outputs).ToList();
        Assert.Equal(2, outputs.Count);
        Assert.All(outputs, output => Assert.Contains(output.Reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged }));
    }

    /// <summary>An edit that moves the Entity and its members changes their locations, but nothing the Entity gets.</summary>
    [Theory]
    [InlineData("public int Number { get; set; }", false)]
    [InlineData("public int Id { get; set; }", true)]
    public void An_edit_that_moves_an_Entity_regenerates_it_only_when_a_diagnostic_moves_too(string member, bool regenerates)
    {
        var source = "[DreamBig.Entities.Entity] public partial class Target { " + member + " }";
        var compilation = GeneratorHarness.Compile(source);
        var driver = GeneratorHarness.Driver().RunGenerators(compilation, TestContext.Current.CancellationToken);

        var tree = compilation.SyntaxTrees.Single();
        var edited = CSharpSyntaxTree.ParseText("internal sealed class Unrelated;\n\n" + source, GeneratorHarness.ConsumerParseOptions, tree.FilePath, cancellationToken: TestContext.Current.CancellationToken);
        driver = driver.RunGenerators(compilation.ReplaceSyntaxTree(tree, edited), TestContext.Current.CancellationToken);

        var outputs = driver.GetRunResult().Results.Single().TrackedSteps[EntitiesGenerator.EntityPartsStep].SelectMany(step => step.Outputs);
        Assert.Equal(regenerates ? IncrementalStepRunReason.Modified : IncrementalStepRunReason.Unchanged, Assert.Single(outputs).Reason);
    }

    /// <summary>
    /// An unrelated edit, in the Entity defaults' own file or in the Entity's, leaves the Entity defaults steps and the
    /// generated output cached.
    /// </summary>
    [Theory]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(UseActor = false, IdType = typeof(System.Collections.Generic.List<string?>))]", 0)]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(UseActor = false, IdType = typeof(System.Collections.Generic.List<string?>))]", 1)]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(TimestampType = typeof(int))]", 0)]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(TimestampType = typeof(int))]", 1)]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(IdName = \"{Entity}Id\", UpdatedByName = \"Editor\")]", 0)]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(UseSoftDelete = true, DeletedAtName = \"{Entity}Deleted\")]", 0)]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(IdName = \"{Entity\")]", 0)]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(UseConcurrencyToken = true, ConcurrencyTokenType = typeof(long), ConcurrencyTokenName = \"Version\")]", 0)]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(Virtual = true, SetterAccess = DreamBig.Entities.SetterAccess.Init)]", 0)]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(UseIdEquality = true)]", 0)]
    [InlineData("internal sealed class NoDefaults;", 0)]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(IdType = typeof(void))]", 0)]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(IdType = typeof(Secret))] internal class Secret;", 0)]
    public void An_unrelated_edit_leaves_the_Entity_defaults_cached(string defaults, int editedFile)
    {
        var compilation = GeneratorHarness.Compile(defaults, "[DreamBig.Entities.Entity] public partial class Target;");
        var driver = GeneratorHarness.Driver().RunGenerators(compilation, TestContext.Current.CancellationToken);

        var tree = compilation.SyntaxTrees[editedFile];
        var edited = CSharpSyntaxTree.ParseText(tree + "\n\ninternal sealed class Unrelated;\n", GeneratorHarness.ConsumerParseOptions, tree.FilePath, cancellationToken: TestContext.Current.CancellationToken);
        driver = driver.RunGenerators(compilation.ReplaceSyntaxTree(tree, edited), TestContext.Current.CancellationToken);

        var result = driver.GetRunResult().Results.Single();
        Assert.Equal(defaults.Contains("EntityDefaults", StringComparison.Ordinal), result.TrackedSteps.ContainsKey(EntitiesGenerator.EntityDefaultsDeclarationsStep));
        var outputs = result.TrackedSteps
            .Where(step => step.Key is EntitiesGenerator.EntityDefaultsDeclarationsStep or EntitiesGenerator.EntityDefaultsStep)
            .Concat(result.TrackedOutputSteps)
            .SelectMany(step => step.Value)
            .SelectMany(step => step.Outputs)
            .ToList();
        Assert.Contains(EntitiesGenerator.EntityDefaultsStep, result.TrackedSteps.Keys);
        Assert.NotEmpty(result.TrackedOutputSteps);
        Assert.All(outputs, output => Assert.Contains(output.Reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged }));
    }

    [Fact]
    public void An_edit_to_the_Entity_defaults_regenerates_the_Entities()
    {
        const string Entity = "/// <summary>An Entity.</summary>\n[DreamBig.Entities.Entity] public partial class Target { }";
        var compilation = GeneratorHarness.Compile("[assembly: DreamBig.Entities.EntityDefaults(UseActor = false)]", Entity);
        var driver = GeneratorHarness.Driver().RunGenerators(compilation, TestContext.Current.CancellationToken);

        var edited = GeneratorHarness.Compile("[assembly: DreamBig.Entities.EntityDefaults(UseId = false)]", Entity);
        driver.RunGeneratorsAndUpdateCompilation(compilation.ReplaceSyntaxTree(compilation.SyntaxTrees[0], edited.SyntaxTrees[0]), out var output, out var diagnostics, TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["CreatedAt", "UpdatedAt", "CreatedBy", "UpdatedBy"], EntityInterfaces(output, "Target"));
    }

    /// <summary>
    /// Compares saved and unsaved Entities in every way the equality offers. <c>Proxy</c> stands in for the subclass an
    /// ORM makes for lazy loading.
    /// </summary>
    private const string EqualityProbe = """

        internal sealed class Proxy : Target { }

        internal static class Probe
        {
            private static T With<T>(T entity, ID id) where T : Target
            {
                ((DreamBig.Entities.IHasId<ID>)entity).Id = id;
                return entity;
            }

            private static string Compare(Target left, Target right) =>
                $"{left.Equals(right)} {left.Equals((object)right)} {((System.IEquatable<Target>)left).Equals(right)} {left == right} {!(left != right)} {right.Equals(left)}";

            public static string Run()
            {
                var saved = With(new Target(), ONE);
                var unsaved = new Target();
                var same = unsaved;
                Target? nothing = null;
                var set = new System.Collections.Generic.HashSet<Target> { saved, unsaved };
                return $"same Id: {Compare(saved, With(new Target(), ONE))} {saved.GetHashCode() == With(new Target(), ONE).GetHashCode()}"
                    + $"\nother Id: {Compare(saved, With(new Target(), TWO))}"
                    + $"\nboth unsaved: {Compare(unsaved, new Target())}"
                    + $"\none unsaved: {Compare(saved, unsaved)}"
                    + $"\nitself: {Compare(unsaved, same)} {unsaved.GetHashCode() == same.GetHashCode()}"
                    + $"\nproxy: {Compare(saved, With(new Proxy(), ONE))} {saved.GetHashCode() == With(new Proxy(), ONE).GetHashCode()}"
                    + $"\nnull: {saved.Equals(nothing)} {saved!.Equals((object?)null)} {saved!.Equals("text")} {saved == nothing} {nothing == saved} {nothing == null}"
                    + $"\nset: {set.Contains(With(new Target(), ONE))} {set.Contains(unsaved)} {set.Contains(new Target())}";
            }
        }
        """;

    private const string ExpectedEquality =
        "same Id: True True True True True True True\n"
        + "other Id: False False False False False False\n"
        + "both unsaved: False False False False False False\n"
        + "one unsaved: False False False False False False\n"
        + "itself: True True True True True True True\n"
        + "proxy: True True True True True True True\n"
        + "null: False False False False False True\n"
        + "set: True True False";

    [Theory]
    [InlineData("", "", "", "System.Guid", "new System.Guid(1, 2, 3, new byte[8])", "new System.Guid(2, 2, 3, new byte[8])")]
    [InlineData("", ", IdType = typeof(long)", "", "long", "1", "2")]
    [InlineData("", ", IdType = typeof(int?)", "", "int?", "0", "2")]
    [InlineData("", ", IdType = typeof(string)", "", "string?", "new string('a', 3)", "\"b\"")]
    [InlineData("", ", IdName = \"{Entity}Id\", SetterAccess = DreamBig.Entities.SetterAccess.Init", "", "System.Guid", "new System.Guid(1, 2, 3, new byte[8])", "new System.Guid(2, 2, 3, new byte[8])")]
    [InlineData("", ", IdType = typeof(long), Virtual = true", "", "long", "1", "2")]
    // Members of the Entity that take the place of the generated Id.
    [InlineData("#pragma warning disable DBENT008", ", IdType = typeof(long)", "[System.Obsolete(\"\", true)] public long Id { get; set; }", "long", "1", "2")]
    [InlineData("", ", IdType = typeof(long)", "private long _key; long DreamBig.Entities.IHasId<long>.Id { get => _key; set => _key = value; }", "long", "1", "2")]
    // Members that look like the generated ones but leave room for them.
    [InlineData("", ", IdType = typeof(long)", "public bool Equals(string text) => false; public static bool Equals(Target? a, Target? b) => false; public int GetHashCode(int seed) => seed; public bool Equals<T>(T value, int x) => false;", "long", "1", "2")]
    [InlineData("", ", IdType = typeof(long)", "public static bool operator ==(Target? a, int b) => false; public static bool operator !=(Target? a, int b) => true;", "long", "1", "2")]
    [InlineData("internal class Base { private bool Equals(Target? other) => false; } internal partial class Target : Base { }", ", IdType = typeof(long)", "", "long", "1", "2")]
    [InlineData("internal partial class Target : System.IEquatable<string> { bool System.IEquatable<string>.Equals(string? other) => false; }", ", IdType = typeof(long)", "", "long", "1", "2")]
    [InlineData("", ", IdType = typeof(long)", "public bool Equals<T>(Target? other) => false;", "long", "1", "2")]
    [InlineData("", ", IdType = typeof(long)", "public int GetHashCode<T>() => 1;", "long", "1", "2")]
    [InlineData("", ", IdType = typeof(long)", "public bool Equals(in Target? other) => false;", "long", "1", "2")]
    // Interfaces listed with another nullability than the generated one.
    [InlineData("internal partial class Target : System.IEquatable<Target?> { }", ", IdType = typeof(long)", "", "long", "1", "2")]
    [InlineData("internal interface ISame : System.IEquatable<Target?> { } internal partial class Target : ISame { }", ", IdType = typeof(long), Virtual = true", "", "long", "1", "2")]
    [InlineData("internal partial class Target : DreamBig.Entities.IHasId<string>, System.IEquatable<Target?> { }", ", IdType = typeof(string)", "", "string", "new string('a', 3)", "\"b\"")]
    public void Id_equality_compares_by_Id_and_unsaved_Entities_by_reference(string header, string settings, string member, string idType, string one, string two)
    {
        var source = $"{header}\n/// <summary>An Entity.</summary>\n[DreamBig.Entities.Entity(UseIdEquality = true{settings})]\ninternal partial class Target {{ {member} }}\n"
            + EqualityProbe.Replace("ID", idType, StringComparison.Ordinal).Replace("ONE", one, StringComparison.Ordinal).Replace("TWO", two, StringComparison.Ordinal);

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id != "DBENT008");
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(ExpectedEquality, GeneratorHarness.Invoke(output, "Probe", "Run"));
    }

    /// <summary>
    /// The Entity can list <c>IEquatable</c> of itself with another nullability inside its own type arguments (#34).
    /// A type argument that does not fit its constraint then is the Consumer's to fix, and is reported only there.
    /// </summary>
    [Theory]
    [InlineData("class Target<T> : IEquatable<Target<T?>> where T : class?", "Target<string>", "IEquatable<Target<string?>>")]
    [InlineData("class Target<T> : IEquatable<Target<T?>>", "Target<string>", "IEquatable<Target<string?>>")]
    [InlineData("class Target<T> : IEquatable<Target<T?>?> where T : class?", "Target<string>", "IEquatable<Target<string?>?>")]
    [InlineData("class Target<T> : ISame<Target<T?>> where T : class?", "Target<string>", "IEquatable<Target<string?>>")]
    [InlineData("class Target<T, U> : IEquatable<Target<T, U?>> where U : class?", "Target<int, string>", "IEquatable<Target<int, string?>>")]
    [InlineData("class Target<T> : IEquatable<Target<T?>> where T : class", "Target<string>", "IEquatable<Target<string>>", "CS8634")]
    [InlineData("class Target<T> : IEquatable<Target<T?>> where T : notnull", "Target<string>", "IEquatable<Target<string>>", "CS8714")]
    [InlineData("class Target<T> : IEquatable<Target<T?>> where T : class, IComparable", "Target<string>", "IEquatable<Target<string>>", "CS8631", "CS8634")]
    public void Id_equality_follows_nullability_inside_the_type_arguments_of_the_Entity(string declaration, string type, string listed, params string[] expected)
    {
        foreach (var isVirtual in new[] { "false", "true" })
        {
            var source = $$"""
                #pragma warning disable CS1591
                using System;
                using DreamBig.Entities;
                public interface ISame<T> : IEquatable<T> { }
                [Entity(UseIdEquality = true, Virtual = {{isVirtual}})] public partial {{declaration}} { }
                public static class Probe
                {
                    private static string Compare({{type}} left, {{type}}? right) =>
                        $"{(({{listed}})left).Equals(right!)} {left.Equals(right)}";

                    public static string Run()
                    {
                        var (one, two) = (new Guid(1, 2, 3, new byte[8]), new Guid(2, 2, 3, new byte[8]));
                        var saved = new {{type}} { Id = one };
                        var unsaved = new {{type}}();
                        return $"{Compare(saved, new {{type}} { Id = one })}, {Compare(saved, new {{type}} { Id = two })}, {Compare(unsaved, new {{type}}())}, {Compare(unsaved, unsaved)}, {Compare(saved, null)}";
                    }
                }
                """;

            var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

            Assert.Empty(diagnostics);
            var problems = GeneratorHarness.Problems(output);
            Assert.Equal(expected, problems.Select(problem => problem.Id).Order(StringComparer.Ordinal));
            Assert.All(problems, problem => Assert.DoesNotContain(".g.cs", problem.Location.GetLineSpan().Path, StringComparison.Ordinal));
            Assert.Equal("True True, False False, False False, True True, False False", GeneratorHarness.Invoke(output, "Probe", "Run"));
        }
    }

    /// <summary>The nullability can also differ in the type arguments of a containing type.</summary>
    [Fact]
    public void Id_equality_follows_nullability_inside_the_type_arguments_of_a_containing_type()
    {
        const string Source = """
            #pragma warning disable CS1591
            using System;
            using DreamBig.Entities;
            public partial class Outer<T> where T : Exception?
            {
                [Entity(UseIdEquality = true, IdType = typeof(int))] public partial class Target : IEquatable<Outer<T?>.Target> { }
            }
            public static class Probe
            {
                public static string Run()
                {
                    IEquatable<Outer<Exception?>.Target> saved = new Outer<Exception>.Target { Id = 1 };
                    return $"{saved.Equals(new Outer<Exception?>.Target { Id = 1 })} {saved.Equals(new Outer<Exception?>.Target { Id = 2 })} {saved.Equals(null!)}";
                }
            }
            """;

        foreach (var version in new[] { LanguageVersion.CSharp8, LanguageVersion.Latest })
        {
            // C# 8 takes T? only for a type parameter that is known to be a non-nullable reference type. The Consumer then gets CS8631 for T? itself.
            var source = version == LanguageVersion.CSharp8
                ? "#pragma warning disable CS8631\n" + Source.Replace("T : Exception?", "T : Exception", StringComparison.Ordinal)
                : Source;
            var compilation = GeneratorHarness.Compile(GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(version), source);
            foreach (var project in new[] { compilation, GeneratorHarness.OnNetStandard20(compilation) })
            {
                var (output, diagnostics, _) = GeneratorHarness.Run(project);

                Assert.Empty(diagnostics);
                Assert.Empty(GeneratorHarness.Problems(output));
                Assert.Equal("True False False", GeneratorHarness.Invoke(output, "Probe", "Run"));
            }
        }
    }

    [Theory]
    [InlineData("", "", false)]
    [InlineData("UseIdEquality = true", "", true)]
    [InlineData("", "UseIdEquality = true", true)]
    [InlineData("UseIdEquality = false", "UseIdEquality = true", false)]
    public void Id_equality_is_opt_in_on_the_Entity_or_the_Entity_defaults(string settings, string defaults, bool expected)
    {
        var target = CompileEntity(settings, defaults.Length == 0 ? "" : $"[assembly: DreamBig.Entities.EntityDefaults({defaults})]");

        Assert.Equal(expected ? EqualityMembers : [], EqualityOf(target));
        Assert.Equal(expected, target.AllInterfaces.Any(i => i.Name == "IEquatable"));
    }

    /// <summary>NHibernate refuses to make a proxy for a type with a public method that is not virtual.</summary>
    [Theory]
    [InlineData("", "public partial class Target;", false)]
    [InlineData(", Virtual = true", "public partial class Target;", true)]
    [InlineData(", Virtual = true", "public sealed partial class Target;", false)]
    public void The_typed_Equals_follows_Virtual(string settings, string declaration, bool expected)
    {
        var target = CompileEntity("UseIdEquality = true" + settings, declaration: declaration);

        Assert.Equal(expected, target.GetMembers("Equals").OfType<IMethodSymbol>().Single(method => !method.IsOverride).IsVirtual);
    }

    [Fact]
    public void Id_equality_compiles_for_a_nested_generic_Entity_whose_name_means_something_else_inside_it()
    {
        const string Source = """
            namespace @class
            {
                internal class Base { public class Target { } public class IEquatable { } public class System { } }

                internal partial class Outer<TKey>
                {
                    [DreamBig.Entities.Entity(UseIdEquality = true, IdType = typeof(int))]
                    internal partial class Target<@event> : Base { }
                }
            }

            internal static class Probe
            {
                public static string Run()
                {
                    var left = new @class.Outer<int>.Target<string> { Id = 1 };
                    return $"{left == new @class.Outer<int>.Target<string> { Id = 1 }} {left.Equals(new @class.Outer<int>.Target<int> { Id = 1 })}";
                }
            }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal("True False", GeneratorHarness.Invoke(output, "Probe", "Run"));
    }

    [Theory]
    [InlineData(LanguageVersion.CSharp8, "System.Guid")]
    [InlineData(LanguageVersion.CSharp8, "string")]
    [InlineData(LanguageVersion.CSharp8, "int?")]
    public void Id_equality_compiles_in_an_old_project(LanguageVersion version, string idType)
    {
        var source = $"[DreamBig.Entities.Entity(UseIdEquality = true, IdType = typeof({idType}))] internal partial class Target {{ }}";
        var compilation = GeneratorHarness.OnNetStandard20(GeneratorHarness.Compile(GeneratorHarness.ConsumerParseOptions.WithLanguageVersion(version), source));

        var (output, diagnostics, _) = GeneratorHarness.Run(compilation);

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(EqualityMembers, EqualityOf(output.GetTypeByMetadataName("Target")!));
    }

    [Theory]
    [InlineData("", "(UseIdEquality = true)", "")]
    [InlineData("", "(UseIdEquality = true)", "(UseIdEquality = true, UseSoftDelete = true)")]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(UseIdEquality = true)]", "", "")]
    public void Only_the_root_Entity_of_a_hierarchy_gets_Id_equality_and_the_others_inherit_it(string defaults, string animal, string dog)
    {
        var source = $$$"""
            {{{defaults}}}
            [DreamBig.Entities.Entity{{{animal}}}] internal partial class Animal { }
            internal class Pet : Animal { }
            [DreamBig.Entities.Entity{{{dog}}}] internal partial class Dog : Pet { }

            internal static class Probe
            {
                public static string Run()
                {
                    var id = System.Guid.NewGuid();
                    var dog = new Dog { Id = id };
                    return $"{dog == new Dog { Id = id }} {dog.Equals(new Animal { Id = id })} {new Animal { Id = id }.Equals(dog)} {dog == new Dog()} {new Dog() == new Dog()}";
                }
            }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(EqualityMembers, EqualityOf(output.GetTypeByMetadataName("Animal")!));
        Assert.Empty(EqualityOf(output.GetTypeByMetadataName("Dog")!));
        Assert.Equal("True True True False False", GeneratorHarness.Invoke(output, "Probe", "Run"));
    }

    /// <summary>The Entity defaults of the project do not reach the root in a library, so nothing in the hierarchy gets the equality.</summary>
    [Theory]
    [InlineData("", "UseIdEquality = true", false)]
    [InlineData("UseIdEquality = true", "UseIdEquality = false", true)]
    public void A_root_Entity_in_a_referenced_assembly_decides_on_Id_equality(string animal, string defaults, bool expected)
    {
        var library = GeneratorHarness.EmitLibrary($"/// <summary>A base Entity.</summary>\n[DreamBig.Entities.Entity({animal})] public partial class Animal {{ }}");
        var compilation = GeneratorHarness.Compile($"[assembly: DreamBig.Entities.EntityDefaults({defaults})]\n[DreamBig.Entities.Entity] internal partial class Dog : Animal {{ }}")
            .AddReferences(MetadataReference.CreateFromImage(library));

        var (output, diagnostics, _) = GeneratorHarness.Run(compilation);

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Empty(EqualityOf(output.GetTypeByMetadataName("Dog")!));
        Assert.Equal(expected, output.GetTypeByMetadataName("Dog")!.AllInterfaces.Any(i => i.Name == "IEquatable"));
    }

    [Theory]
    [InlineData("UseIdEquality = true", "UseIdEquality = false")]
    [InlineData("", "UseIdEquality = true")]
    [InlineData("UseId = false", "UseIdEquality = true")]
    public void Reports_DBENT011_on_an_Id_equality_setting_that_differs_from_the_root_Entity(string animal, string dog)
    {
        var source = $"[DreamBig.Entities.Entity({animal})] internal partial class Animal {{ }}\n[DreamBig.Entities.Entity] internal partial class Pet : Animal {{ }}\n[DreamBig.Entities.Entity({dog})] internal partial class Dog : Pet {{ }}";

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        var diagnostic = Assert.Single(diagnostics);
        AssertReported(diagnostic, "DBENT011", source, dog, 2, 26, DiagnosticSeverity.Warning);
        Assert.EndsWith("'Animal' instead", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Empty(EqualityOf(output.GetTypeByMetadataName("Dog")!));
    }

    [Theory]
    [InlineData("", "UseIdEquality = true", "UseIdEquality = true", 26)]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(UseIdEquality = true)]", "", "Target", 59)]
    public void Reports_DBENT012_on_Id_equality_on_a_record_and_keeps_its_value_equality(string defaults, string settings, string text, int column)
    {
        var source = $"{defaults}\n[DreamBig.Entities.Entity({settings})] internal partial record class Target;";

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        AssertReported(Assert.Single(diagnostics), "DBENT012", source, text, 1, column);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.DoesNotContain("Equals", Assert.Single(driver.GetRunResult().GeneratedTrees).ToString(), StringComparison.Ordinal);
    }

    /// <summary>The advice of DBENT011, to set it on the root instead, would only give DBENT012 there.</summary>
    [Fact]
    public void A_derived_record_with_Id_equality_gets_DBENT012_rather_than_DBENT011()
    {
        const string Source = "[DreamBig.Entities.Entity] internal partial record Animal;\n[DreamBig.Entities.Entity(UseIdEquality = true)] internal partial record Dog : Animal;";

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        AssertReported(Assert.Single(diagnostics), "DBENT012", Source, "UseIdEquality = true", 1, 26);
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    [Theory]
    [InlineData("", "UseId = false, UseIdEquality = true", "UseIdEquality = true", 41)]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(UseIdEquality = true)]", "UseId = false", "Target", 65)]
    [InlineData("[assembly: DreamBig.Entities.EntityDefaults(UseId = false)]", "UseIdEquality = true", "UseIdEquality = true", 26)]
    public void Reports_DBENT013_on_Id_equality_without_Identity(string defaults, string settings, string text, int column)
    {
        var source = $"{defaults}\n[DreamBig.Entities.Entity({settings})] internal partial class Target {{ }}";

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        AssertReported(Assert.Single(diagnostics), "DBENT013", source, text, 1, column);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Empty(EqualityOf(output.GetTypeByMetadataName("Target")!));
        Assert.Equal(["CreatedAt", "UpdatedAt", "CreatedBy", "UpdatedBy"], EntityInterfaces(output, "Target"));
    }

    [Theory]
    [InlineData("internal partial class Target { public override bool Equals(object? obj) => true; public override int GetHashCode() => 1; }", "'Equals', 'GetHashCode'")]
    [InlineData("internal partial class Target { public override int GetHashCode() => 1; }", "'GetHashCode'")]
    [InlineData("internal partial class Target { public bool Equals(Target? other) => true; }", "'Equals'")]
    [InlineData("internal partial class Target { public new bool Equals(dynamic? other) => true; }", "'Equals'")]
    [InlineData("internal partial class Target : System.IEquatable<Target> { bool System.IEquatable<Target>.Equals(Target? other) => true; }", "'Equals'")]
    [InlineData("#pragma warning disable CS0660, CS0661\ninternal partial class Target { public static bool operator ==(Target? a, Target? b) => true; public static bool operator !=(Target? a, Target? b) => false; }", "'==', '!='")]
    // Its parameters differ from those of the generated operators, but it is an equality of the Entity's own all the same.
    [InlineData("#pragma warning disable CS0660, CS0661\ninternal partial class Target { public static bool operator ==(in Target? a, in Target? b) => true; public static bool operator !=(in Target? a, in Target? b) => false; }", "'==', '!='")]
    // Plain methods with the signature of the generated operators.
    [InlineData("internal partial class Target { public bool op_Equality(Target? a, Target? b) => true; }", "'=='")]
    [InlineData("internal partial class Target { public static bool op_Inequality(Target? a, Target? b) => true; }", "'!='")]
    // Inherited ones count only when they can be, or are, overridden: an operator that hides those gives CS0114 or CS0533.
    [InlineData("internal partial class Target : Base { } internal class Base { public virtual bool op_Equality(Target? a, Target? b) => true; }", "'=='")]
    [InlineData("internal abstract partial class Target : Base { } internal abstract class Base { public abstract bool op_Inequality(Target? a, Target? b); }", "'!='")]
    [InlineData("internal partial class Target : Base { } internal class Base : Top { public sealed override bool op_Equality(Target? a, Target? b) => true; } internal class Top { public virtual bool op_Equality(Target? a, Target? b) => true; }", "'=='")]
    [InlineData("internal abstract partial class Target : Base { } internal abstract class Base : Top { public abstract override bool op_Equality(Target? a, Target? b); } internal class Top { public virtual bool op_Equality(Target? a, Target? b) => true; }", "'=='")]
    // Nor can an operator hide an inherited abstract member that is no method (CS0533).
    [InlineData("internal abstract partial class Target : Base { } internal abstract class Base { public abstract int op_Equality { get; } }", "'op_Equality'")]
    [InlineData("internal abstract partial class Target : Base { } internal abstract class Base { public abstract event System.Action op_Inequality; }", "'op_Inequality'")]
    [InlineData("internal abstract partial class Target : Base { } internal abstract class Base : Top { public abstract override int op_Equality { get; } } internal class Top { public virtual int op_Equality => 1; }", "'op_Equality'")]
    // What is nearer does not hide these from an operator: it is inaccessible, or has another signature or arity.
    [InlineData("internal partial class Target : Base { } internal class Base : Top { private new bool op_Equality(Target? a, Target? b) => true; } internal class Top { public virtual bool op_Equality(Target? a, Target? b) => true; }", "'=='")]
    [InlineData("internal partial class Target : Base { } internal class Base : Top { private new int op_Equality => 1; } internal class Top { public virtual bool op_Equality(Target? a, Target? b) => true; }", "'=='")]
    [InlineData("internal partial class Target : Base { } internal class Base : Top { public bool op_Equality(in Target? a, Target? b) => true; } internal class Top { public virtual bool op_Equality(Target? a, Target? b) => true; }", "'=='")]
    [InlineData("internal partial class Target : Base { } internal class Base : Top { public class op_Equality<T> { } } internal class Top { public virtual bool op_Equality(Target? a, Target? b) => true; }", "'=='")]
    [InlineData("internal abstract partial class Target : Base { } internal abstract class Base : Top { private new int op_Equality => 1; } internal abstract class Top { public abstract int op_Equality { get; } }", "'op_Equality'")]
    [InlineData("internal abstract partial class Target { public abstract override int GetHashCode(); }", "'GetHashCode'")]
    // No methods, but they leave no room for the generated ones.
    [InlineData("internal partial class Target { public new bool Equals => true; public new int GetHashCode => 1; }", "'Equals', 'GetHashCode'")]
    // Inherited from a base class that is no Entity; the sealed one could not even be overridden.
    [InlineData("internal partial class Target : Base { } internal class Base { public sealed override bool Equals(object? obj) => true; public sealed override int GetHashCode() => 1; }", "'Equals', 'GetHashCode'")]
    [InlineData("internal partial class Target : Base<Target> { } internal class Base<T> { public virtual bool Equals(T? other) => true; }", "'Equals'")]
    // Abstract, but newly declared: unlike an abstract override, it is not a method the generated one overrides.
    [InlineData("internal abstract partial class Target : Base<Target> { } internal abstract class Base<T> { public abstract bool Equals(T? other); }", "'Equals'")]
    [InlineData("internal partial class Target : Base<Target> { } internal class Base<T> : System.IEquatable<T> { bool System.IEquatable<T>.Equals(T? other) => true; }", "'Equals'")]
    public void Reports_DBENT014_on_an_Entity_with_its_own_equality_and_keeps_it(string declaration, string members)
    {
        var source = $"[DreamBig.Entities.Entity(UseIdEquality = true)]\n{declaration}";
        var withoutGenerator = GeneratorHarness.Problems(GeneratorHarness.Compile(source)).Select(problem => problem.Id);

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        var diagnostic = Assert.Single(diagnostics);
        AssertReported(diagnostic, "DBENT014", source, "UseIdEquality = true", 0, 26, DiagnosticSeverity.Warning);
        Assert.Contains($" {members},", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Equal(withoutGenerator, GeneratorHarness.Problems(output).Select(problem => problem.Id));
        var generated = Assert.Single(driver.GetRunResult().GeneratedTrees).ToString();
        Assert.DoesNotContain("Equals", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("GetHashCode", generated, StringComparison.Ordinal);
    }

    /// <summary>A name that Id equality needs and that something other than a method has: only the equality is left out.</summary>
    [Theory]
    [InlineData("class Target<Equals> { }", "the type parameter 'Equals'")]
    [InlineData("class Target<GetHashCode> { }", "the type parameter 'GetHashCode'")]
    [InlineData("class Target<op_Equality> { }", "the type parameter 'op_Equality'")]
    [InlineData("class Target<TKey, @op_Inequality> { }", "the type parameter 'op_Inequality'")]
    [InlineData("class Equals { }", "the name 'Equals'")]
    [InlineData("class GetHashCode { }", "the name 'GetHashCode'")]
    [InlineData("class op_Equality { }", "the name 'op_Equality'")]
    [InlineData("class op_Inequality { }", "the name 'op_Inequality'")]
    [InlineData("class Target { public int op_Equality { get; set; } }", "'op_Equality'")]
    [InlineData("class Target { public int op_Inequality; }", "'op_Inequality'")]
    [InlineData("class Target { public class op_Equality { } }", "'op_Equality'")]
    [InlineData("class Target<Equals> { public int op_Equality { get; set; } }", "'op_Equality', the type parameter 'Equals'")]
    public void Reports_DBENT014_on_an_Entity_where_a_name_that_Id_equality_needs_is_taken(string declaration, string taken)
    {
        var source = $"#pragma warning disable CS1591\n[DreamBig.Entities.Entity(UseIdEquality = true)] public partial {declaration}";

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        var diagnostic = Assert.Single(diagnostics);
        AssertReported(diagnostic, "DBENT014", source, "UseIdEquality = true", 1, 26, DiagnosticSeverity.Warning);
        Assert.Contains($" already has {taken}, so ", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["Id", "CreatedAt", "UpdatedAt", "CreatedBy", "UpdatedBy"], GeneratedProperties(driver));
        Assert.DoesNotContain("IEquatable", Assert.Single(driver.GetRunResult().GeneratedTrees).ToString(), StringComparison.Ordinal);
    }

    /// <summary>The compiler accepts these beside the generated operators, so they do not stand in the way.</summary>
    [Theory]
    [InlineData("class Target { public bool op_Equality() => true; public bool op_Inequality() => true; }")]
    [InlineData("class Target { public bool op_Equality(Target? other) => true; }")]
    [InlineData("class Target { public bool op_Equality<U>(Target? a, Target? b) => true; }")]
    [InlineData("class Target { public bool op_Inequality<U>(Target? a, Target? b) => true; }")]
    [InlineData("class Target { public bool op_Equality(Target? a, in Target? b) => true; }")]
    [InlineData("class Target { public bool op_Inequality(ref Target? a, Target? b) => true; }")]
    [InlineData("class Target : Base { } public class Base { public int op_Equality { get; set; } }")]
    [InlineData("class Target : Base { } public class Base { public static bool op_Equality(Target? a, Target? b) => true; }")]
    [InlineData("class Target : Base { } public class Base { public bool op_Inequality(Target? a, Target? b) => true; }")]
    [InlineData("class Target : Base<Target> { } public class Base<T> { public static bool op_Equality(T? a, T? b) => true; }")]
    [InlineData("class Target : Base { } public class Base { public virtual int op_Equality => 1; }")]
    [InlineData("class Target : Base { } public class Base : Top { public sealed override int op_Equality => 1; } public abstract class Top { public abstract int op_Equality { get; } }")]
    [InlineData("class Target : Base { } public class Base { public abstract class op_Equality { } }")]
    // Here a nearer member already hides the virtual method.
    [InlineData("class Target : Base { } public class Base : Top { public new bool op_Equality(Target? a, Target? b) => true; } public class Top { public virtual bool op_Equality(Target? a, Target? b) => true; }")]
    [InlineData("class Target : Base { } public class Base : Top { public new static bool op_Equality(Target? a, Target? b) => true; } public class Top { public virtual bool op_Equality(Target? a, Target? b) => true; }")]
    [InlineData("class Target : Base { } public class Base : Top { protected new bool op_Equality(Target? a, Target? b) => true; } public class Top { public virtual bool op_Equality(Target? a, Target? b) => true; }")]
    [InlineData("class Target : Base { } public class Base : Top { public new int op_Equality => 1; } public class Top { public virtual bool op_Equality(Target? a, Target? b) => true; }")]
    [InlineData("class Target : Base { } public class Base : Top { public new class op_Equality { } } public class Top { public virtual bool op_Equality(Target? a, Target? b) => true; }")]
    public void A_member_that_leaves_room_for_the_generated_operators_keeps_Id_equality(string declaration)
    {
        var source = $"#pragma warning disable CS1591\n[DreamBig.Entities.Entity(UseIdEquality = true)] public partial {declaration}";

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Contains("op_Equality(Target?, Target?)", EqualityOf(output.GetTypeByMetadataName("Target")!));
    }

    /// <summary>An abstract one is no implementation to keep: the generated one is what the base class asks for.</summary>
    [Theory]
    [InlineData("internal abstract class Base {")]
    // What is above the abstract one has code, but the Entity cannot reach it.
    [InlineData("internal class Top { public override bool Equals(object? obj) => true; public override int GetHashCode() => 1; } internal abstract class Base : Top {")]
    public void Id_equality_implements_the_abstract_Equals_and_GetHashCode_of_a_base_class(string baseClass)
    {
        var source = $$"""
            {{baseClass}} public abstract override bool Equals(object? obj); public abstract override int GetHashCode(); }
            [DreamBig.Entities.Entity(UseIdEquality = true, IdType = typeof(long))] internal partial class Target : Base { }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source + EqualityProbe.Replace("ID", "long", StringComparison.Ordinal).Replace("ONE", "1", StringComparison.Ordinal).Replace("TWO", "2", StringComparison.Ordinal)));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(ExpectedEquality, GeneratorHarness.Invoke(output, "Probe", "Run"));
    }

    /// <summary>The equality that is in the way can appear in a file that does not have the <c>[Entity]</c>.</summary>
    [Theory]
    [InlineData("internal partial class Target { HASH } internal class Base { }")]
    [InlineData("internal partial class Target { } internal class Base { HASH }")]
    public void An_edit_in_another_file_that_adds_an_equality_regenerates_the_Entity_without_Id_equality(string other)
    {
        const string Entity = "[DreamBig.Entities.Entity(UseIdEquality = true)] internal partial class Target : Base { }";
        var compilation = GeneratorHarness.Compile(Entity, other.Replace("HASH", "", StringComparison.Ordinal));
        var driver = GeneratorHarness.Driver().RunGeneratorsAndUpdateCompilation(compilation, out var before, out _, TestContext.Current.CancellationToken);
        Assert.Equal(EqualityMembers, EqualityOf(before.GetTypeByMetadataName("Target")!));

        var edited = GeneratorHarness.Compile(Entity, other.Replace("HASH", "public override int GetHashCode() => 1;", StringComparison.Ordinal));
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation.ReplaceSyntaxTree(compilation.SyntaxTrees[1], edited.SyntaxTrees[1]), out var output, out var diagnostics, TestContext.Current.CancellationToken);

        Assert.Equal("DBENT014", Assert.Single(diagnostics).Id);
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.DoesNotContain("Equals", Assert.Single(driver.GetRunResult().GeneratedTrees).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void An_Id_that_cannot_be_used_is_the_only_error_when_Id_equality_is_on()
    {
        const string Source = "[DreamBig.Entities.Entity(UseIdEquality = true)] internal partial class Target { public int Id { get; set; } }";

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Equal("DBENT009", Assert.Single(diagnostics).Id);
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    /// <summary>
    /// A generated member whose name the Entity cannot have is reported once, on the Name template that gives it, else
    /// on the Entity's name; <paramref name="reported"/> is the first text after <c>[Entity</c> that the error covers.
    /// </summary>
    [Theory]
    [InlineData("CreatedAtName = \"Stamp\", UpdatedAtName = \"Stamp\"", "class Order", "UpdatedAtName = \"Stamp\"")]
    [InlineData("CreatedAtName = \"UpdatedAt\"", "class Order", "CreatedAtName = \"UpdatedAt\"")]
    [InlineData("UpdatedAtName = \"CreatedBy\"", "class Order", "UpdatedAtName = \"CreatedBy\"")]
    [InlineData("IdName = \"{Entity}\"", "class Order", "IdName = \"{Entity}\"")]
    [InlineData("", "class Id", "Id")]
    [InlineData("UseActor = false, UseSoftDelete = true, IsDeletedName = \"{Entity}\"", "class Order", "IsDeletedName = \"{Entity}\"")]
    [InlineData("IdName = \"TKey\"", "class Order<TKey>", "IdName = \"TKey\"")]
    [InlineData("", "class Order<Id>", "Order")]
    [InlineData("", "class Order<@CreatedAt>", "Order")]
    [InlineData("IdName = \"get_CreatedAt\"", "class Order", "IdName = \"get_CreatedAt\"")]
    [InlineData("CreatedAtName = \"set_Id\"", "class Order", "CreatedAtName = \"set_Id\"")]
    [InlineData("IdName = \"{Entity}Key\", CreatedAtName = \"get_{Entity}Key\"", "class Order", "CreatedAtName = \"get_{Entity}Key\"")]
    [InlineData("IdName = \"Clone\"", "record Order", "IdName = \"Clone\"")]
    [InlineData("IdName = \"get_Foo\"", "class Order { public int Foo { get; set; } }", "IdName = \"get_Foo\"")]
    [InlineData("IdName = \"set_Foo\"", "record Order(int Foo)", "IdName = \"set_Foo\"")]
    [InlineData("IdName = \"add_Changed\"", "class Order { public event System.Action? Changed; }", "IdName = \"add_Changed\"")]
    [InlineData("IdName = \"get_Item\"", "class Order { public int this[int i] => i; }", "IdName = \"get_Item\"")]
    // The name of a generated operator.
    [InlineData("UseIdEquality = true, CreatedAtName = \"op_Equality\"", "class Order", "CreatedAtName = \"op_Equality\"")]
    [InlineData("UseIdEquality = true, IdName = \"op_Inequality\"", "class Order", "IdName = \"op_Inequality\"")]
    // The name of an accessor of the generated member is taken.
    [InlineData("", "class Order { public int get_Id() => 1; }", "Order")]
    [InlineData("", "class Order { public static int get_Id<T>() => 1; }", "Order")]
    [InlineData("SetterAccess = SetterAccess.Init", "class Order { public int get_Id() => 1; }", "Order")]
    [InlineData("IdName = \"Key\"", "class Order { public int get_Key() => 1; }", "IdName = \"Key\"")]
    [InlineData("", "class Order { public void set_Id(System.Guid value) { } }", "Order")]
    [InlineData("", "class Order { public void set_UpdatedAt(System.DateTimeOffset? value) { } }", "Order")]
    [InlineData("", "class Order { public void set_CreatedBy(string value) { } }", "Order")]
    [InlineData("ActorType = typeof(int)", "class Order { public void set_CreatedBy(int? value) { } }", "Order")]
    [InlineData("UseSoftDelete = true", "class Order { public void set_IsDeleted(bool value) { } }", "Order")]
    // Types that C# takes for the same one in a signature.
    [InlineData("IdType = typeof(object)", "class Order { public void set_Id(dynamic value) { } }", "Order")]
    [InlineData("IdType = typeof((int, int))", "class Order { public void set_Id((int A, int B) value) { } }", "Order")]
    [InlineData("IdType = typeof(System.Collections.Generic.List<object>)", "class Order { public void set_Id(System.Collections.Generic.List<dynamic> value) { } }", "Order")]
    [InlineData("ActorType = typeof((int, int))", "class Order { public void set_CreatedBy((int A, int B)? value) { } }", "Order")]
    [InlineData("", "class Order { public int get_Id { get; set; } }", "Order")]
    [InlineData("", "class Order { public int set_Id; }", "Order")]
    [InlineData("", "class Order { public event System.Action? get_Id; }", "Order")]
    [InlineData("", "class Order { public class get_Id { } }", "Order")]
    [InlineData("", "class Order<@get_Id>", "Order")]
    [InlineData("", "class get_Id", "get_Id")]
    public void Reports_DBENT016_on_a_generated_member_name_that_the_Entity_cannot_have(string settings, string declaration, string reported)
    {
        var source = $"using DreamBig.Entities;\n#pragma warning disable CS1591, CS0067\n[Entity({settings})] public partial {declaration};";

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        var diagnostic = Assert.Single(diagnostics);
        AssertReportedAt(diagnostic, "DBENT016", source, reported, source.IndexOf(reported, source.IndexOf("[Entity", StringComparison.Ordinal), StringComparison.Ordinal));
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    [Theory]
    [InlineData("CreatedAtName = \"Stamp\", UpdatedAtName = \"Stamp\"", "class Order", "The Entity 'Order' cannot have a member named 'Stamp' from CreatedAtName and UpdatedAtName, because two members cannot have one name; use a Name template to choose another name")]
    [InlineData("", "class Id", "The Entity 'Id' cannot have a member named 'Id' from IdName, because it is the Entity's own name; use a Name template to choose another name")]
    [InlineData("IdName = \"TKey\"", "class Order<TKey>", "The Entity 'Order<TKey>' cannot have a member named 'TKey' from IdName, because it is the name of a type parameter of the Entity; use a Name template to choose another name")]
    [InlineData("IdName = \"Clone\"", "record Order", "The Entity 'Order' cannot have a member named 'Clone' from IdName, because a record cannot have a member of that name; use a Name template to choose another name")]
    [InlineData("IdName = \"get_CreatedAt\"", "class Order", "The Entity 'Order' cannot have a member named 'get_CreatedAt' from IdName, because it is the name of an accessor of the generated member 'CreatedAt'; use a Name template to choose another name")]
    [InlineData("IdName = \"get_Foo\"", "class Order { public int Foo { get; set; } }", "The Entity 'Order' cannot have a member named 'get_Foo' from IdName, because it is the name of an accessor of the Entity's member 'Foo'; use a Name template to choose another name")]
    [InlineData("UseIdEquality = true, IdName = \"op_Equality\"", "class Order", "The Entity 'Order' cannot have a member named 'op_Equality' from IdName, because it is the name of an operator of Id equality; use a Name template to choose another name")]
    [InlineData("", "class Order { public int get_Id() => 1; }", "The Entity 'Order' cannot have a member named 'Id' from IdName, because its accessor 'get_Id' would have the name of a member of the Entity; use a Name template to choose another name")]
    [InlineData("", "class Order<set_Id>", "The Entity 'Order<set_Id>' cannot have a member named 'Id' from IdName, because its accessor 'set_Id' would have the name of a type parameter of the Entity; use a Name template to choose another name")]
    [InlineData("", "class get_Id", "The Entity 'get_Id' cannot have a member named 'Id' from IdName, because its accessor 'get_Id' would have the Entity's own name; use a Name template to choose another name")]
    public void DBENT016_names_the_Entity_the_name_and_what_it_clashes_with(string settings, string declaration, string message)
    {
        var source = $"using DreamBig.Entities;\n#pragma warning disable CS1591\n[Entity({settings})] public partial {declaration};";

        var (_, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Equal(message, Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>Three members of one name give an error on each member after the first.</summary>
    [Fact]
    public void Reports_DBENT016_on_every_member_that_repeats_an_earlier_name()
    {
        const string Source = "using DreamBig.Entities;\n#pragma warning disable CS1591\n[Entity(IdName = \"Stamp\", CreatedAtName = \"Stamp\", UpdatedAtName = \"Stamp\")] public partial class Order;";

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Equal(["DBENT016 CreatedAtName = \"Stamp\"", "DBENT016 UpdatedAtName = \"Stamp\""], Reported(diagnostics, Source));
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    [Fact]
    public void Reports_DBENT016_from_the_Entity_defaults_on_the_name_of_each_Entity_that_uses_them()
    {
        const string Source = """
            using DreamBig.Entities;
            [assembly: EntityDefaults(IdName = "{Entity}")]
            #pragma warning disable CS1591
            [Entity] public partial class Order;
            [Entity] public partial class Invoice;
            [Entity(IdName = "Key")] public partial class Customer;
            """;

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Equal(["DBENT016 Invoice", "DBENT016 Order"], Reported(diagnostics, Source));
        Assert.Equal("Customer.ENT.g.cs", Path.GetFileName(Assert.Single(driver.GetRunResult().GeneratedTrees).FilePath));
        Assert.Contains("Key", PublicPropertyNames(output.GetTypeByMetadataName("Customer")!));
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    /// <summary>Only the names of members that are generated count, and only on the Entity itself.</summary>
    [Theory]
    [InlineData("[Entity(UseTimestamps = false, IdName = \"CreatedAt\")] public partial class Order;")]
    [InlineData("[Entity(UseId = false, IdName = \"{Entity}\")] public partial class Order;")]
    [InlineData("[Entity(IdName = \"Clone\")] public partial class Order;")]
    [InlineData("public partial class Id { [Entity] public partial class Order; }")]
    [InlineData("public partial class Outer<TKey> { [Entity(IdName = \"TKey\")] public partial class Order; }")]
    [InlineData("[Entity] public partial class Animal; [Entity] public partial class Id : Animal;")]
    [InlineData("public class Pet { public int Foo { get; set; } } [Entity(IdName = \"get_Foo\")] public partial class Order : Pet;")]
    [InlineData("[Entity] public partial class Animal; [Entity(UseSoftDelete = true)] public partial class CreatedAt : Animal;")]
    // Overloads of an accessor, and methods with the name of an accessor that is not there or is inherited.
    [InlineData("[Entity] public partial class Order { public int get_Id(int value) => value; public void set_Id(string value) { } public void set_Id() { } }")]
    [InlineData("[Entity] public partial class Order { public void set_Id(in System.Guid value) { } public void set_UpdatedAt(System.DateTimeOffset value) { } }")]
    [InlineData("[Entity(ActorType = typeof(int))] public partial class Order { public void set_CreatedBy(int value) { } }")]
    [InlineData("[Entity(IdType = typeof(int))] public partial class Order { public void set_Id(int? value) { } }")]
    [InlineData("[Entity(UseId = false)] public partial class Order { public int get_Id() => 1; }")]
    [InlineData("[Entity(IdName = \"Key\")] public partial class Order { public int get_Id() => 1; }")]
    [InlineData("public class Pet { public int get_Id() => 1; } [Entity] public partial class Order : Pet;")]
    [InlineData("[Entity] public partial class Animal; [Entity] public partial class Order : Animal { public int get_Id() => 1; }")]
    [InlineData("public partial class Outer<get_Id> { [Entity] public partial class Order; }")]
    // The generated operators are not there, or only on the base Entity.
    [InlineData("[Entity(CreatedAtName = \"op_Equality\")] public partial class Order;")]
    [InlineData("[Entity(UseIdEquality = true)] public partial class Animal; [Entity(UseSoftDelete = true, IsDeletedName = \"op_Equality\")] public partial class Order : Animal;")]
    public void A_name_that_no_generated_member_clashes_with_still_generates(string entities)
    {
        var source = $"using DreamBig.Entities;\n#pragma warning disable CS1591\n{entities}";

        var (output, diagnostics, driver) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        Assert.NotEmpty(driver.GetRunResult().GeneratedTrees);
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    /// <summary>A name that a member the Entity already has takes stays DBENT009, which was reported before DBENT016 existed.</summary>
    [Theory]
    [InlineData("GetType", "class")]
    [InlineData("Equals", "class")]
    [InlineData("GetHashCode", "class")]
    [InlineData("ToString", "class")]
    [InlineData("MemberwiseClone", "class")]
    [InlineData("EqualityContract", "record")]
    [InlineData("PrintMembers", "record")]
    [InlineData("Equals", "record")]
    [InlineData("ToString", "record")]
    public void A_name_of_a_member_that_every_Entity_has_stays_DBENT009(string name, string keyword)
    {
        var source = $"using DreamBig.Entities;\n#pragma warning disable CS1591\n[Entity(IdName = \"{name}\")] public partial {keyword} Order;";

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Equal(["DBENT009 Order"], Reported(diagnostics, source));
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    /// <summary>Asserts the diagnostic's ID, its help page, and that it covers <paramref name="text"/> in the source at the given line and column.</summary>
    private static void AssertReported(Diagnostic diagnostic, string id, string source, string text, int line, int column, DiagnosticSeverity severity = DiagnosticSeverity.Error)
    {
        Assert.Equal(id, diagnostic.Id);
        Assert.Equal(severity, diagnostic.Severity);
        var span = diagnostic.Location.SourceSpan;
        Assert.Equal(text, source.Substring(span.Start, span.Length));
        var lineSpan = diagnostic.Location.GetLineSpan();
        Assert.Equal("Source0.cs", lineSpan.Path);
        Assert.Equal(new LinePosition(line, column), lineSpan.StartLinePosition);
        Assert.Equal($"https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/{id}.md", diagnostic.Descriptor.HelpLinkUri);
        Assert.True(File.Exists(Path.Combine(RepoPaths.Root, "src", "DreamBig.Entities", "diagnostics", $"{id}.md")), $"Help page for {id} is missing.");
    }

    /// <summary>As <see cref="AssertReported"/>, with the line and column worked out from where <paramref name="text"/> starts in the source.</summary>
    private static void AssertReportedAt(Diagnostic diagnostic, string id, string source, string text, int start)
    {
        var before = source[..start];
        AssertReported(diagnostic, id, source, text, before.Count(character => character == '\n'), start - before.LastIndexOf('\n') - 1);
    }

    /// <summary>Runs the generator for an Entity beside the types of <see cref="MemberTypes"/>. The attribute is on line 4 of the source, counted from 0.</summary>
    private static (string Source, Compilation Output, ImmutableArray<Diagnostic> Diagnostics, GeneratorDriver Driver) RunWithMemberTypes(string attribute, string declaration)
    {
        var source = $"#pragma warning disable CS1591, CS8500\nusing System;\nusing System.Collections.Generic;\nusing DreamBig.Entities;\n{attribute}\n{declaration}\n{MemberTypes}";
        var compilation = GeneratorHarness.Compile(source);
        var (output, diagnostics, driver) = GeneratorHarness.Run(compilation.WithOptions(compilation.Options.WithAllowUnsafe(true)));
        return (source, output, diagnostics, driver);
    }

    /// <summary>Asserts that the compiler reports nothing in a generated file or elsewhere, except perhaps on the given line of the Consumer's source.</summary>
    private static void AssertOnlyProblemsOnLine(Compilation output, int line) =>
        Assert.All(GeneratorHarness.Problems(output), problem => Assert.Equal(("Source0.cs", line), (problem.Location.GetLineSpan().Path, problem.Location.GetLineSpan().StartLinePosition.Line)));

    /// <summary>
    /// Asserts DBENT009 on the name of the Entity <c>Dog</c>, the last type in the source. A library's source is also
    /// <c>Source0.cs</c>; the position tells the two apart.
    /// </summary>
    private static void AssertReportedOnDog(Diagnostic diagnostic, string source)
    {
        AssertReportedAt(diagnostic, "DBENT009", source, "Dog", source.LastIndexOf("class Dog", StringComparison.Ordinal) + "class ".Length);
    }

    /// <summary>
    /// Runs the generator for Entities below a library's class <c>ThatBase</c> that has the given property, whose type is
    /// in an assembly the project does not reference, once for each way to reference the library.
    /// </summary>
    private static IEnumerable<(string Source, Compilation Output, ImmutableArray<Diagnostic> Diagnostics)> RunWithUnreferencedStaff(string property, string entities, string top)
    {
        var staff = MetadataReference.CreateFromImage(GeneratorHarness.EmitLibrary(StaffSource, "Staff"));
        var source = $"#pragma warning disable CS1591\nusing DreamBig.Entities;\n{top}\n{entities}";
        foreach (var reference in GeneratorHarness.LibraryReferences($"#pragma warning disable CS1591\npublic class ThatBase {{ public {property} {{ get; set; }} }}", staff))
        {
            var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source).AddReferences(reference));
            yield return (source, output, diagnostics);
        }
    }

    /// <summary>The assembly that a library references and the project does not.</summary>
    private const string StaffSource = "#pragma warning disable CS1591\npublic class Loner; namespace Staff { public class Who; public class Box<T> { public class Inner; } }";

    /// <summary>Each diagnostic as its ID and the source text it covers, in a stable order.</summary>
    private static IEnumerable<string> Reported(IEnumerable<Diagnostic> diagnostics, string source) =>
        diagnostics
            .Select(diagnostic => $"{diagnostic.Id} {source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length)}")
            .Order(StringComparer.Ordinal);

    /// <summary>The first <c>#pragma warning disable</c> line of the one generated file, the one in its header.</summary>
    private static string PragmaLine(GeneratorDriver driver)
    {
        var pragma = Assert.Single(driver.GetRunResult().GeneratedTrees).GetText(TestContext.Current.CancellationToken).Lines
            .Select(line => line.ToString())
            .FirstOrDefault(line => line.StartsWith("#pragma warning disable", StringComparison.Ordinal));
        Assert.True(pragma is not null, "The generated file has no #pragma warning disable line.");
        return pragma;
    }

    /// <summary>The names of the public properties in the one generated file, in the order they are emitted.</summary>
    private static IEnumerable<string> GeneratedProperties(GeneratorDriver driver) =>
        Assert.Single(driver.GetRunResult().GeneratedTrees).GetRoot(TestContext.Current.CancellationToken)
            .DescendantNodes()
            .OfType<PropertyDeclarationSyntax>()
            .Where(property => property.ExplicitInterfaceSpecifier is null)
            .Select(property => property.Identifier.ValueText);

    /// <summary>The names of the explicit interface implementations in the one generated file, in the order they are emitted.</summary>
    private static IEnumerable<string> GeneratedForwarders(GeneratorDriver driver) =>
        Assert.Single(driver.GetRunResult().GeneratedTrees).GetRoot(TestContext.Current.CancellationToken)
            .DescendantNodes()
            .OfType<PropertyDeclarationSyntax>()
            .Where(property => property.ExplicitInterfaceSpecifier is not null)
            .Select(property => property.Identifier.ValueText);

    /// <summary>What <see cref="EqualityOf"/> gives for an Entity with Id equality.</summary>
    private static readonly string[] EqualityMembers = ["Equals(Target?)", "Equals(object?)", "GetHashCode()", "op_Equality(Target?, Target?)", "op_Inequality(Target?, Target?)"];

    /// <summary>The equality methods and operators the type itself declares, with its own name written as <c>Target</c>.</summary>
    private static IEnumerable<string> EqualityOf(INamedTypeSymbol type) =>
        type.GetMembers().OfType<IMethodSymbol>()
            .Where(method => method.Name is "Equals" or "GetHashCode" or "op_Equality" or "op_Inequality")
            .Select(method => $"{method.Name}({string.Join(", ", method.Parameters.Select(parameter => ShortName(parameter.Type).Replace(type.Name, "Target", StringComparison.Ordinal)))})");

    /// <summary>
    /// Compiles a public Entity <c>Target</c> with the given <c>[Entity]</c> arguments, and optionally an assembly
    /// attribute and a declaration of its own, asserts that nothing is reported, and returns it.
    /// </summary>
    private static INamedTypeSymbol CompileEntity(string settings, string assemblyAttribute = "", string declaration = "public partial class Target;")
    {
        var source = $$"""
            using System;
            using System.Collections.Generic;

            {{assemblyAttribute}}

            /// <summary>An Entity with settings.</summary>
            [DreamBig.Entities.Entity({{settings}})]
            {{declaration}}

            /// <summary>A Consumer reference type.</summary>
            public sealed class UserName;

            namespace @class
            {
                /// <summary>A Consumer value type whose name needs escaping.</summary>
                public struct @event;
            }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Empty(diagnostics);
        Assert.Empty(GeneratorHarness.Problems(output));
        return output.GetTypeByMetadataName("Target")!;
    }

    /// <summary>A type as a Consumer would write it with the usual usings, nullable annotations included.</summary>
    private static string ShortName(ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));

    /// <summary>The names of the type's public properties, which leaves out explicit interface implementations.</summary>
    private static IEnumerable<string> PublicPropertyNames(INamedTypeSymbol type) => PublicProperties(type).Select(property => property.Name);

    /// <summary>The type's public properties, which leaves out explicit interface implementations.</summary>
    private static IEnumerable<IPropertySymbol> PublicProperties(INamedTypeSymbol type) =>
        type.GetMembers().OfType<IPropertySymbol>().Where(property => property.DeclaredAccessibility == Accessibility.Public);

    /// <summary>The Entity's properties declared by the generator's interfaces, as found on the compiled type.</summary>
    private static IEnumerable<string> EntityInterfaces(Compilation compilation, string metadataName)
    {
        var type = compilation.GetTypeByMetadataName(metadataName)!;
        return type.AllInterfaces
            .Where(i => i.ContainingNamespace.ToDisplayString() == "DreamBig.Entities")
            .SelectMany(i => i.GetMembers().OfType<IPropertySymbol>())
            .Select(property => type.FindImplementationForInterfaceMember(property)!.Name);
    }
}
