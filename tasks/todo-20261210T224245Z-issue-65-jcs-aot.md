# Issue #65 — JcsCanonicalizer JsonNode overloads reflection-free (local only, do not commit)

Plan: /Users/moises/.claude/plans/streamed-bouncing-wreath-of-b10c7c54-12b0-472b-a3ae-44127d6f4b06.md (approved 2026-12-10)

- [x] 0. Re-sync origin/main; branch feature/issue-65-jcs-aot-safe-node-overloads
- [x] 1. JcsCanonicalizer.cs: WriteTo + JsonDocument.Parse; DocumentOptions; comments; remarks
- [x] 2. NetCid.csproj: IsTrimmable AssemblyMetadata + comment
- [x] 3. NetCid.AotSmokeTest project (not in sln, no lock file)
- [x] 4. ci.yml aot-smoke job
- [x] 5. Unit tests (own JsonTypeInfo, node==element theory, deep CLR value)
- [x] 6. CHANGELOG / README / ARCHITECTURE
- [x] 7. tasks/lessons.md
- [x] 8. Verify (build, tests, pack, AOT publish+run, mutation check, fuzz rerun, example)
- [x] 9. PR #69 (c2a8296 + e7305fa), #68 commented, adversarial review done and fixed, CI green on e7305fa

## Review

- Fix: SerializeToDocument -> JsonNode.WriteTo + JsonDocument.Parse(MaxDepth 65). Bytes identical to 1.6.0 for parsed/primitive nodes (0/40,000 fuzz diffs; 45 extra depth-62..64 leaf cases identical).
- Intended diffs (CLR-object JsonValue only): own JsonTypeInfo honored (camelCase); CLR values summing to depth >= 64 now JcsFormatException.
- Not IsAotCompatible (ILLink.Tasks lock coupling: 10.0.0 local vs 10.0.16 CI). Explicit AssemblyMetadata IsTrimmable + IsAotCompatible instead (IsAotCompatible added because ILLink emits both).
- Smoke project roots all of NetCid (TrimmerRootAssembly) — proven by unreached-reflection mutant failing the publish.
- Mutation: SerializeToDocument restored -> 1 unit test red + AOT publish IL2026/IL3050.
- Verified: locked restore, 0 warnings, 330 unit (1 skip) + 6 integration, pack vs 1.5.0 (+suppressions) and vs 1.6.0 (none), jcs example, merge-tree with #68 clean.
- Follow-ups (not done): NotSupportedException leak for unsupported CLR members (pre-existing in 1.6.0); add aot-smoke to required checks; local SDK 10.0.100 is out of patch (ILCompiler 10.0.0 advisory NU1903).
- Adversarial review: F1/F2 (new: IOE leak when a duplicate-name object stopped ValidateNode) + F3 (pre-existing 1.6.0 fail-open via PropertyNameCaseInsensitive collisions -> lone surrogate written as U+FFFD). Fixed in e7305fa: per-object skip in ValidateNode + IOE->JcsFormatException at the write step. 8 regression tests (red before; 4 red without the IOE mapping). Review harness: 219 inputs vs 1.6.0 -> only JcsFormatException, no byte changes except the closed fail-open. Side effect: IOE thrown by a CLR value's own getter is now wrapped as JcsFormatException (inner preserved).
