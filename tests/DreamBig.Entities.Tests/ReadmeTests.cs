using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DreamBig.Entities.Tests;

/// <summary>
/// Compiles the C# examples of the Product README, and runs its Stamping hooks. The examples of one <c>##</c> section
/// form one Consumer project, so a section may build on its earlier examples but must not repeat a type name.
/// </summary>
public sealed partial class ReadmeTests
{
    /// <summary>What a project with implicit usings gets, plus the namespace that the first example shows.</summary>
    private const string Usings = """
        global using System;
        global using System.Collections.Generic;
        global using System.IO;
        global using System.Linq;
        global using System.Threading;
        global using System.Threading.Tasks;
        global using DreamBig.Entities;
        """;

    private const string StampingSection = "Stamping";

    /// <summary>The sections whose examples use the stamper from the Stamping section.</summary>
    private static readonly string[] SectionsOnStamping = ["EF Core", "NHibernate"];

    private static readonly (string Section, string Code)[] Blocks = [.. ReadBlocks()];

    public static TheoryData<string> SectionsWithExamples => [.. Blocks.Select(block => block.Section).Distinct()];

    [Theory]
    [MemberData(nameof(SectionsWithExamples))]
    public void The_examples_compile(string section)
    {
        var (output, diagnostics, _) = GeneratorHarness.Run(CompileSection(section));

        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

        // An example can show an error on purpose, with a comment such as "// error CS0272" on the line.
        var announced = Blocks.Where(block => block.Section == section).SelectMany(block => AnnouncedError().Matches(block.Code)).Select(match => match.Groups[1].Value);
        Assert.Equal(announced, Problems(output).Select(problem => problem.Id));
    }

    [Theory]
    [MemberData(nameof(SectionsWithExamples))]
    public void The_generated_code_shown_is_what_the_examples_generate(string section)
    {
        var (_, _, driver) = GeneratorHarness.Run(CompileSection(section));
        var generated = driver.GetRunResult().GeneratedTrees.SelectMany(tree => CodeLines(tree.ToString())).ToHashSet(StringComparer.Ordinal);

        Assert.All(
            Blocks.Where(block => block.Section == section && IsGenerated(block.Code)).SelectMany(block => CodeLines(block.Code)),
            line => Assert.Contains(line, generated));
    }

    [Fact]
    public void The_stamper_sets_the_values_of_the_Member_groups_an_Entity_has() =>
        Assert.Equal(
            "True|01/01|alice|-|-\n"        // created
            + "True|01/01|alice|01/02|alice\n" // updated
            + "True|True|01/02|alice\n"      // soft-deleted
            + "False|keeps its Id",           // without Soft delete
            RunProbe(StampingSection, """
                [Entity(UseSoftDelete = true)]
                public partial class Full;

                [Entity(UseTimestamps = false, UseActor = false)]
                public partial class Bare;

                public static class Probe
                {
                    public static string Run()
                    {
                        var clock = new Clock();
                        var stamper = new EntityStamper(clock, () => "alice");
                        string Show(Full e) => $"{e.Id != Guid.Empty}|{Clock.Day(e.CreatedAt)}|{e.CreatedBy}|{Clock.Day(e.UpdatedAt)}|{e.UpdatedBy ?? "-"}";

                        var full = new Full();
                        stamper.Created(full);
                        var created = Show(full);
                        clock.NextDay();
                        stamper.Updated(full);
                        var updated = Show(full);
                        var deleted = $"{stamper.Deleted(full)}|{full.IsDeleted}|{Clock.Day(full.DeletedAt)}|{full.DeletedBy}";

                        var id = Guid.NewGuid();
                        var bare = new Bare { Id = id };
                        stamper.Created(bare);
                        stamper.Updated(bare);
                        return $"{created}\n{updated}\n{deleted}\n{stamper.Deleted(bare)}|{(bare.Id == id ? "keeps its Id" : "lost its Id")}";
                    }
                }
                """));

