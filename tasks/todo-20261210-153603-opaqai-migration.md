# Plan: move `moisesja/net-cid` → `github.com/opaqai/net-cid` (corporate sponsorship)

Status: **PLAN — decisions recorded 2026-12-10 (§0). Release held until after the migration. Pending: maintainer runs `gh auth refresh -s admin:org` (§1.1), go-ahead for the transfer (§2), D5b version number.**
Local-only planning file (do not `git add`, per tasks/lessons.md 2026-06-10).

## Current state (audited 2026-12-10)

| Area | Finding | Migration impact |
|---|---|---|
| Target org | `OpaqAI`, Enterprise plan; you are **admin**; `opaqai/net-cid` does not exist | Direct transfer is possible, no name clash |
| Repo | Public, 0 stars, 0 forks, 3 open issues, 0 open PRs, 8 tags (`v1.0.0`–`v1.6.0`), 0 GitHub Releases | Low blast radius |
| Repo settings | No branch protection, no rulesets, no webhooks, no deploy keys, no Pages | Nothing fragile to carry over |
| Actions | Repo secret `NUGET_API_KEY` (repo-level, not env-scoped); env `nuget` with **no** protection rules; all actions are GitHub-owned (`actions/*`, `github/codeql-action`) | Secrets survive transfer (GitHub docs). Environments are **not documented** → verify |
| Security | Secret scanning + push protection ON; Dependabot security updates OFF; Dependency graph OFF (breaks `dependency-review` job); **Private vulnerability reporting OFF** although `SECURITY.md` tells reporters to use it | Fix in the new home |
| NuGet | `NetCid` owned by personal account `moisesja`; 19.5K downloads; published up to **1.6.0** | Package ID unchanged → consumers unaffected |
| Pending release | `1.6.1` is in csproj + CHANGELOG but **not tagged or published** | Ship it from the new home (see D5) |
| Hard-coded URLs | `NetCid/NetCid.csproj:15-16` (`RepositoryUrl`, `PackageProjectUrl`); `CHANGELOG.md` issue links + compare links (L121-130) | One small PR |
| Copyright | No copyright line anywhere (bare Apache-2.0 `LICENSE`, no `NOTICE`, `Authors` = "NetCid Contributors") | Depends on D3 |
| Downstream | `net-did`, `zcap-dotnet`, `didcomm-dotnet`, `personal-data-store` consume `NetCid` **by NuGet ID** | No code change needed anywhere |

## 0. Decisions (recorded 2026-12-10)

- [x] **D1 Mechanism**: GitHub **transfer**. It keeps issues, PRs, history and stars, and redirects old web/git URLs. (Recommended default; no objection.)
- [x] **D2 Names**: keep repo `net-cid`, package ID `NetCid` and namespace `NetCid`. (Recommended default; no objection.)
- [x] **D3 Copyright / IP**: **(a) stays open source as-is.**
  - The license stays Apache-2.0. Copyright stays with the authors (maintainer and contributors).
  - OpaqAI hosts and sponsors the project; it does not own the code.
  - No copyright assignment, no CLA, no `NOTICE` file.
  - Keep the existing inbound = outbound clause in `contributors.md`.
  - Add a "Sponsored by OpaqAI" line to the README.
- [x] **D4 NuGet ownership**: OpaqAI's nuget.org org becomes a **co-owner**; `moisesja` stays a co-owner.
- [x] **D5 Next release timing**: **hold the release until the migration is complete** (maintainer, 2026-12-10). Nothing is tagged or published before §7.
- [x] **D5b Version number**: **1.7.0** (maintainer, 2026-12-10). It adds a public API (`Multihash.EncodeBase58Btc`), and SemVer, which CHANGELOG.md claims to follow, makes that a MINOR bump.
- [x] **D6 Scope**: **net-cid only, as the pilot.** The sibling repos come later using this runbook.
- [x] **D7 Publishing auth**: **NuGet Trusted Publishing**, owned by the OpaqAI nuget.org org.

## 1. Pre-flight (before transfer)

- [x] 1.1 `gh auth refresh -h github.com -s admin:org` (done by maintainer).
- [x] 1.2 Checked 2026-12-10; nothing blocks:
  - no org rulesets
  - `allowed_actions=all`, `sha_pinning_required=false`
  - default workflow permissions `read`, same as the repo today; all 5 workflows declare explicit `permissions:`
  - fork-PR approval required for first-time contributors
  - no required custom properties, no org secrets or variables, no default code-security configuration

  Items reviewed:
  - [ ] Org/enterprise **rulesets**. These could block direct pushes to `main`, which you do today (e.g. `10341a6`).
  - [ ] **Allowed actions**: must allow `actions/*` and `github/codeql-action/*`, plus `NuGet/login` if D7.
  - [ ] Default `GITHUB_TOKEN` permissions. The workflows declare explicit `permissions:`, so this should be fine.
  - [ ] Approval policy for workflows from fork PRs.
  - [ ] Enterprise policy on public repos and outside collaborators.
