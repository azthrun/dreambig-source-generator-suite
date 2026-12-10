# Monorepo for all Products

Every **Product** lives in this one repository (`src/`, `tests/`) rather than one repository per Product. Shared build settings, analyzers, CI, and this constitution are inherited by construction, so rules cannot drift between Products, and shared generator helpers become possible. The cost is that releases and CI must be scoped per Product within one repo.

## Considered Options

- **Constitution-and-template repo, one repo per Product**: rejected; each repo would copy the rules and drift from them over time.
