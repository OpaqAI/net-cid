# Issue #50: Record the assembly strong-naming decision

Status: **Approved 2026-12-10; implemented in PR #71 (3792007, c6170c7).** Local-only planning file (do not `git add`, per tasks/lessons.md 2026-06-10).

## The decision to approve

**Keep `NetCid` unsigned (not strong-named).** This is the issue's recommendation, and the evidence below supports it. Approving this plan records that decision. If you want signing instead, say so and I'll re-plan.

## Findings (verified 2026-12-10, scratch probes in the session scratchpad)

| # | Fact | How verified |
|---|---|---|
| F1 | Every published release, 1.0.0 through 1.6.0, targets only `net10.0` and is unsigned (`PublicKeyToken=null`). So is a build of `origin/main`. | `AssemblyName.GetAssemblyName` on each cached nupkg dll and on a fresh build |
| F2 | **The issue's "one-way door" premise holds only partly on .NET 10** (narrowed after the PR #71 review: binding survives, but `AssemblyQualifiedName` and `Assembly.FullName` change, so consumers that store exact identities may need to migrate them). The binder ignores the public key token. An app compiled against unsigned NetCid ran against a signed build, and the reverse. `Assembly.Load` with a made-up token also resolved. The identity change breaks consumers only on .NET Framework, which can't reference a `net10.0` package. | 4 swap scenarios with a baseline run; all produced the same CID |
| F3 | A strong-named `net10.0` consumer of unsigned NetCid gets **CS8002** (a warning) on SDK 10.0.100. SDK 10.0.404 suppresses it by default for .NETCoreApp targets. Its Roslyn targets add `NoWarn 8002` with the comment "CS8002 is not relevant when targeting .NET Core because it ignores strong naming". | Clean builds under each SDK (global.json). Positive control: a signed netstandard2.0 or net48 project warns on both SDKs. |
| F4 | `SimpleBase` (the only runtime dependency) **is** strong-named (`eb1df8ff9aee2c6f`). So a "dependency is unsigned" argument would be false, and it is **not** used. | identity probe |
| F5 | Signing would require a key pair, and `InternalsVisibleTo NetCid.Tests` would have to carry the full public key (otherwise CS1726), which in turn means signing the test project. Package validation does **not** block it: a signed pack against the unsigned 1.5.0 baseline passed. | signed build and pack of a scratch copy |
| F6 | Microsoft guidance (library page updated 2026-03-24) says "Strong naming has no impact on modern .NET runtimes. If your library only targets modern .NET, then you don't need to strong name your assemblies." On .NET 5+ the runtime never validates the signature and doesn't use the strong name for binding. Strong-name if you target .NET Framework or .NET Standard, and then sign every TFM. | learn.microsoft.com, library-guidance/strong-naming and assembly/strong-named |

Probe pitfall (fixed before relying on the result): the first 10.0.100 CS8002 run compiled against a **signed** NetCid that an earlier swap scenario had copied into `out/`, so it wrongly showed 0 warnings. The rerun from a clean folder is the one recorded in F3.

## Plan

- [ ] 0. `git fetch origin`. Branch `feature/issue-50-strong-naming-decision` from the latest `origin/main`. Re-read the three target files after syncing.
- [ ] 1. `ARCHITECTURE.md` → **Design Decisions**: new subsection `### Assembly Signing (Strong Naming)`, the canonical record:
  - the decision, with a link to #50;
  - why: net10.0-only, so no runtime effect (F2, F6), consumers lose nothing (F3 and the CS8002 suppression hint), and the ongoing cost (F5);
  - reversibility: identity changes, but nothing breaks on .NET 10 (F2);
  - revisit triggers: adding a .NET Standard or .NET Framework target (decide before it first ships, then sign all TFMs), or a consumer with a concrete strong-name requirement.
- [ ] 2. `SECURITY_AUDIT.md` → "Notes and residual risk (non-finding)": one bullet. Dated as a 2026-12-10 decision so it doesn't read as part of the June audit. Strong naming isn't a security control on .NET 5+ (the signature is never validated). Link to the ARCHITECTURE section.
- [ ] 3. `CHANGELOG.md` → the pending release section (`[1.6.1]`, which PR #68 renames to `[1.7.0]`) → `### Changed`: a one-line "documentation only" entry. The package stays unsigned like every earlier release, and the CS8002 note is included.
- [ ] 4. Verify:
  - every factual sentence maps to F1–F6;
  - the anchor `ARCHITECTURE.md#assembly-signing-strong-naming` resolves;
  - `git merge-tree` against PR #68's head is conflict-free (it also edits CHANGELOG `### Changed`);
  - `NetCid.csproj` and other code are untouched (acceptance criterion 2).
- [ ] 5. Commit and push, then open a PR (`Closes #50`).
- [ ] 6. Add a review section here. Add 2 short lessons to `tasks/lessons.md`: a runtime-specific premise (.NET Framework vs .NET 10) must be verified on the real target runtime; a probe that swaps files into an `out/` folder can contaminate later builds.

## Out of scope / deliberately not done

- **No `NetCid.csproj` comment.** The issue says "no code change beyond the doc note", and PR #68 edits the same file. ARCHITECTURE "Design Decisions" is where the repo already records choices like this.
- **No adversarial subagent.** This is a docs-only change, which the 2026-06-10 pacing lesson exempts. Each claim is backed by a probe with a positive control instead. Say so if you want an independent fact-check anyway.
- README and `contributors.md` are unchanged.

## Review

- Steps 0–6 done. `origin/main` had moved to b984194 ("Pull request plans", tasks/ only) by implementation time; branched from it.
- PR #71: `ARCHITECTURE.md` +15 lines (new "Assembly Signing (Strong Naming)" section), `SECURITY_AUDIT.md` +1 bullet, `CHANGELOG.md` +1 line. No code or project files changed.
- Verified: `git merge-tree` against PR #68's head (04af761) is clean, and the entry lands under `[1.7.0]` → `### Changed`. The anchor `#assembly-signing-strong-naming` is present in GitHub's rendering of the branch (`id="user-content-assembly-signing-strong-naming"`).
- Two lessons added to `tasks/lessons.md` (c6170c7).
- Open question for the maintainer: b984194 commits `tasks/todo-*` plan files, which contradicts the 2026-06-10 lesson that they stay local. This plan file is still uncommitted pending that call.
