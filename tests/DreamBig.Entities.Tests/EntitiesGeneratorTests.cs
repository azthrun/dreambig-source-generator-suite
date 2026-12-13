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
        Assert.Equal(members, string.Join(", ", PublicProperties(type)));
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
        Assert.Contains(name + "Id", PublicProperties(output.GetTypeByMetadataName(metadataName)!));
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
    [InlineData("", "", "Id: Guid, CreatedAt: DateTimeOffset, UpdatedAt: DateTimeOffset?, CreatedBy: string?, UpdatedBy: string?")]
    public void Entity_defaults_apply_to_the_settings_an_Entity_does_not_set(string defaults, string settings, string members)
    {
        var type = CompileEntity(settings, $"[assembly: DreamBig.Entities.EntityDefaults({defaults})]");

        var properties = type.GetMembers().OfType<IPropertySymbol>().Where(property => property.DeclaredAccessibility == Accessibility.Public);
        Assert.Equal(members, string.Join(", ", properties.Select(property => $"{property.Name}: {ShortName(property.Type)}")));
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
        Assert.Equal(["OrderId", "Created", "Updated", "OrderAuthor", "Editor"], PublicProperties(output.GetTypeByMetadataName("Order")!));
        Assert.Equal(["Id", "Created", "Updated", "InvoiceCreator", "Editor"], PublicProperties(output.GetTypeByMetadataName("Invoice")!));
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
    public void Reports_DBENT007_once_on_an_Entity_that_already_has_generated_members_and_skips_them()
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
        AssertReported(diagnostic, "DBENT007", Source, "Target", 2, 21, DiagnosticSeverity.Warning);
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
        Assert.Equal("DBENT007", diagnostic.Id);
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

            Assert.Equal(["DBENT007 Target"], Reported(diagnostics, source));
            Assert.Empty(GeneratorHarness.Problems(output));
            Assert.Equal("alice", GeneratorHarness.Invoke(output, "Probe", "Run"));
        }
    }

    /// <summary>
    /// The Entity's own explicit interface implementation is not generated again, whether or not it names the interface
    /// on its base list. The interface then does not need a member of the generated one's name, so any such member is
    /// only kept.
    /// </summary>
    [Theory]
    [InlineData("", " : DreamBig.Entities.IHasId<System.Guid>", "public System.Guid Id { get; private set; }", "Id", "DBENT007 Target")]
    [InlineData("", "", "public System.Guid Id { get; private set; }", "Id", "DBENT007 Target")]
    [InlineData("", "", "public string Id => Key.ToString(); public System.Guid Key { get; set; }", "Key", "DBENT007 Target")]
    [InlineData("", "", "public System.Guid Id => Key; private System.Guid Key;", "Key", "DBENT007 Target")]
    [InlineData("IdName = \"OrderId\"", " : DreamBig.Entities.IHasId<System.Guid>", "", "OrderId")]
    [InlineData("IdName = \"OrderId\"", "", "public int OrderId => 1; private System.Guid Key;", "Key", "DBENT007 Target")]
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
        var forwarders = Assert.Single(driver.GetRunResult().GeneratedTrees).GetRoot(TestContext.Current.CancellationToken)
            .DescendantNodes()
            .OfType<PropertyDeclarationSyntax>()
            .Where(property => property.ExplicitInterfaceSpecifier is not null)
            .Select(property => property.Identifier.ValueText);
        Assert.Equal(["Author", "Editor"], GeneratedProperties(driver));
        Assert.Equal(expected, forwarders);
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

        Assert.Equal(["DBENT007 Order"], Reported(diagnostics, Source));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["OrderId", "CreatedBy", "LineId"], PublicProperties(output.GetTypeByMetadataName("Line")!));
    }

    /// <summary>Soft delete's two interfaces are apart, so an error on a member of one leaves the other in place.</summary>
    [Theory]
    [InlineData("public bool IsDeleted { get; private set; } public System.DateTimeOffset? DeletedAt; public string? DeletedBy { get; set; }", "IsDeleted, DeletedAt, DeletedBy", "DBENT007 Target")]
    [InlineData("public bool? IsDeleted { get; set; }", "DeletedBy", "DBENT008 IsDeleted")]
    [InlineData("public bool IsDeleted { get; set; } public System.DateTimeOffset DeletedAt { get; set; }", "DeletedBy", "DBENT007 Target", "DBENT008 DeletedAt")]
    [InlineData("public string? DeletedBy { get; }", "IsDeleted, DeletedAt", "DBENT008 DeletedBy")]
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
    public void Reports_DBENT008_on_a_Consumer_member_of_another_type(string settings, string inherited, string declared, string name, string type, string expectedType)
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
        AssertReported(diagnostic, "DBENT008", source, name, line, source.Split('\n')[line].IndexOf(name, StringComparison.Ordinal));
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
    public void Reports_DBENT008_on_a_Consumer_member_that_cannot_be_read_and_set(string declaration)
    {
        var source = "#pragma warning disable CS1591\n[DreamBig.Entities.Entity] public " + declaration;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(source));

        Assert.Equal(["DBENT008 Id"], Reported(diagnostics, source));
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

        Assert.Equal(["DBENT007 Target", "DBENT008 CreatedAt", "DBENT008 CreatedBy"], Reported(diagnostics, Source));
        Assert.Empty(GeneratorHarness.Problems(output));
        Assert.Equal(["Changed"], GeneratedProperties(driver));
        Assert.Equal(["Id"], EntityInterfaces(output, "Target"));
        Assert.DoesNotContain("ITimestamped", Assert.Single(driver.GetRunResult().GeneratedTrees).ToString(), StringComparison.Ordinal);
    }

    /// <summary>A member from a referenced assembly has no source to point at, so the error is on the Entity's name.</summary>
    [Fact]
    public void Reports_DBENT008_on_the_Entity_for_a_member_of_a_base_class_in_another_assembly()
    {
        const string Source = """
            /// <summary>An Entity.</summary>
            [DreamBig.Entities.Entity(IdName = "Message", UseTimestamps = false, UseActor = false)]
            public partial class Target : System.Exception;
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

        Assert.Equal(["DBENT008 Target"], Reported(diagnostics, Source));
        Assert.Empty(GeneratorHarness.Problems(output));
    }

    [Fact]
    public void A_Consumer_member_whose_type_does_not_exist_is_reported_only_by_the_compiler()
    {
        const string Source = """
            /// <summary>An Entity.</summary>
            [DreamBig.Entities.Entity]
            public partial class Target
            {
                /// <summary>A member with a missing type.</summary>
                public Missing Id { get; set; }
            }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(GeneratorHarness.Compile(Source));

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

        Assert.Equal(["DBENT008 Id"], Reported(diagnostics, Source));
        Assert.Contains("'Animal'", Assert.Single(diagnostics).GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);

        // A derived Entity still generates the members it inherits again, which hides them. Derived Entities are issue 21;
        // it replaces this with no problems at all.
        Assert.Equal(
            ["Id", "CreatedAt", "UpdatedAt", "CreatedBy", "UpdatedBy"],
            GeneratorHarness.Problems(output).Select(problem =>
            {
                Assert.Equal("CS0108", problem.Id);
                Assert.EndsWith("Dog.ENT.g.cs", problem.Location.SourceTree!.FilePath, StringComparison.Ordinal);
                return problem.Location.SourceTree.GetText(TestContext.Current.CancellationToken).ToString(problem.Location.SourceSpan);
            }));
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
    private static void AssertReported(Diagnostic diagnostic, string id, string source, string text, int line, int column, DiagnosticSeverity severity = DiagnosticSeverity.Error)
    {
        Assert.Equal(id, diagnostic.Id);
        Assert.Equal(severity, diagnostic.Severity);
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

    /// <summary>The names of the public properties in the one generated file, in the order they are emitted.</summary>
    private static IEnumerable<string> GeneratedProperties(GeneratorDriver driver) =>
        Assert.Single(driver.GetRunResult().GeneratedTrees).GetRoot(TestContext.Current.CancellationToken)
            .DescendantNodes()
            .OfType<PropertyDeclarationSyntax>()
            .Where(property => property.ExplicitInterfaceSpecifier is null)
            .Select(property => property.Identifier.ValueText);

    private static string RepoRoot([System.Runtime.CompilerServices.CallerFilePath] string path = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", ".."));

    /// <summary>
    /// Compiles a public Entity with the given <c>[Entity]</c> arguments, and optionally an assembly attribute, asserts
    /// that nothing is reported, and returns it.
    /// </summary>
    private static INamedTypeSymbol CompileEntity(string settings, string assemblyAttribute = "")
    {
        var source = $$"""
            using System;
            using System.Collections.Generic;

            {{assemblyAttribute}}

            /// <summary>An Entity with settings.</summary>
            [DreamBig.Entities.Entity({{settings}})]
            public partial class Target;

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
    private static IEnumerable<string> PublicProperties(INamedTypeSymbol type) =>
        type.GetMembers().OfType<IPropertySymbol>().Where(property => property.DeclaredAccessibility == Accessibility.Public).Select(property => property.Name);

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
