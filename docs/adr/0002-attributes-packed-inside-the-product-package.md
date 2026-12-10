# Marker attributes ship as a library inside the Product's own package

Each **Product**'s public attributes live in a small `netstandard2.0` library that is packed into the same `.nupkg` as the generator (`lib/` for the attributes, `analyzers/dotnet/cs/` for the generator). Consumers install one package, attributes carry XML docs, and there is no duplicate-type conflict across a Consumer's projects.

## Considered Options

- **Generator injects attributes via `RegisterPostInitializationOutput`**: rejected; the same type gets emitted into every referencing assembly, causing conflicts and `InternalsVisibleTo` surprises.
- **Separate `.Abstractions` package**: rejected; two packages to install and version for no gain.
