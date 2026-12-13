using DreamBig.Entities.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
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
    /// Every problem the Consumer has to fix is reported at once, except that a struct is not an Entity at all. The
    /// last three cases are also compiler errors, and still must not make the generator throw (CS8785).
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
    [InlineData("[global::DreamBig.Entities.Entity(UseConcurrencyToken = true, ConcurrencyTokenType = typeof(long), ConcurrencyTokenName = \"Version\")] public partial class Target { }")]
    [InlineData("[global::DreamBig.Entities.Entity(Virtual = true, SetterAccess = DreamBig.Entities.SetterAccess.Init)] public partial class Target { }")]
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

        var outputs = driver.GetRunResult().Results.Single().TrackedSteps[EntitiesGenerator.EntitiesStep].SelectMany(step => step.Outputs).ToList();
        Assert.NotEmpty(outputs);
        Assert.All(outputs, output => Assert.Contains(output.Reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged }));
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
    [InlineData("internal sealed class NoDefaults;", 0)]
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

    /// <summary>Asserts the diagnostic's ID, its help page, and that it covers the first <paramref name="text"/> in the source, at the given line and column.</summary>
    private static void AssertReported(Diagnostic diagnostic, string id, string source, string text, int line, int column)
    {
        Assert.Equal(id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(new(source.IndexOf(text, StringComparison.Ordinal), text.Length), diagnostic.Location.SourceSpan);
        var lineSpan = diagnostic.Location.GetLineSpan();
        Assert.Equal("Source0.cs", lineSpan.Path);
        Assert.Equal(new LinePosition(line, column), lineSpan.StartLinePosition);
        Assert.Equal($"https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/{id}.md", diagnostic.Descriptor.HelpLinkUri);
        Assert.True(File.Exists(Path.Combine(RepoRoot(), "src", "DreamBig.Entities", "diagnostics", $"{id}.md")), $"Help page for {id} is missing.");
    }

    /// <summary>Each diagnostic as its ID and the source text it covers, in a stable order.</summary>
    private static IEnumerable<string> Reported(IEnumerable<Diagnostic> diagnostics, string source) =>
        diagnostics
            .Select(diagnostic => $"{diagnostic.Id} {source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length)}")
            .Order(StringComparer.Ordinal);

    private static string RepoRoot([System.Runtime.CompilerServices.CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", ".."));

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
