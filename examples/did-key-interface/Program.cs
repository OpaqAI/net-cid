using NetCid;

// --- Simulate an Ed25519 public key (32 bytes) ---

var rawPublicKey = new byte[32];
Random.Shared.NextBytes(rawPublicKey);

Console.WriteLine("=== did:key construction ===\n");
Console.WriteLine($"  Raw Ed25519 public key: {Convert.ToHexString(rawPublicKey).ToLowerInvariant()}");

// --- Step 1: Encode as Multikey publicKeyMultibase in one call ---

var multibaseEncoded = Multikey.Encode(Multicodec.Ed25519Pub, rawPublicKey);
var didKey = $"did:key:{multibaseEncoded}";
Console.WriteLine($"  publicKeyMultibase:     {multibaseEncoded}");
Console.WriteLine($"  did:key identifier:     {didKey}");

// --- Step 2: Decode it back ---

Console.WriteLine("\n=== Decoding did:key ===\n");

var multibasePart = didKey["did:key:".Length..];
var (codec, recoveredKey) = Multikey.Decode(multibasePart);
Multicodec.TryGetName(codec, out var codecName);
Console.WriteLine($"  Key type codec:         0x{codec:X} ({codecName})");
Console.WriteLine($"  Recovered public key:   {Convert.ToHexString(recoveredKey).ToLowerInvariant()}");
Console.WriteLine($"  Keys match:             {rawPublicKey.AsSpan().SequenceEqual(recoveredKey)}");

// --- Step 3: base64url encoding for Data Integrity proofs ---
// (An Ed25519 Multikey is base58btc only; this shows the underlying primitives for non-Multikey use.)

Console.WriteLine("\n=== Alternative encoding (base64url for Data Integrity) ===\n");

var prefixed = Multicodec.Prefix(Multicodec.Ed25519Pub, rawPublicKey);
var base64UrlEncoded = Multibase.Encode(prefixed, MultibaseEncoding.Base64Url, includePrefix: true);
Console.WriteLine($"  base64url (multibase):  {base64UrlEncoded}");

// Round-trip verification (cannot use Multikey.Decode — it rejects base64url for Ed25519)
var decodedFromBase64Url = Multibase.Decode(base64UrlEncoded, out var encoding2);
var (codec2, recoveredKey2) = Multicodec.Decode(decodedFromBase64Url);
Console.WriteLine($"  Detected encoding:      {encoding2}");
Console.WriteLine($"  Round-trip matches:     {rawPublicKey.AsSpan().SequenceEqual(recoveredKey2)}");
Console.WriteLine($"  Multikey rejects it:    {!Multikey.TryDecode(base64UrlEncoded, out _, out _)}");

// --- Step 4: A post-quantum key (ML-DSA-87, 2592 bytes) ---
// The did:key specification requires base64url ('u') for ML-DSA-87; Multikey.Encode picks it for you.
// Random bytes stand in for a real key: Multikey checks the codec and the length, not the key itself.

Console.WriteLine("\n=== Post-quantum did:key (ML-DSA-87) ===\n");

var rawMlDsaKey = new byte[2592];
Random.Shared.NextBytes(rawMlDsaKey);

var mlDsaMultikey = Multikey.Encode(Multicodec.MlDsa87Pub, rawMlDsaKey);
Console.WriteLine($"  did:key identifier:     did:key:{mlDsaMultikey[..24]}... ({mlDsaMultikey.Length} characters after did:key:)");

var (mlDsaCodec, recoveredMlDsaKey) = Multikey.Decode(mlDsaMultikey);
Multicodec.TryGetName(mlDsaCodec, out var mlDsaCodecName);
Console.WriteLine($"  Key type codec:         0x{mlDsaCodec:X} ({mlDsaCodecName})");
Console.WriteLine($"  Keys match:             {rawMlDsaKey.AsSpan().SequenceEqual(recoveredMlDsaKey)}");
