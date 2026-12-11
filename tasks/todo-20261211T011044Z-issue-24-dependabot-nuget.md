# Issue #24: Pin GitHub Actions to SHAs; add Dependabot

Status: **PR #70 open, CI green (dd87ee3, a4d90c7, 3d7e3de). Awaiting merge + V4.** Local-only planning file (do not `git add`, per tasks/lessons.md 2026-06-10).

## Findings (verified 2026-12-10/11)

**SHA-pinning half: declined, not doing.**
- tasks/lessons.md 2026-06-09: the maintainer reverted the pins ("Don't change them").
- Migration plan §6.2 reapplied that decision to `NuGet/login@v1`.
- The issue carries the `wontfix` label.

**Dependabot half: configured but half broken.**
- `.github/dependabot.yml` has existed since 10ebdc7 (2026-06-07): `nuget` + `github-actions`, weekly.
- `github-actions` works: 9 PRs, the last one #64.
- `nuget` has **never opened a PR**, although `dotnet list package --outdated` shows 5 outdated packages:

  | Package | Current | Latest | Where |
  |---|---|---|---|
  | `SimpleBase` | 5.6.0 | 5.6.4 | the shipped library |
  | `coverlet.collector` | 6.0.4 | 10.1.1 | test projects |
  | `Microsoft.NET.Test.Sdk` | 17.14.1 | 18.13.0 | test projects |
  | `xunit.runner.visualstudio` | 3.1.5 | 4.0.2 | test projects |
  | `xunit.v3` | 3.2.2 | 4.0.4 | test projects |

- The acceptance criterion "Dependabot opening update PRs for both ecosystems" is **not met**.

**Root cause (Dependabot run 48648699646, log in the scratchpad):**
1. The updater edits `Directory.Packages.props`.
2. It re-runs project discovery with a plain restore.
3. The props-level `RestoreLockedMode=true` makes that restore fail with `NU1004` ("lock file is inconsistent").
4. The updater logs "Unable to find final project discovery" and drops the update.
5. The job still reports **success**, so this has failed silently every week since June, for every package (SimpleBase included).

**Local repro** (scratch clone, SimpleBase bumped in the props file):
- A plain `dotnet restore` fails with `NU1004`.
- `--force-evaluate`, `-p:RestoreForceEvaluate=true` and `-p:RestoreLockedMode=false` all succeed and regenerate the lock file.
- So the manual bump procedure in contributors.md works. Dependabot can't pass any of these flags.

**What the props flag actually buys:** all 5 workflows (ci, codeql, jcs-conformance, release, security) already run `dotnet restore NetCid.sln --locked-mode`. The props flag adds enforcement only for local and IDE restores. That is the "plain restore fails on drift" friction that 10ebdc7 introduced.

## Fix

- [x] 0. Re-fetch `origin/main` and branch `feature/issue-24-dependabot-nuget` from it.
- [x] 1. `Directory.Packages.props`: remove `<RestoreLockedMode>true</RestoreLockedMode>`.
  - Keep `RestorePackagesWithLockFile`, so lock files are still generated and committed.
  - Add a short XML comment: locked mode is enforced by `--locked-mode` in every workflow, and is not set here because Dependabot's restore can't override it.
- [x] 2. `contributors.md`, section "Bumping NuGet package versions":
  - State that CI enforces locked mode with `--locked-mode`. A local restore regenerates lock files on drift, so commit them.
  - Suggest `dotnet restore NetCid.sln --locked-mode` to mirror CI.
  - Keep the `--force-evaluate` step, which still works.
  - Fix the Dependabot paragraph: why the props file must not set locked mode, so nobody re-adds it.
  - Same section: drop the stale `@v4` from `actions/dependency-review-action` (it is v5 now).
- [x] 3. `NetCid.AotSmokeTest.csproj` keeps `<RestoreLockedMode>false</RestoreLockedMode>`. It is now redundant but harmless, and it documents that the project has no lock file. No edit (minimal impact).
- [x] 4. No CHANGELOG entry. The package is unchanged, and leaving it out avoids conflicting with release PR #68, which rewrites the CHANGELOG head.

