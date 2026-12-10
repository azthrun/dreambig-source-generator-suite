namespace RepoTooling.NewProduct;

/// <summary>A file the scaffold writes, relative to the repo root with '/' separators.</summary>
public sealed record ScaffoldFile(string RelativePath, string Content);

/// <summary>Renders the files of a new Product. Pure: no file system access.</summary>
public static partial class ProductTemplate
{
    /// <summary>The repo on GitHub; diagnostic help links point into it.</summary>
    public const string RepositoryUrl = "https://github.com/azthrun/dreambig-source-generator-suite";

    /// <summary>ID of the scaffolded example diagnostic, <c>DB&lt;CODE&gt;001</c>.</summary>
    public static string ExampleDiagnosticId(ProductRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return $"DB{request.ShortCode}001";
    }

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
            // Product docs live in the attributes-library folder: README (the package readme) and releases/v<semver>.md.
            new($"src/{n}/README.md", $"""
                # {n}

                A C# source generator. Placeholder: describe what {n} generates and why a Consumer wants it.

                ## Install

                ```shell
                dotnet add package {n}
                ```

                ## Usage

                Mark a class with `[{n}.Example]`. Placeholder: replace with the Product's real attributes and output.

                """),
            new($"src/{n}/releases/.gitkeep", string.Empty),
        ];

        files.AddRange(GeneratorFiles(request, generatorClass));
        files.AddRange(TestFiles(request, generatorClass));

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
