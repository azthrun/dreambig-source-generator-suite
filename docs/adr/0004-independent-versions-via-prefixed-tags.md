# Each Product is versioned independently from prefixed git tags

Every **Product** has its own SemVer version, derived by MinVer from git tags of the form `DreamBig.<Product>/v<semver>` (e.g. `DreamBig.Foo/v1.2.0`). Pushing such a tag is the release trigger for that Product alone. A fix in one Product never forces version bumps or releases of the others.

## Considered Options

- **Lockstep version for the whole repo**: rejected; Consumers would see meaningless releases of Products that did not change.
- **Nerdbank.GitVersioning (`version.json` per Product)**: rejected; versions would live in files that need editing, where a tag is the single act of releasing.
