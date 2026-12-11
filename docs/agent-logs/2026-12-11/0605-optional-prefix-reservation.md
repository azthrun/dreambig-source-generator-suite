# Make the nuget.org prefix reservation optional

## Goal

The maintainer does not plan to reserve the `DreamBig.` package ID prefix on nuget.org. The maintainer setup and releasing docs treated it as required before the first release tag; make it optional and keep the remaining steps self-contained.

## Done

- `docs/maintainer-setup.md`: the intro requires only the Trusted Publishing policy before the first tag. Step 2 is titled optional and states the risks of skipping it and how to lower them. Step 3 no longer assumes a prefix owner. Step 4 says where to find the nuget.org username instead of pointing at step 2.2.
- `docs/releasing.md`: the once-per-repo list points at steps 3-4 and notes that step 2 is optional.

## Decisions

- The prefix is not needed for publishing: Trusted Publishing and `NuGet/login` work without it, and the policy's `DreamBig.*` glob only scopes the policy to the account's own packages.
- Risks recorded rather than hidden: another account could take a `DreamBig.<Product>` ID before that Product's first release, and look-alike packages carry no verified mark. Suggested mitigation: publish each Product early (a prerelease is enough). nuget.org can still reserve the prefix later for IDs the account already owns.

## Open follow-ups

- None.
