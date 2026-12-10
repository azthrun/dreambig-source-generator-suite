# Root MIT LICENSE

## Goal

Give the repository itself a license (#11). Packages already declare `PackageLicenseExpression` MIT (#4), but GitHub showed no license because the repo root had no `LICENSE` file.

## Done

- Added a root `LICENSE` with the standard MIT text (SPDX `MIT`).

## Decisions

- Copyright line is `Copyright (c) Terry Chen`, the exact expansion of `Copyright` in `build/Attributes.props` (`Copyright (c) $(Authors)`), so the repo license and the package metadata say the same thing.
- No year in the copyright line: the props value carries none, and matching it was the ticket's requirement. A year is optional for the notice; adding one would make the two drift.
- Kept the file out of the packages: they declare the license by expression, and NuGet rejects packing both `PackageLicenseExpression` and `PackageLicenseFile`.

## Follow-ups

- None.
