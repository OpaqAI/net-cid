# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.8.0] - 2027-01-01

### Added

- `Multicodec.MlKem1024Pub` (`mlkem-1024-pub`, `0x120d`) and `Multicodec.MlDsa87Pub` (`mldsa-87-pub`, `0x1212`), the public-key codecs for ML-KEM-1024 (FIPS 203) and ML-DSA-87 (FIPS 204). Both have status `draft` in the multicodec registry, like NetCid's other key-type codecs ([#74](https://github.com/OpaqAI/net-cid/issues/74)).
- `Multikey` encodes and decodes both as `publicKeyMultibase` values. The raw key must be exactly 1568 or 2592 bytes. `Multikey` checks the codec, multibase and length only; whether the bytes are a valid key, including the FIPS 203 modulus check, is for the cryptographic library to decide. The two use different multibases, and decoding accepts only the one listed ([#74](https://github.com/OpaqAI/net-cid/issues/74)):
  - **ML-DSA-87 uses base64url (`u`)**, 3,460 characters. The [did:key specification](https://w3c-ccg.github.io/did-key-spec/) requires this and rejects the base58btc form.
  - **ML-KEM-1024 uses base58btc (`z`)**, 2,145 characters, as the [ToIP key conventions](https://github.com/trustoverip/dtgwg-trust-tasks-tf/blob/main/specs/keys/_shared/0.6/CONVENTIONS.md) require. Neither the W3C nor did:key has defined a form for this key yet ([w3c/cid#179](https://github.com/w3c/cid/issues/179)), so do not publish it as a `did:key`. If they choose base64url, NetCid will have to change.

  Both fit the default `Multibase.DefaultMaxInputLength` of 4,096, which is unchanged.

### Changed

- `Multikey.Encode` and `Multikey.TryDecode` used to refuse codecs `0x120d` and `0x1212`, and now accept them in the forms above. For ML-DSA-87 that means `Encode` can return text starting with `u`, not only `z`. Code that treats a successful decode as "one of the key types I support" should check the returned codec ([#74](https://github.com/OpaqAI/net-cid/issues/74)).
- Package validation baseline raised from `1.6.0` to `1.7.0`, the last published version, so `dotnet pack` now guards the entire 1.7.0 public API. 1.8.0 only adds API and passes with no suppressions ([#49](https://github.com/OpaqAI/net-cid/issues/49)).

## [1.7.0] - 2026-12-10

This release was staged as 1.6.1 until it shipped. It is numbered 1.7.0 because `Multihash.EncodeBase58Btc` is new public API, a MINOR change under Semantic Versioning.

### Added

- `Multihash.EncodeBase58Btc(hashFunctionCode, digest, includeMultibasePrefix)` — encodes a digest as a complete multihash (`varint(code) ‖ varint(digestLength) ‖ digest`) and renders it as base58btc text in one call. The multibase flag is deliberately required (no default) so bare-vs-`z`-multibase intent is explicit at every call site; no decode counterpart is provided because a bare base58btc string can itself begin with `z`, making an accept-either decoder ambiguous — compose `Multibase.DecodeBase58Btc`/`Multibase.Decode` with `Multihash.Decode` instead. Known-answer tests pin the `varint(code) ‖ varint(len) ‖ digest` wire shape and the bare (`Qm…`) vs multibase (`zQm…`) text forms ([#62](https://github.com/OpaqAI/net-cid/issues/62)).
- The NetCid assembly now carries the `IsTrimmable` and `IsAotCompatible` assembly metadata that `<IsAotCompatible>` would add. The project sets the metadata directly instead of setting `<IsAotCompatible>`, because that property adds an implicit `Microsoft.NET.ILLink.Tasks` package whose version follows the SDK patch and would break the locked-mode restore whenever the local and CI SDKs differ. A new `aot-smoke` CI job enforces the claim: it publishes the new `NetCid.AotSmokeTest` app with native AOT, fails on any trim or AOT warning (IL2xxx/IL3xxx) in NetCid, and runs the binary against known-answer canonical bytes with reflection-based serialization disabled ([#65](https://github.com/OpaqAI/net-cid/issues/65)).

### Changed

- Package validation baseline raised from `1.5.0` to `1.6.0`, the last published version, so `dotnet pack` now guards the entire 1.6.0 public API. `NetCid/CompatibilitySuppressions.xml` was removed: its only entry excused the 1.5→1.6 `Cid.FromCanonicalJson` break, and package validation fails on suppressions the new baseline no longer needs. Against `1.6.0`, 1.7.0 only adds API and passes with no suppressions ([#49](https://github.com/OpaqAI/net-cid/issues/49)).
- The repository moved from `github.com/moisesja/net-cid` to [`github.com/OpaqAI/net-cid`](https://github.com/OpaqAI/net-cid), sponsored by OpaqAI. The package's `RepositoryUrl` / `PackageProjectUrl` (and therefore its SourceLink and nuget.org project links) now point to the new location, and changelog links were updated. Old GitHub URLs redirect. Nothing else changes: the package ID, namespaces, public API and Apache-2.0 license are unchanged, and copyright stays with the project's authors.
- Documentation-only hardening against multicodec/multihash misuse (no behavioral changes, no deprecations): XML docs on `Multibase.Encode`/`EncodeBase58Btc`/`DecodeBase58Btc` now call out the opposite `includePrefix` defaults and the bare-vs-multibase distinction; `Multicodec.Prefix` docs state its output is multicodec-tagged data, not a multihash (33 vs 34 bytes for SHA-256), and route digest callers to `Multihash` and key callers to `Multikey`; README gained a "Multihash vs Multicodec.Prefix, and bare vs multibase base58btc" section with the known-answer vector; the multihash and multibase examples demonstrate the distinction. Prompted by the did:webvh SCID misuse in [net-did#95](https://github.com/moisesja/net-did/issues/95) ([#62](https://github.com/OpaqAI/net-cid/issues/62)).
- A `JsonValue` wrapping a CLR object (`JsonValue.Create(someObject, …)`) is now canonicalized exactly as `node.ToJsonString()` writes it: with the `JsonTypeInfo` the value was created with, including its naming policy and converters. Before, `JcsCanonicalizer` re-resolved the type through default reflection metadata, so a value created from, for example, a camelCase source-generated context canonicalized as `{"Amount":2.5}` instead of `{"amount":2.5}`. Canonical bytes, and therefore CIDs, change only for such values created with non-default metadata; parsed JSON and nodes built from primitives are byte-identical to 1.6.0. Because that metadata's own depth limit (64 by default) counts the depth at which the value sits, a CLR-object value nested within a few levels of the 64-level limit now throws `JcsFormatException` instead of canonicalizing. A converter that writes raw JSON containing an escaped unpaired surrogate is rejected with `JcsFormatException` ([#65](https://github.com/OpaqAI/net-cid/issues/65)).
- `JcsCanonicalizer` lets `ObjectDisposedException` through when it is given a `JsonElement`, directly or wrapped in a `JsonValue`, whose `JsonDocument` has already been disposed. It used to report a `JcsFormatException` claiming an unpaired surrogate. Decoding failures are now translated where each string or member name is read, which also lets an exception thrown by a caller-supplied `IBufferWriter<byte>` reach the caller unchanged ([#69](https://github.com/OpaqAI/net-cid/pull/69)).
- Canonicalizing JSON objects allocates less on both overloads. Each member name is decoded once into an exactly sized array, instead of on every sort comparison. For example, 10,000 single-member objects now take about 1.06 MB per call instead of 1.78 MB, and a 1,000-member object about 0.12 MB instead of 0.85 MB ([#69](https://github.com/OpaqAI/net-cid/pull/69)).
- Documentation only: `ARCHITECTURE.md` and `SECURITY_AUDIT.md` now record that the `NetCid` assembly is deliberately not strong-named, why, and when to revisit that. The package is unchanged and stays unsigned, like every earlier release. A strong-named project that references NetCid may get compiler warning CS8002 on some .NET SDKs; Microsoft says it is fine to suppress in code that targets only .NET Core or .NET 5+ ([#50](https://github.com/OpaqAI/net-cid/issues/50)).

### Fixed

- The release workflow pushed the symbol package twice. `dotnet nuget push *.nupkg` already uploads the adjacent `.snupkg`, and a second `push *.snupkg` re-sent the same symbols, which nuget.org can reject with HTTP 409 while the first upload is still validating. That is why the v1.6.0 release run failed even though 1.6.0 and its symbols were published. The workflow now pushes once; duplicate-version failures still fail the job. The README gained an "If a release fails" recovery guide.
- The `JcsCanonicalizer.Canonicalize(JsonNode?, …)` overloads and `Cid.FromCanonicalJson` no longer use reflection-based System.Text.Json serialization (`JsonSerializer.SerializeToDocument`). They threw `InvalidOperationException` ("Reflection-based serialization has been disabled") in native AOT apps, trimmed apps and .NET 10 file-based apps, and made consumers' publishes report IL2026/IL3050 against NetCid. The node is now written with `JsonNode.WriteTo` and re-parsed with `JsonDocument.Parse`, which are reflection-free, and then canonicalized by the same `JsonElement` walker as before. The node is staged in pooled memory, and writing stops at the 64-level depth limit, so per-call allocations and work stay at or below 1.6.0's level. A native AOT publish of a consumer now reports no trim or AOT warnings from NetCid ([#65](https://github.com/OpaqAI/net-cid/issues/65)).
- `JcsCanonicalizer`'s `JsonNode` overloads and `Cid.FromCanonicalJson` now report every failure to serialize a `JsonValue` that wraps a CLR object as `JcsFormatException`, with the original exception as `InnerException`. 1.6.0 let `NotSupportedException` escape for member types System.Text.Json cannot serialize, such as `System.Type` or `IntPtr`. The rule covers the exception types System.Text.Json uses for a value it cannot write (`JsonException`, `NotSupportedException`, `ArgumentException`, `FormatException` and `InvalidOperationException`), including when the value's property getters or custom converters throw them. Any other exception from that caller code, and `ObjectDisposedException`, propagates unchanged. An `ArgumentException` is no longer always reported as NaN or infinity: System.Text.Json uses it for other rejected values too, so the message names NaN and infinity only as an example ([#69](https://github.com/OpaqAI/net-cid/pull/69)).

### Security

- The release workflow now publishes with [NuGet Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing) instead of a stored, long-lived `NUGET_API_KEY` secret. The workflow is split into two jobs:
  - A `build` job restores, builds, tests, verifies the tag and packs. It has no `id-token` permission and no access to the `nuget` environment, so the repository and third-party package code it runs (MSBuild targets, test frameworks) cannot mint a publish key. Previously the API key was limited to the push step, and the split keeps the same separation.
  - A `publish` job runs no repository code. It downloads the digest-checked package artifact, requests a GitHub OIDC token (`id-token: write`), uses `NuGet/login` to exchange it for a temporary nuget.org API key valid for one hour, and pushes. The OIDC token can be exchanged only once; the resulting key is used for both the package and its symbols.

  The key can only be minted by a run that matches the OpaqAI-owned nuget.org policy: repository `OpaqAI/net-cid`, workflow `release.yml`, environment `nuget`, with the policy scoped to publishing new versions of `NetCid` only. The `nuget` environment now deploys only from `v*` tags. That adds to the existing tag/version guard and the `ref_type == 'tag'` gates, now also applied at job level ([#46](https://github.com/OpaqAI/net-cid/issues/46)).

- `JcsCanonicalizer`'s unpaired-surrogate guard could be bypassed on the `JsonNode` path (fail-open, present since 1.6.0). Enumerating a parsed `JsonObject` whose member names collide only under `JsonNodeOptions.PropertyNameCaseInsensitive` (for example `"x"` and `"X"`) throws `ArgumentException`, and that stopped validation of the whole node. A lone surrogate elsewhere in the node was then written as U+FFFD, giving the same canonical bytes (and CID) as a legitimate `"\uFFFD"`. Validation now skips only the object it cannot enumerate. Its siblings are still checked, and the skipped object is checked from its parsed form. The same change makes a parsed object with exact duplicate names no longer hide a sibling's unpaired surrogate or excessive nesting: these now throw the specific `JcsFormatException` instead of a generic one. Found by adversarial review of [#69](https://github.com/OpaqAI/net-cid/pull/69).

- Pooled buffers that hold document text are cleared before they go back to `ArrayPool<byte>.Shared`. This covers the new staging buffer for `JsonNode` input and the buffer used to UTF-8-encode long strings, which 1.6.0 returned without clearing ([#69](https://github.com/OpaqAI/net-cid/pull/69)).

## [1.6.0] - 2026-06-10

### Added

- SDK-native package validation (`EnablePackageValidation` + `PackageValidationBaselineVersion`) in `NetCid.csproj`: every `dotnet pack` — including the CI `build-test-pack` job on each PR — now compares the public API surface against the last **published** nuget.org version and fails on an undocumented breaking change. The baseline is `1.5.0`. (Correction: this note originally said `1.6.0` was never published to nuget.org. It was published on 2026-06-10, but its release run failed afterwards on a duplicate symbols push, which made it look unpublished. The baseline moved to `1.6.0` in 1.7.0.) The single intentional 1.6.0-era break — `Cid.FromCanonicalJson` gaining the optional `maxOutputBytes` parameter ([#16](https://github.com/OpaqAI/net-cid/issues/16)), already documented as potentially breaking — is recorded in the new `NetCid/CompatibilitySuppressions.xml`. Release checklist: after shipping a version, bump the baseline to it and clear the suppressions ([#49](https://github.com/OpaqAI/net-cid/issues/49)).

### Fixed

- `JcsCanonicalizer` now throws the documented `JcsFormatException` (instead of leaking System.Text.Json's `ArgumentException`) when `NaN`/`±Infinity` hides inside a `JsonValue` wrapping a raw CLR object (e.g. a `Dictionary`/POCO), across all `Canonicalize` overloads and `Cid.FromCanonicalJson`. The failure was already closed (no canonical bytes were produced) — only the exception type violated the documented contract. Parsed JSON text is unaffected (System.Text.Json rejects `NaN`/`Infinity` tokens at parse time); only programmatic node construction could reach this path ([#47](https://github.com/OpaqAI/net-cid/issues/47)).

### Security

- Pinned `CONFORMANCE_EXPECTED_SHA256` in the `jcs-number-conformance` workflow to the verified SHA-256 of the upstream `es6testfile100m.txt.gz` release asset (three independent observations: two separate CI runs and a fresh local download). The download-integrity check previously warn-only (empty pin) now hard-fails the job on any hash mismatch, including a poisoned cached copy; editing the workflow also rotates the cache key, forcing a fresh verified download ([#48](https://github.com/OpaqAI/net-cid/issues/48)).
- The release workflow now fails closed when run from a non-tag ref: the tag-vs-version guard errors (instead of exiting 0) and the Pack/Publish steps are additionally gated on `github.ref_type == 'tag'`, so a `workflow_dispatch` launched from a branch can no longer bypass the guard and publish an unverified `<Version>`. Also removed `--skip-duplicate` from `dotnet nuget push`, so re-publishing an already-published version fails loudly instead of being silently swallowed ([#46](https://github.com/OpaqAI/net-cid/issues/46)).
- `Multikey` now validates the SEC1 point shape of Weierstrass-curve public keys (`secp256k1-pub`, `p256-pub`, `p384-pub`, `p521-pub`) on both the encode and decode paths: the leading byte must be the compressed-point prefix `0x02`/`0x03`, and a P-521 x-coordinate top byte above `0x01` (outside the 2^521−1 field) is rejected. Previously only the key length was checked, so `Multikey.Encode` silently minted — and `TryDecode`/`Decode` accepted — `did:key`/`publicKeyMultibase` values carrying uncompressed (`0x04`) or structurally invalid EC points, which the W3C Controlled Identifiers / vc-di-ecdsa specs mandate rejecting. `Encode` now throws `ArgumentException`, `TryDecode` returns `false`, and `Decode` throws `CidFormatException` for such keys; ed25519/x25519/BLS keys (no SEC1 prefix) are unaffected ([#45](https://github.com/OpaqAI/net-cid/issues/45)).
- `Multibase` now force-builds every SimpleBase base32/base36 alphabet it uses under `CultureInfo.InvariantCulture` in its static constructor, and normalizes residual SimpleBase decoder exceptions (including `IndexOutOfRangeException`) to `CidFormatException`. Previously, under a dotless-i process culture (`tr-TR`, `az-Latn-AZ`), SimpleBase's case-insensitive alphabet construction — which uses culture-sensitive `char.ToUpper` — threw `IndexOutOfRangeException` from inside its static `Lazy` initializers on first use: `Multibase.TryDecode`/`Cid.TryParse` threw instead of returning `false` (breaking the documented `Try*` no-throw and exception-normalization contracts), and the faulted `Lazy` cached the exception, bricking base32 (the default CIDv1 encoding) and base36 for the rest of the process. Encode, decode, and `Try*` now work correctly under any ambient culture ([#44](https://github.com/OpaqAI/net-cid/issues/44)).
- `Multibase` now validates the raw base36 payload as ASCII letters/digits **before** case-folding. Previously `ToLowerInvariant`/`ToUpperInvariant` ran first, so the two non-ASCII code points whose invariant fold lands inside a base36 alphabet — U+212A KELVIN SIGN (→ `k`) and U+017F LATIN SMALL LETTER LONG S (→ `S`) — were silently accepted, letting a distinct non-ASCII string decode to the same CID (`Cid.Parse`), the base36 analogue of the #42 string-malleability vector. Such payloads now throw `CidFormatException`; ASCII mixed-case base36 input is still accepted, and a full-BMP scan test pins Kelvin/long-s as the only fold-survivors ([#43](https://github.com/OpaqAI/net-cid/issues/43)).
- `Multibase` now rejects base32 payloads that carry an incomplete trailing symbol (payload length ≡ {1,3,6} mod 8). A canonical RFC 4648 no-padding base32 length is always ≡ {0,2,4,5,7} mod 8; the previous validator checked only that the unused trailing _bits_ were zero, so appending a single zero-valued symbol (`a`/`A`) produced a distinct string that decoded to the same bytes — two distinct strings mapping to one CID (`Cid.Parse`), a CID string-malleability vector. Decoding such a non-canonical payload now throws `CidFormatException`; canonical CIDs are unaffected ([#42](https://github.com/OpaqAI/net-cid/issues/42)).
- Made the NuGet dependency vulnerability scan fail the build when `dotnet list --vulnerable --include-transitive` reports an advisory of any severity, in both the `ci` and `security` workflows; previously the scan only printed its findings and always exited `0`, so a newly vulnerable transitive dependency could merge cleanly ([#25](https://github.com/OpaqAI/net-cid/issues/25)).
- Added a release-workflow guard that verifies the pushed git tag matches the package `<Version>` in `NetCid.csproj` before packing and publishing, so a tag/version mismatch fails fast instead of mispublishing or being silently swallowed by `--skip-duplicate` ([#26](https://github.com/OpaqAI/net-cid/issues/26)).

### Added

- `Multikey` static class (`Encode` / `Decode` / `TryDecode`) implementing the W3C Controlled Identifiers 1.0 Multikey verification method and `did:key` `publicKeyMultibase` encoding: `base58btc( varint(keyCodec) ‖ rawPublicKey )`. Validates that the codec is one of the eight supported key-type multicodecs (`ed25519-pub`, `x25519-pub`, `secp256k1-pub`, `p256-pub`, `p384-pub`, `p521-pub`, `bls12_381-g1-pub`, `bls12_381-g2-pub`) and that the raw key length matches that codec; rejects non-base58btc multibases and content-type codecs ([#14](https://github.com/OpaqAI/net-cid/issues/14))
- Full RFC 8785 §3.2.2.3 / ECMA-262 §6.1.6.1.20 (`Number.prototype.toString`) support in `JcsCanonicalizer` — JSON values containing fractional, exponential, or out-of-`ulong` numbers (monetary amounts, geo coordinates, scores in Verifiable Credentials) now canonicalize, resolving the v1 follow-up tracked from 1.4.0 ([#13](https://github.com/OpaqAI/net-cid/issues/13))
- Internal `EcmaScriptNumber.ToCanonicalString(double)` helper implementing the ECMA-262 §6.1.6.1.20 algorithm against .NET's shortest-round-trip digit string
- `jcs-number-conformance` workflow that downloads and (when `CONFORMANCE_EXPECTED_SHA256` is set) SHA-256-verifies cyberphone's `es6testfile100m.txt.gz` (100M-vector RFC 8785 conformance set) and runs it on PRs that touch the number formatter, plus `workflow_dispatch` and a weekly backstop. The SHA-256 pin is empty at merge time and tracked as a follow-up
- Deterministic-seed 100k bit-pattern fuzz in `EcmaScriptNumberTests` that runs in every CI build
- `JcsCanonicalizer.DefaultMaxOutputByteLength` (1 MiB) and `maxOutputBytes` overloads on every `Canonicalize` method, mirroring the configurable input-size limits on the CID/Multibase parse paths. Canonicalization whose UTF-8 output would exceed the limit throws `JcsFormatException`; the crossing byte is rejected before it is committed, so a caller-supplied `IBufferWriter<byte>` never receives more than the limit. Callers processing known-safe, larger documents can raise the cap per call ([#16](https://github.com/OpaqAI/net-cid/issues/16))
- `Cid.FromCanonicalJson` gained an optional `maxOutputBytes` parameter (default `JcsCanonicalizer.DefaultMaxOutputByteLength`) so the convenience CID-from-JSON path can raise the same cap; existing call sites are unaffected ([#16](https://github.com/OpaqAI/net-cid/issues/16))

### Changed

- JSON integer literals with magnitude greater than 2<sup>53</sup> (the largest integer exactly representable as a double) now round to the nearest IEEE-754 double before serialization, as RFC 8785 §3.2.2.3 / ECMA-262 §6.1.6.1.20 require. Previously such literals were either emitted verbatim (when they fit in `long`/`ulong`) or threw `JcsFormatException` "outside the supported range". Concretely:
  - `"9007199254740993"` (= 2<sup>53</sup>+1) now canonicalizes as `"9007199254740992"` (was `"9007199254740993"`).
  - `"18446744073709551615"` (`ulong.MaxValue`) now canonicalizes as `"18446744073709552000"` (was `"18446744073709551615"`).
  - `"1000000000000000000000"` (> `ulong.MaxValue`) now canonicalizes as `"1e+21"` (was a `JcsFormatException`).
  - The same value written as `9007199254740993` or `9007199254740993.0` now yields identical bytes — the determinism guarantee the v1 fast path silently broke.
  - Literals so large they parse to `±∞` (e.g. a 400-digit integer) still throw the existing infinity error.

### Security

- `JcsCanonicalizer` now enforces a maximum JSON nesting depth of 64 (matching `System.Text.Json`'s default `MaxDepth`). Input nested deeper — in either the `NaN`/`±infinity` validation pre-pass or the core serialization walk — throws `JcsFormatException` instead of recursing without bound and overflowing the stack. Because JCS processes untrusted credential JSON and a `StackOverflowException` cannot be caught in .NET (it terminates the process), the previous unbounded recursion was a denial-of-service vector ([#16](https://github.com/OpaqAI/net-cid/issues/16))
- `JcsCanonicalizer` also caps canonical output at `DefaultMaxOutputByteLength` (1 MiB) by default, as defense-in-depth against runaway output from untrusted JSON. **Potentially breaking:** callers that previously canonicalized documents producing more than 1 MiB of output must now pass an explicit `maxOutputBytes` (e.g. `int.MaxValue`) — on the new `Canonicalize` overloads or via the new `Cid.FromCanonicalJson` `maxOutputBytes` parameter ([#16](https://github.com/OpaqAI/net-cid/issues/16))
- `JcsCanonicalizer` now rejects JSON objects with duplicate member names (throws `JcsFormatException`) instead of emitting them. RFC 8785 builds on I-JSON (RFC 7493 §2.3), which forbids duplicate names; `System.Text.Json`'s `JsonDocument.Parse` preserves duplicates, so the previous behavior emitted non-canonical JSON that different parsers could read differently — a signature-confusion vector for the data-integrity pipeline. Both the `JsonElement` overload and the `JsonNode?` / `IBufferWriter<byte>` overloads now fail closed ([#17](https://github.com/OpaqAI/net-cid/issues/17))
- `JcsCanonicalizer` now rejects strings and object member names containing invalid UTF-16 (an unpaired surrogate) with `JcsFormatException` instead of letting `System.Text.Json` silently substitute U+FFFD. Because an unpaired surrogate has no UTF-8 representation, the previous behavior collapsed two distinct malformed inputs (and a legitimately-supplied U+FFFD) to identical canonical bytes — a collision / signature-confusion vector. The guard fires across both the `JsonNode` and `JsonElement` paths (and `Cid.FromCanonicalJson`), for `string`- and `char`-backed values; valid surrogate pairs and a legitimate U+FFFD are unchanged byte-for-byte. Note: a `JsonValue` wrapping a raw CLR object (e.g. `JsonValue.Create(someObject)`) is expanded by `System.Text.Json`, which substitutes U+FFFD before this validation can inspect its members, so canonicalize parsed JSON or primitive-built nodes when the UTF-16 is untrusted ([#18](https://github.com/OpaqAI/net-cid/issues/18))
- Reviewed the base64url multibase decode path for the non-canonical trailing-bit (CID malleability) class the base32 path already guards against, and confirmed it is closed: `System.Buffers.Text.Base64Url.DecodeFromChars` rejects (does not mask) non-zero unused trailing bits, so `Multibase.Decode` / `Cid.Parse` reject non-canonical base64url payloads. Added regression tests pinning this and a `SECURITY_AUDIT.md` strictness note; no behavior change ([#19](https://github.com/OpaqAI/net-cid/issues/19))

## [1.5.0] - 2026-05-22

### Added

- `Multicodec.P521Pub` (`0x1202`) and the `"p521-pub"` name mapping, completing the NIST P-curve public-key set alongside the existing `P256Pub` / `P384Pub` ([#11](https://github.com/OpaqAI/net-cid/issues/11))

## [1.4.0] - 2026-05-21

### Added

- `JcsCanonicalizer` — RFC 8785 JSON Canonicalization Scheme (JCS) producing a deterministic UTF-8 serialization of any supported JSON value, with overloads for `JsonNode?`, `JsonElement`, and direct `IBufferWriter<byte>` writes ([#9](https://github.com/OpaqAI/net-cid/issues/9))
- `Cid.FromCanonicalJson(JsonNode?, codec, hashCode)` convenience overload that canonicalizes JSON and computes the resulting CID in one call
- `JcsFormatException` for values JCS cannot represent deterministically (`NaN`, `±infinity`, fractional/exponential numbers in v1, out-of-range integers)

### Notes

- v1 scope covers objects, arrays, strings, integer-valued numbers within `[long.MinValue, ulong.MaxValue]`, booleans, and null. Fractional/IEEE 754 numbers throw `JcsFormatException` — full support landed in [1.6.0](#160---2026-06-07) ([#13](https://github.com/OpaqAI/net-cid/issues/13)).

## [1.3.0] - 2026-03-15

### Added

- `Multihash.Encode(ulong hashFunctionCode, ReadOnlySpan<byte> digest)` for constructing spec-compliant multihash bytes: `varint(code) || varint(digestLength) || digest` ([#7](https://github.com/OpaqAI/net-cid/issues/7))
- `Multihash.Decode` and `Multihash.TryDecode` for parsing multihash byte sequences back into code and digest

## [1.2.1] - 2026-03-08

### Fixed

- Base36 decoding is now case-insensitive per the multibase spec, allowing mixed-case payloads (e.g., from DNS systems) to decode correctly ([#3](https://github.com/OpaqAI/net-cid/issues/3))
- BLS public-key multicodec names corrected from `bls12-381-g1-pub` / `bls12-381-g2-pub` to `bls12_381-g1-pub` / `bls12_381-g2-pub` to match the official multicodec registry ([#5](https://github.com/OpaqAI/net-cid/issues/5))

## [1.2.0] - 2026-03-08

### Added

- Base64url multibase encoding and decoding (prefix `u`)
- Key-type multicodec constants and name lookups (secp256k1, BLS12-381, x25519, ed25519, P-256, P-384)
- `Multicodec.Prefix` and `Multicodec.Decode` for multicodec-prefixed byte buffers

## [1.1.0] - 2025-11-01

### Added

- Base36 multibase encoding and decoding (prefixes `k` and `K`)

## [1.0.0] - 2025-10-01

### Added

- Initial release with CIDv0 and CIDv1 support
- Base32 and Base58btc multibase encoding/decoding
- SHA-256 and SHA-512 multihash support
- Core multicodec constants (raw, dag-pb, dag-cbor, etc.)

[Unreleased]: https://github.com/OpaqAI/net-cid/compare/v1.8.0...HEAD
[1.8.0]: https://github.com/OpaqAI/net-cid/compare/v1.7.0...v1.8.0
[1.7.0]: https://github.com/OpaqAI/net-cid/compare/v1.6.0...v1.7.0
[1.6.0]: https://github.com/OpaqAI/net-cid/compare/v1.5.0...v1.6.0
[1.5.0]: https://github.com/OpaqAI/net-cid/compare/v1.4.0...v1.5.0
[1.4.0]: https://github.com/OpaqAI/net-cid/compare/v1.3.0...v1.4.0
[1.3.0]: https://github.com/OpaqAI/net-cid/compare/v1.2.1...v1.3.0
[1.2.1]: https://github.com/OpaqAI/net-cid/compare/v1.2.0...v1.2.1
[1.2.0]: https://github.com/OpaqAI/net-cid/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/OpaqAI/net-cid/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/OpaqAI/net-cid/releases/tag/v1.0.0
