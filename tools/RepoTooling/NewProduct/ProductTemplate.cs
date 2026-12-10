namespace RepoTooling.NewProduct;

/// <summary>A file the scaffold writes, relative to the repo root with '/' separators.</summary>
public sealed record ScaffoldFile(string RelativePath, string Content);

/// <summary>Renders the files of a new Product. Pure: no file system access.</summary>
public static class ProductTemplate
{
    /// <summary>The project files the scaffold creates, relative to the repo root, in the order they are added to the solution (dependencies first).</summary>
    public static IReadOnlyList<string> ProjectPaths(ProductRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var n = request.Name;
        List<string> paths =
        [
            $"src/{n}.Generator/{n}.Generator.csproj",
            $"src/{n}/{n}.csproj",
            $"tests/{n}.Tests/{n}.Tests.csproj",
        ];
        if (request.IncludeSample)
        {
            paths.Add($"samples/{n}.Sample/{n}.Sample.csproj");
        }

        return paths;
    }

    /// <summary>Every file of the new Product.</summary>
    public static IReadOnlyList<ScaffoldFile> Render(ProductRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var n = request.Name;
        var generatorClass = n[ProductRules.NamePrefix.Length..].Replace(".", string.Empty, StringComparison.Ordinal) + "Generator";

        List<ScaffoldFile> files =
        [
            new($"src/{n}/{n}.csproj", $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <!-- The Product's attributes library and its only packable project; the package also carries the generator (ADR 0002). -->
                  <PropertyGroup>
                    <ProductShortCode>{request.ShortCode}</ProductShortCode>
                  </PropertyGroup>

                  <ItemGroup>
                    <ProjectReference Include="../{n}.Generator/{n}.Generator.csproj" ReferenceOutputAssembly="false" PrivateAssets="all" />
                  </ItemGroup>
                </Project>

                """),
            new($"src/{n}/ExampleAttribute.cs", $$"""
                namespace {{n}};

                /// <summary>Marks a class for the {{n}} generator. Placeholder: replace with the Product's real attributes.</summary>
                [AttributeUsage(AttributeTargets.Class, Inherited = false)]
                public sealed class ExampleAttribute : Attribute;

                """),
            new($"src/{n}.Generator/{n}.Generator.csproj", """
                <Project Sdk="Microsoft.NET.Sdk">
                </Project>

                """),
            new($"src/{n}.Generator/{generatorClass}.cs", $$"""
                using Microsoft.CodeAnalysis;

                namespace {{n}}.Generator;

                /// <summary>The {{n}} source generator.</summary>
                [Generator(LanguageNames.CSharp)]
                public sealed class {{generatorClass}} : IIncrementalGenerator
                {
                    /// <inheritdoc />
                    public void Initialize(IncrementalGeneratorInitializationContext context)
                    {
                        // Placeholder: build the Product's pipeline here.
                    }
                }

                """),
            new($"tests/{n}.Tests/{n}.Tests.csproj", $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <PackageReference Include="Microsoft.CodeAnalysis.CSharp" />
                  </ItemGroup>

                  <ItemGroup>
                    <ProjectReference Include="../../src/{n}/{n}.csproj" />
                    <ProjectReference Include="../../src/{n}.Generator/{n}.Generator.csproj" />
                  </ItemGroup>
                </Project>

                """),
            new($"tests/{n}.Tests/{generatorClass}Tests.cs", $$""""
                using {{n}}.Generator;
                using Microsoft.CodeAnalysis;
                using Microsoft.CodeAnalysis.CSharp;

                namespace {{n}}.Tests;

                public sealed class {{generatorClass}}Tests
                {
                    [Fact]
                    public void Generator_runs_on_a_marked_class_without_diagnostics()
                    {
                        const string Source = """
                            namespace Consumer;

                            [global::{{n}}.Example]
                            public partial class Target;
                            """;

                        var compilation = CSharpCompilation.Create(
                            "Consumer",
                            [CSharpSyntaxTree.ParseText(Source, cancellationToken: TestContext.Current.CancellationToken)],
                            References(),
                            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

                        GeneratorDriver driver = CSharpGeneratorDriver.Create(new {{generatorClass}}());
                        driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics, TestContext.Current.CancellationToken);

                        Assert.Empty(diagnostics);
                        Assert.Empty(output.GetDiagnostics(TestContext.Current.CancellationToken));
                    }

                    private static IEnumerable<MetadataReference> References()
                    {
                        var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
                        return platform
                            .Append(typeof(ExampleAttribute).Assembly.Location)
                            .Select(path => MetadataReference.CreateFromFile(path));
                    }
                }

                """"),
        ];

        if (request.IncludeSample)
        {
            files.Add(new($"samples/{n}.Sample/{n}.Sample.csproj", $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <!-- References the Product the way a Consumer's package reference would: attributes as a library, generator as an analyzer. -->
                  <ItemGroup>
                    <ProjectReference Include="../../src/{n}/{n}.csproj" />
                    <ProjectReference Include="../../src/{n}.Generator/{n}.Generator.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
                  </ItemGroup>
                </Project>

                """));
            files.Add(new($"samples/{n}.Sample/Program.cs", $$"""
                using {{n}};

                Console.WriteLine($"{nameof(Target)} is marked with {nameof(ExampleAttribute)}.");

                [Example]
                internal sealed partial class Target;

                """));
        }

        return files;
    }
}