## Verification

- [x] V1, local, in a scratch clone with the fix:
  - Bump SimpleBase, then run a plain `dotnet restore NetCid.sln`: expect exit 0 and a regenerated lock file. Then `--locked-mode` passes.
  - **Negative check:** bump the props file but keep the old lock file, then `dotnet restore NetCid.sln --locked-mode`: must still fail with `NU1004`, so CI and release still catch drift.
  - Build plus unit and integration tests on the fixed tree.
- [ ] V2 (BLOCKED: Docker Desktop VM disk full while pulling the updater image; never ran), Dependabot CLI (the official `dependabot/cli` release binary in the scratchpad, run under the existing Docker Desktop):
  - Run `dependabot update nuget OpaqAI/net-cid --local <clone>` against the **unfixed** tree: expect no PR output (reproduces the bug).
  - Run it against the **fixed** tree: expect `create_pull_request` output that touches `Directory.Packages.props` **and** `packages.lock.json`.
  - Cost: about 30 MB for the CLI plus a few GB for the nuget updater image.
- [x] V3: CI green on the PR.
- [x] Adversarial check: one time-boxed subagent, run **in parallel with CI** (pacing feedback). This change loosens a control that the PR #29 review added, so it focuses on whether any CI or release path can now restore a graph that isn't locked.
- [ ] V4, after merge: trigger Dependabot (Insights → Dependency graph → Dependabot → "Check for updates", or wait for the Saturday 2026-12-12 run). Confirm that `nuget` PRs open: SimpleBase, plus the grouped test-tooling PR. That is #24's acceptance criterion.
  - Expect the test-tooling group to bring **major** bumps (xunit.v3 4.x, coverlet 10.x, Test.Sdk 18.x). CI on that Dependabot PR will show whether they need work. That is outside this PR's scope.

## Issue handling (proposed)

- PR body: "Closes #24". Explain that the Dependabot half is fixed, and that SHA pinning is declined by maintainer preference (major-version tags, bumped by Dependabot).
- Labels: leave them as they are (the maintainer's call).

## Review

- **dd87ee3**: removed the props-level `RestoreLockedMode` and rewrote the contributors.md lock-file section.
- **Adversarial review** (one subagent, run in parallel with CI) found:
  - F1, NEW: the `aot-smoke` publish restored NetCid unlocked. This regression was mine. Reproduced and fixed with `-p:RestoreLockedMode=true`.
  - F2, NEW: `dotnet list package --vulnerable` restores implicitly, now unlocked. Fixed with `--no-restore`. Verified the step still fails closed with no assets, and still reports Newtonsoft.Json 12.0.1.
  - F3, NEW: the AOT csproj comment "RID-less locked restore" became false. The F1 fix makes it true again.
  - F4, PRE-EXISTING: locked mode accepts any in-range `resolved` version with a matching hash. Reproduced by repinning SimpleBase to 5.6.4 in all 10 lock files. Added a fresh-resolution gate to the ci and release build jobs. It fails on the attacked tree, passes on the clean tree, and passed on CI with SDK 10.0.116.
  - F5 and F6: doc wording fixed.
- **a4d90c7** contains all of the above. CI is all green (build-test-pack, aot-smoke, vulnerability-scan, dependency-review, CodeQL).
- **3d7e3de** adds lessons to tasks/lessons.md (tracked).
- My own probe mistakes, all caught before they produced wrong conclusions: a patch file not written because a blocked command never ran; a negative test masked by the no-op cache; the wrong hash source; an uncommitted attack compared against the index. All are recorded in lessons.md.
- **Open:**
  - V2 never ran: the Docker VM disk is full (build cache about 15.7 GB reclaimable). Pruning it needs the maintainer's OK.
  - V4 after merge: confirm the nuget Dependabot PRs open and pass the new gate.