- [x] 1.3 nuget.org: created the `OpaqAI` **organization** and added it as a co-owner of `NetCid`. Verified 2026-12-10: the package page lists the owners `moisesja` and `OpaqAI`; the search API lagged and still showed `moisesja` only. *Follow-up:* add a second OpaqAI admin to the nuget.org org.
- [ ] 1.4 List out-of-band automations bound to `moisesja/net-cid`:
  - the PR-review routine (Claude GitHub App or a scheduled cloud routine)
  - any personal-account GitHub App installs, which do **not** cover org repos
- [x] 1.5 Freeze: 0 open PRs and 0 queued or running workflows (2026-12-10); `opaqai/net-cid` still free.

## 2. Transfer (≈5 min, reversible)

- [x] 2.1 Transferred 2026-12-10 via `gh api -X POST repos/moisesja/net-cid/transfer -f new_owner=OpaqAI` (maintainer approved). Now `OpaqAI/net-cid`, public.
- [ ] 2.2 **Never** create a repo or fork named `net-cid` under `moisesja` afterwards. Doing so permanently deletes the redirects.
- [x] 2.3 Local clone: `origin` → `https://github.com/OpaqAI/net-cid.git` (kept https, as before).

## 3. Post-transfer verification (diff against "Current state")

- [x] 3.1 3 open issues, 32 issues and PRs in total, 8 tags; stars and forks 0, as before.
- [x] 3.2 Repo secret `NUGET_API_KEY` and environment `nuget` both carried over.
- [ ] 3.3 Workflows:
  - `codeql` re-run and `jcs-number-conformance` dispatched on `main`: **both green** (run 48648834971). Dependabot also ran in the new home.
  - `ci` and `security` couldn't be re-run (last runs over a month old, no `workflow_dispatch`); both validated green on PR #66.
  - **Found:** `codeql` and `jcs-number-conformance` were `disabled_inactivity`, because GitHub disables scheduled workflows after 60 days without commits (last commit 2026-09-22). This predates the move, and disabled workflows also skip push/PR triggers. Re-enabled.
