# Scaffold DreamBig.Entities with a default Entity

## Goal

Implement #13, the first ticket of the DreamBig.Entities spec (#12): scaffold the Product with the repo tool and replace the scaffold's example attribute and generator with `[Entity]`, which gives a `partial` class or record class the default Identity, Timestamps and Actor Member groups and their interfaces.

## Done

- Scaffolded the Product with `dotnet run tools/new-product.cs -- --name DreamBig.Entities --code ENT`, without `--sample`.

## Decisions

- No `--sample`: the flag only adds a `samples/DreamBig.Entities.Sample` console project. The reference generator, diagnostic and tests come with every scaffold, and the tests project's harness is the spec's one test seam, so a sample would be an extra project to maintain with nothing to show yet.

## Open follow-ups

- None yet.
