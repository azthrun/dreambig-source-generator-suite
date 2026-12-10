# Roslyn floor tracks the oldest in-support .NET SDK

Generators compile against the `Microsoft.CodeAnalysis.CSharp` version shipped with the oldest .NET SDK still in Microsoft support (currently .NET 10 LTS, Roslyn 5.0.0), and the floor is raised only when that SDK leaves support. Referencing a newer Roslyn would silently stop the generator loading in older IDEs and SDKs, so newer Roslyn APIs are deliberately off-limits until the floor moves.