- [x] 3.4 Old URLs redirect: web 301 → `OpaqAI/net-cid`; `git ls-remote` on the old URL works; the API redirects.
- [x] 3.6 **Transfer regression found and fixed:** secret scanning and push protection were *enabled* before and came across *disabled* (OpaqAI's new-repo defaults have them off). Re-enabled immediately.
- [ ] 3.5 Grant org teams or co-maintainers access (Maintain/Write) as OpaqAI wants.

## 4. Harden in the new home (repo settings) — DONE 2026-12-10 (maintainer approved)

Applied:
- Dependabot alerts on (the dependency-graph SBOM endpoint answers)
- private vulnerability reporting on
- `nuget` environment: custom policy, tag `v*` only
- ruleset "Protect main" (id 29231059) on the default branch:
  - no deletion, no force-push
  - PR required with 0 approvals
  - required checks `build-test-pack`, `vulnerability-scan` and `analyze (csharp)`, pinned to the GitHub Actions app 15368
  - bypass "always" for repo admins and org admins
- `conformance` left out (path-filtered, so it would block unrelated PRs). `dependency-review` was added to the required checks after it passed on #66.
- Dependabot security updates not enabled (not requested).

Original checklist:

- [ ] 4.1 Turn on Dependency graph (this fixes the `dependency-review` job from lessons 2026-06-09) and Dependabot alerts. Turn on Dependabot security updates if wanted.
- [ ] 4.2 Turn on **Private vulnerability reporting**. `SECURITY.md` already promises it, but it is off today.
- [ ] 4.3 Add a `main` ruleset: PR required, status checks `build-test-pack`, `vulnerability-scan`, `analyze` and `conformance`, admin bypass if you want to keep direct pushes.
- [ ] 4.4 `nuget` environment: restrict deployments to `v*` tags and optionally require reviewers. Once D7 lands there is no secret left to scope.

## 5. Content PR in the new home — **PR #66** (`feature/opaqai-migration-urls`, commit cf59630)

Done: csproj URLs, CHANGELOG links + move note, README sponsorship line, SECURITY.md link. Build 0 warnings; tests 322 passed / 1 skipped (unit) and 6 passed (integration); pack + validation OK; nuspec shows the `OpaqAI` URLs. CI all green on #66, including `dependency-review` (failing before the move) and CodeQL; mergeable (CLEAN). **Merged 2026-12-10** as merge commit f221077.

- [ ] 5.1 `NetCid/NetCid.csproj`: `RepositoryUrl` / `PackageProjectUrl` → `https://github.com/opaqai/net-cid`. No `<Copyright>`/`<Company>` change (D3a).
- [ ] 5.2 `CHANGELOG.md`: replace `moisesja/net-cid` → `opaqai/net-cid` in every link (issues + compare links L121-130). Leave `moisesja/net-did` links alone unless net-did moves too (D6). Add a 1.6.1 note: "Repository moved to github.com/opaqai/net-cid".
- [ ] 5.3 `README.md`: add a "Sponsored by OpaqAI" line (D3a).
- [ ] 5.4 `SECURITY.md`: link `https://github.com/opaqai/net-cid/security/advisories/new`, plus an OpaqAI security contact if desired.
- [x] 5.5 `contributors.md`: no change. Under D3a the existing "licensed under the repository license" clause already matches Apache-2.0 §5.
- [ ] 5.6 Verify: `dotnet build -c Release` and `dotnet pack` (package validation still pulls the `NetCid` baseline by ID, so it is unaffected). Inspect the packed `.nuspec` for the new URLs and run `grep -rn moisesja/net-cid` → expect 0 hits outside `tasks/`.

## 6. Release pipeline → Trusted Publishing — **PR #67** (`feature/opaqai-trusted-publishing`, stacked on #66, commit 3e69bc7)

Design change found during self-review: a single job with `id-token: write` would have let restore/build/test code (third-party MSBuild targets and test frameworks) mint a publish key, while the old secret reached only the push step. So `release.yml` is split:
- `build`: contents:read, no environment
- `publish`: id-token:write only, environment `nuget`, job-level tag gate; it downloads the digest-checked artifact and runs no repository code

`user: moisesja` (policy creator). Retargeted to `main` after #66 merged. A base change doesn't fire `pull_request` workflows, so the PR was closed and reopened to start its checks. All 5 checks green, mergeable (CLEAN). Blocked only on the maintainer creating the nuget.org Trusted Publishing policy (6.1) before merging.

Original checklist:

Do this only after the transfer. The policy locks to the GitHub repo and owner IDs on its first successful publish, so a policy created under `moisesja` would not match after the move.

- [ ] 6.1 On nuget.org, create a Trusted Publishing policy:
  - owner = OpaqAI org
  - Repository Owner = `opaqai`
  - Repository = `net-cid`
  - Workflow File = `release.yml`
  - Environment = `nuget`
- [ ] 6.2 Edit `release.yml`:
  - add `permissions: id-token: write` to the `publish` job
  - add `NuGet/login@v1` (`id: login`, `user: <nuget.org profile>`) **right before** the push steps, because the key expires after 1 hour
  - push with `${{ steps.login.outputs.NUGET_API_KEY }}`
  - keep the tag/version guard and the `ref_type == 'tag'` gates
  - per lessons, leave actions on major-version tags (no SHA pinning)
- [ ] 6.3 Keep `NUGET_API_KEY` as a fallback until the first OIDC publish succeeds. Then delete the secret **and revoke the personal key on nuget.org**.

## 6b. PR #67 review response (review 6289076842, 2026-12-10) — DONE in 60ea50f (maintainer approved)

Verified claims first:
- **R1 confirmed.**
  - The v1.6.0 release run (27291963966) started 16:56:13 and **failed** in "Publish NuGet Packages", yet nuget.org shows 1.6.0 published 16:56:57, *during* that step, with symbols present.
  - The first `dotnet nuget push *.nupkg` sends the adjacent `.snupkg` too, and the second `push *.snupkg` re-sent the symbols and failed the job. Run logs have expired (410), so this rests on timing plus the documented behavior (`--no-symbols`: "Doesn't push symbols (even if present)").
  - Side finding: the CHANGELOG 1.6.0 note "never published to nuget.org" is false; fix it in the 7.0 release-prep PR.
- **R2 confirmed.**
  - The Trusted Publishing doc has **"Select Scopes"**, where policy scopes allow or deny publishing new packages vs new versions of existing ones, with a glob pattern selecting the packages. My pre-merge instructions left this out.
  - The doc says the *OIDC token* is single-use ("one token, one API key"). It doesn't say the key is, and our push uses the key for two uploads, so "single-use … API key" is wrong.
- **R3 valid.** A re-run uses the tag's original commit, so reverting #67 only helps future tags.
- A probe of `api/v2/symbolpackage/<id>/<ver>` returns 302 even for nonexistent versions, so it is useless as a symbols check. Rely on the package page and owner email instead.

Changes (one follow-up commit on `feature/opaqai-trusted-publishing`):
- [x] R1 `release.yml`: drop the second `dotnet nuget push artifacts/*.snupkg`. The single `push artifacts/*.nupkg` publishes the package, then its adjacent `.snupkg`.
  - Why not `--no-symbols` plus an explicit snupkg push: pushing a lone `.snupkg` is only documented for `nuget push`, not `dotnet nuget push`, and the paired push is what actually published 1.6.0's symbols.
  - Keep no `--skip-duplicate`. Update the step comment.
- [x] R2 wording: CHANGELOG + `release.yml` comment → "the OIDC token can be exchanged once, for a temporary API key valid for one hour". README: state the policy is scoped to `NetCid` / new versions only. PR body: add scope = new versions of existing packages only, glob = `NetCid` exactly.
- [x] R3 README "If a release fails" (durable) + PR body rollout:
  - (a) Login or push rejected and nothing landed: fix the policy, then **Re-run failed jobs**. That re-runs `publish` only, at the tag's commit, with the same artifact. A revert does not affect that tag.
  - (b) Package landed but the job is red: don't re-run (duplicate version → 409). Check symbols on the package page / owner email, allowing about 15 minutes for validation. If they're missing, push only the `.snupkg` from the run's `packages` artifact with a temporary `NetCid`-scoped key, then revoke it.
- [x] Verify: YAML parse plus a step listing; grep finds no "single-use" claim about the key; CI on the PR.
- [x] Reply on the PR with how each point was resolved (issuecomment-7602093609). PR body rewritten: stacking note removed; scope and glob instructions plus rollout/recovery added.
- Suggestion only, not in scope: a tag ruleset limiting who can create `v*` tags. Pushing a tag is what unlocks the publish job.

## 7. First release from the new home (1.7.0 if D5 is confirmed, otherwise 1.6.1)

Unreleased contents since `v1.6.0`:
- the new public `Multihash.EncodeBase58Btc` (a 2-line wrapper)
- XML-doc, README and example updates (#62)
- Dependabot bumps of Actions versions (CI only; not in the package)

- [x] 7.0 Release-prep PR **#68** (`feature/release-1.7.0`, 04af761; build/tests/pack green locally; dry-run merge with #67 clean) (also: correct the false CHANGELOG 1.6.0 note "never published to nuget.org"; 1.6.0 was published at 2026-06-10 16:56:57 even though its release run went red):
  - `<Version>` 1.6.1 → 1.7.0
  - CHANGELOG heading, date (currently 2026-07-12) and compare links
  - per the #49 checklist, which was missed after 1.6.0 shipped: `PackageValidationBaselineVersion` 1.5.0 → **1.6.0**, and clear `CompatibilitySuppressions.xml` (its only entry is the 1.5→1.6 break)
  - verify with `dotnet pack`
- [ ] 7.1 Tag `v1.7.0` once the §5, §6 and 7.0 PRs are merged. The release workflow validates the whole chain.
- [ ] 7.2 On nuget.org, confirm the release shows project/repo URL `opaqai/net-cid`, the owners include OpaqAI, and SourceLink resolves (NuGet Package Explorer health check).
- [ ] 7.3 Per #49: bump `PackageValidationBaselineVersion` to the version just shipped.

## 8. Follow-through

- [ ] 8.1 Re-point the PR-review routine and automations (from 1.4) to `opaqai/net-cid`. Install the Claude GitHub App on the OpaqAI org if it is used.
- [ ] 8.2 Optional: update cross-links in net-did/zcap-dotnet/didcomm-dotnet docs (redirects cover them meanwhile).
- [ ] 8.3 Optional, after a quiet period: remove `moisesja` as NuGet co-owner (D4).
- [ ] 8.4 Later, outside this pilot (D6): repeat §1-§8 per sibling repo, moving the leaf dependency first (net-did → zcap-dotnet → didcomm-dotnet). Fold in lessons from this run first.

## Lessons for the sibling-repo runbook (8.4)

- After the transfer, re-check `security_and_analysis`: OpaqAI's new-repo defaults silently turned **off** secret scanning and push protection on net-cid.
- Check the workflow list for `disabled_inactivity`. GitHub disables scheduled workflows after 60 quiet days, and a disabled workflow also skips push/PR triggers.
- Runs older than about a month can't be re-run. Workflows without `workflow_dispatch` only get exercised by the first PR.
- Trusted Publishing: never put `id-token: write` on a job that also restores, builds or tests. Split into build (no id-token) and publish (download artifact + login + push).
- Required checks: leave out path-filtered jobs, and jobs that are red for a settings reason, until proven green.

## Rollback

- GitHub: an org owner can transfer the repo back to `moisesja`, and the redirects re-point.
- NuGet ownership is additive.
- Trusted Publishing keeps the API-key fallback until it is proven (6.3).
- No step deletes data before its replacement has been verified.

## Risks

1. Org or enterprise Actions policy blocks CI or release. Mitigated by 1.2 and 3.3.
2. A release-credential gap during the D7 cutover. Mitigated by 6.3.
3. Unclear IP terms for the corporate sponsor. Settled by D3 before announcing.

## Review

_(fill in after execution)_
