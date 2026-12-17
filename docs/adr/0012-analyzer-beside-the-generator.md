# A Product may ship an analyzer beside its generator, for what only the final compilation shows

Source generators cannot see each other's output: a type that another generator emits does not exist for ours, nor does a `global using` that it emits, although the compiler finds both. A generator can therefore not tell a type that is missing from one that another generator emits. If it reports neither, the **Consumer** silently gets other code than they asked for; if it reports both, a missing type gives a second error beside the compiler's own.

A **Product** may therefore also have a `DiagnosticAnalyzer`, which runs on the final compilation with the output of every generator. It is in the generator's assembly, so the package keeps its shape (ADR 0002), and shares the Product's diagnostic IDs. It is only for what the generator cannot decide; every other diagnostic stays in the generator.

The analyzer does not repeat the generator's logic. Where the generator cannot see a type that decides what it generates, it writes a comment in the generated code that says so, and the analyzer works only from those comments. A type that decides nothing there gets no comment and no report, such as a type setting on a derived Entity whose base Entity already has the **Member group**.

## Consequences

- A Consumer who turns analyzers off, such as with `RunAnalyzers=false`, does not get these reports. The generated code is the same.
- The analyzer and the comment are one unit: both are in one assembly, so they always have the same version. The comment is no public contract.

## Considered Options

- **The generator always reports**: rejected; a second error for every type that is really missing.
- **Generated code that does not compile when the types differ**: rejected; the error would be in a file the Consumer cannot change.
- **The analyzer works out by itself what the generator did not see**: rejected. Types from another generator's post-initialization output are visible to every generator, and nothing in the final compilation tells them from the rest, so it would report some mistakes a second time. It would also have to repeat how settings and Member groups are resolved.
- **Document it as a limit**: rejected; the Consumer would still find out at run time.