    [Fact]
    public void The_EF_Core_hook_stamps_on_save_and_the_mapping_hides_deleted_rows() =>
        Assert.Equal(
            "01/01|alice|-|-\n"
            + "01/01|alice|01/02|alice\n"
            + "visible: 0, deleted 01/03 by alice\n"
            + "key: Id, token: RowVersion",
            RunProbe("EF Core", """
                public static class Probe
                {
                    public static string Run()
                    {
                        var clock = new Clock();
                        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<ShopContext>();
                        Microsoft.EntityFrameworkCore.InMemoryDbContextOptionsExtensions.UseInMemoryDatabase(options, "readme");
                        options.AddInterceptors(new StampingInterceptor(new EntityStamper(clock, () => "alice")));
                        string Show(Order e) => $"{Clock.Day(e.CreatedAt)}|{e.CreatedBy}|{Clock.Day(e.UpdatedAt)}|{e.UpdatedBy ?? "-"}";

                        using var context = new ShopContext(options.Options);
                        var order = new Order { Total = 1 };
                        context.Add(order);
                        context.SaveChanges();
                        var created = Show(order);

                        clock.NextDay();
                        order.Total = 2;
                        context.SaveChangesAsync().GetAwaiter().GetResult();
                        var updated = Show(order);

                        clock.NextDay();
                        context.Remove(order);
                        context.SaveChanges();
                        context.ChangeTracker.Clear();
                        var row = Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.IgnoreQueryFilters(context.Orders).Single();
                        var deleted = $"visible: {context.Orders.Count()}, deleted {Clock.Day(row.DeletedAt)} by {row.DeletedBy}";

                        var type = context.Model.FindEntityType(typeof(Order))!;
                        var token = type.GetProperties().Single(property => property.IsConcurrencyToken);
                        return $"{created}\n{updated}\n{deleted}\nkey: {type.FindPrimaryKey()!.Properties.Single().Name}, token: {token.Name}";
                    }
                }
                """));

    /// <summary>
    /// Builds the session factory, which checks that a proxy can be made for the Entity, and calls the listener as
    /// NHibernate does: with the values it is about to write, in which the next Concurrency token is already set.
    /// </summary>
    [Fact]
    public void The_NHibernate_mapping_is_valid_and_the_hook_stamps_the_Entity_and_the_values_written() =>
        Assert.Equal(
            "key: Id, version: RowVersion\n"
            + "entity: 01/01|alice|-|-\nwritten: 01/01|alice|-|-\n"
            + "entity: 01/01|alice|01/02|alice\nwritten: 01/01|alice|01/02|alice\n"
            + "token written: 2",
            RunProbe("NHibernate", """
                public static class Probe
                {
                    public static string Run()
                    {
                        var clock = new Clock();
                        var configuration = new NHibernate.Cfg.Configuration();
                        configuration.SetProperty("dialect", "NHibernate.Dialect.MsSql2012Dialect");
                        configuration.SetProperty("connection.driver_class", typeof(NoDriver).AssemblyQualifiedName);
                        configuration.SetProperty("hbm2ddl.keywords", "none");
                        NHibernateSetup.Configure(configuration, new EntityStamper(clock, () => "alice"));
                        using var factory = (NHibernate.Engine.ISessionFactoryImplementor)configuration.BuildSessionFactory();
                        var persister = factory.GetEntityPersister(typeof(Shipment).FullName);

                        var shipment = new Shipment { RowVersion = new byte[] { 1 } };
                        object[] Values() => persister.GetPropertyValues(shipment);
                        string Show(string what, Func<string, object?> value) =>
                            $"{what}: {Clock.Day((DateTimeOffset?)value("CreatedAt"))}|{value("CreatedBy")}|{Clock.Day((DateTimeOffset?)value("UpdatedAt"))}|{value("UpdatedBy") ?? "-"}";
                        string Both(object[] state) =>
                            Show("entity", name => typeof(Shipment).GetProperty(name)!.GetValue(shipment))
                            + "\n" + Show("written", name => state[Array.IndexOf(persister.PropertyNames, name)]);

                        var state = Values();
                        var vetoed = configuration.EventListeners.PreInsertEventListeners.Single().OnPreInsert(
                            new NHibernate.Event.PreInsertEvent(shipment, Guid.NewGuid(), state, persister, null));
                        var created = Both(state);

                        clock.NextDay();
                        state = Values();
                        state[persister.VersionProperty] = new byte[] { 2 };
                        vetoed |= configuration.EventListeners.PreUpdateEventListeners.Single().OnPreUpdate(
                            new NHibernate.Event.PreUpdateEvent(shipment, Guid.NewGuid(), state, Values(), persister, null));
                        if (vetoed) return "vetoed";

                        return $"key: {persister.IdentifierPropertyName}, version: {persister.PropertyNames[persister.VersionProperty]}"
                            + $"\n{created}\n{Both(state)}\ntoken written: {((byte[])state[persister.VersionProperty])[0]}";
                    }
                }

                /// <summary>A driver for a session factory that never opens a connection.</summary>
                public sealed class NoDriver : NHibernate.Driver.DriverBase
                {
                    public override System.Data.Common.DbConnection CreateConnection() => throw new NotSupportedException();
                    public override System.Data.Common.DbCommand CreateCommand() => throw new NotSupportedException();
                    public override bool UseNamedPrefixInSql => true;
                    public override bool UseNamedPrefixInParameter => true;
                    public override string NamedPrefix => "@";
                }
                """));

