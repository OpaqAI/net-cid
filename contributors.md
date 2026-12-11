# Contributing to NetCid

Thanks for helping improve `NetCid`. This guide captures contribution patterns used by successful open source projects: small focused changes, reproducible verification, and clear review context.

## Project Priorities

Keep these priorities in mind when proposing changes:

- Spec correctness first (`multiformats/cid` behavior and compatibility).
- Stable, predictable public APIs.
- Security-conscious input handling and validation.
- High signal changes with minimal unrelated churn.

## Ways to Contribute

- Fix bugs or edge-case parsing/encoding issues.
- Add or improve tests (unit and integration).
- Improve docs and examples in `README.md` and `examples/README.md`.
- Improve developer tooling, CI reliability, or release quality.

## Before You Start

1. Check existing issues and PRs to avoid duplicated work.
2. For larger changes (API shape, behavioral shifts, architecture), open an issue first and align on direction.
3. Prefer one logical change per PR. Small PRs get reviewed and merged faster.

## Local Setup

Prerequisite: .NET SDK compatible with the repo (`net10.0`).

```bash
dotnet restore NetCid.sln
dotnet build NetCid.sln -c Release
dotnet test NetCid.Tests/NetCid.Tests.csproj -c Release
dotnet test NetCid.IntegrationTests/NetCid.IntegrationTests.csproj -c Release
```

If your change affects examples, also run:

```bash
dotnet run --project examples/cid-interface/CidInterfaceExample.csproj -c Release
dotnet run --project examples/multicodec-interface/MulticodecInterfaceExample.csproj -c Release
dotnet run --project examples/multihash-interface/MultihashInterfaceExample.csproj -c Release
dotnet run --project examples/block-interface/BlockInterfaceExample.csproj -c Release
```

## Bumping NuGet package versions

All package versions live in `Directory.Packages.props` (NuGet Central Package Management). Do not add `Version="..."` back onto `<PackageReference>` entries — that's an error under CPM.

CI restores in locked mode. The workflows run `dotnet restore NetCid.sln --locked-mode`, and the `aot-smoke` job publishes with `-p:RestoreLockedMode=true`. Locked mode fails with `NU1004` if a `Directory.Packages.props` version no longer matches the `requested` version recorded in a committed `packages.lock.json`.

Locked mode does not re-check `resolved` versions. It accepts any resolved version that satisfies the requested range, provided the content hash matches. So the `ci` and `release` workflows also run `dotnet restore NetCid.sln --force-evaluate` and fail if any committed lock file differs from that fresh resolution.

Locked mode is deliberately not set in `Directory.Packages.props`, so a plain local `dotnet restore` rewrites any lock file that has drifted. Commit those changes.

To check your lock files the way CI does, start from a clean checkout, or stage the lock-file changes you intend to commit, then run:

```bash
dotnet restore NetCid.sln --locked-mode
dotnet restore NetCid.sln --force-evaluate
git diff --exit-code -- '*packages.lock.json'
```

The locked restore catches a props version that no longer matches a lock file. The re-resolution and the diff catch a `resolved` version that differs from a fresh resolution, which the locked restore alone accepts. `git diff` compares against the index, so unstaged lock-file edits would be overwritten and compared against themselves.

To bump a package version:

1. Edit `Directory.Packages.props` and change the `Version` attribute on the relevant `<PackageVersion>` entry.
2. Regenerate every project's lock file in one pass:
   ```bash
   dotnet restore NetCid.sln --force-evaluate
   ```
3. Inspect the diff across all 10 `packages.lock.json` files (library + 2 test projects + 7 examples). Surprising transitive additions or version flips deserve scrutiny.
4. Commit `Directory.Packages.props` and all changed lock files together.

If CI fails with `NU1004`, or the "Verify lock files match a fresh resolution" step fails, the lock files drifted. Re-run `--force-evaluate` and commit the result.

### Dependabot

`.github/dependabot.yml` is configured to open weekly PRs against the NuGet ecosystem (and GitHub Actions versions). Test-tooling bumps (`xunit*`, `Microsoft.NET.Test.Sdk`, `coverlet.*`) are grouped into a single PR. Dependabot regenerates the affected lock files and commits them in the same PR.

Do not add `<RestoreLockedMode>true</RestoreLockedMode>` to `Directory.Packages.props` or any project file. Dependabot changes a version and then restores, and in locked mode that restore fails with `NU1004`. Dependabot then drops the update silently, and the run still reports success. From June to December 2026 no NuGet update PR was opened for this reason ([#24](https://github.com/OpaqAI/net-cid/issues/24)). The `ci` workflow's "Check that build files do not force locked mode" step fails if any project evaluates `RestoreLockedMode` to `true`.

### Known review gap

`actions/dependency-review-action` does not parse `Directory.Packages.props` or `packages.lock.json` — its NuGet manifest list is limited to `.csproj`, `.nuspec`, and `packages.config`. Transitive dependency changes that surface only in `packages.lock.json` will land without dependency-review findings. Reviewers should diff lock files by eye on any version bump until GitHub's dependency graph adds CPM support.

## Engineering Standards

- Follow existing style and naming conventions in `NetCid/`.
- Preserve or improve test coverage for changed behavior.
- Keep parsing and decode paths defensive against malformed input.
- Avoid silent behavioral changes; document intentional changes clearly in the PR.
- Keep commits and diffs focused. Do not mix refactors with unrelated fixes.

## Pull Request Checklist

Before opening or requesting review, confirm:

- [ ] The change is scoped to one clear problem.
- [ ] Relevant tests were added/updated and pass locally.
- [ ] Existing tests still pass in Release mode.
- [ ] Documentation/examples were updated if public behavior changed.
- [ ] Security-sensitive changes were reviewed for abuse cases and input limits.
- [ ] The PR description explains: problem, approach, risks, and verification steps.

## Commit and PR Quality Tips

Use commit messages that are short, specific, and imperative, for example:

- `Fix CIDv1 base32 parsing for uppercase prefix`
- `Add integration coverage for CID binary round-trip`
- `Document multibase behavior for CIDv0 vs CIDv1`

Strong PRs usually include:

- Linked issue or clear problem statement.
- Why this approach was chosen (especially for tradeoffs).
- Exact verification commands and results.

## Security Reporting

For suspected vulnerabilities, follow `SECURITY.md`. Do not post exploit details in public issues.

## License

By contributing, you agree that your contributions are licensed under the repository license (`LICENSE`).