    private static object? RunProbe(string section, string probe)
    {
        const string Clock = """

            /// <summary>The clock of the example under test: it starts on 1 January and moves only when told to.</summary>
            public sealed class Clock : TimeProvider
            {
                private DateTimeOffset now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
                public void NextDay() => now = now.AddDays(1);
                public override DateTimeOffset GetUtcNow() => now;
                public static string Day(DateTimeOffset? time) => time?.ToString("MM'/'dd") ?? "-";
            }
            """;

        var (output, diagnostics, _) = GeneratorHarness.Run(CompileSection(section, probe + Clock));

        Assert.Empty(diagnostics);
        Assert.Empty(Problems(output));
        return GeneratorHarness.Invoke(output, "Probe", "Run");
    }

    /// <summary>The sources of a section's examples, with <paramref name="probe"/> added to run them.</summary>
    private static CSharpCompilation CompileSection(string section, string probe = "") =>
        GeneratorHarness.Compile(
        [
            Usings,
            .. Blocks
                .Where(block => block.Section == section || (block.Section == StampingSection && SectionsOnStamping.Contains(section)))
                .Where(block => !IsGenerated(block.Code))
                .Select((block, i) => WrapStatements(block.Code, i)),
            probe,
        ]);

    /// <summary>Problems other than missing docs and unused local functions, which short examples have by nature.</summary>
    private static IEnumerable<Diagnostic> Problems(Compilation output) =>
        GeneratorHarness.Problems(output).Where(problem => problem.Id is not ("CS1591" or "CS8321"));

    /// <summary>Moves an example's statements into a method, since C# allows them in one file only and before any type.</summary>
    private static string WrapStatements(string code, int index)
    {
        var root = CSharpSyntaxTree.ParseText(code, GeneratorHarness.ConsumerParseOptions, cancellationToken: TestContext.Current.CancellationToken)
            .GetCompilationUnitRoot(TestContext.Current.CancellationToken);
        var statements = root.Members.OfType<GlobalStatementSyntax>().ToArray();
        return statements.Length == 0
            ? code
            : $"{root.RemoveNodes(statements, SyntaxRemoveOptions.KeepNoTrivia)!.ToFullString()}\ninternal static class Example{index}\n{{\n    public static void Run()\n    {{\n{string.Concat(statements.Select(statement => statement.ToFullString()))}\n    }}\n}}\n";
    }

    /// <summary>Whether the block shows generated code, which Consumers never write: only that is <c>global::</c>-qualified.</summary>
    private static bool IsGenerated(string code) => code.Contains("global::", StringComparison.Ordinal);

    /// <summary>The lines without comments, attributes and indentation; the README shortens the docs and has a fixed version.</summary>
    private static IEnumerable<string> CodeLines(string code) =>
        code.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0 && !line.StartsWith("//", StringComparison.Ordinal) && !line.StartsWith('['));

    private static IEnumerable<(string Section, string Code)> ReadBlocks()
    {
        using var reader = new StreamReader(typeof(ReadmeTests).Assembly.GetManifestResourceStream("README.md")!);
        var section = string.Empty;
        List<string>? block = null;
        while (reader.ReadLine() is { } line)
        {
            if (block is not null)
            {
                if (line == "```")
                {
                    yield return (section, string.Join('\n', block));
                    block = null;
                }
                else
                {
                    block.Add(line);
                }
            }
            else if (line == "```csharp")
            {
                block = [];
            }
            else if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                section = line[3..];
            }
        }
    }

    [GeneratedRegex(@"// error (CS\d{4})")]
    private static partial Regex AnnouncedError();
}
