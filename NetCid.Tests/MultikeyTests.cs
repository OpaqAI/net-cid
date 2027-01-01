using System.Security.Cryptography;
using System.Text;

namespace NetCid.Tests;

public sealed class MultikeyTests
{
    public static TheoryData<ulong, int> KeyCodecsAndLengths => new()
    {
        { Multicodec.Ed25519Pub, 32 },
        { Multicodec.X25519Pub, 32 },
        { Multicodec.Secp256k1Pub, 33 },
        { Multicodec.P256Pub, 33 },
        { Multicodec.P384Pub, 49 },
        { Multicodec.P521Pub, 67 },
        { Multicodec.Bls12381G1Pub, 48 },
        { Multicodec.Bls12381G2Pub, 96 },
        { Multicodec.MlKem1024Pub, 1568 },
        { Multicodec.MlDsa87Pub, 2592 },
    };

    [Theory]
    [MemberData(nameof(KeyCodecsAndLengths))]
    public void Encode_Decode_RoundTrips_ForEveryKeyCodec(ulong codec, int expectedLength)
    {
        var rawKey = DeterministicKey(codec, expectedLength);

        var multibase = Multikey.Encode(codec, rawKey);

        Assert.Equal(Multibase.GetPrefix(ExpectedEncoding(codec)), multibase[0]);

        var (decodedCodec, decodedKey) = Multikey.Decode(multibase);
        Assert.Equal(codec, decodedCodec);
        Assert.Equal(rawKey, decodedKey);
    }

    [Theory]
    [MemberData(nameof(KeyCodecsAndLengths))]
    public void TryDecode_Returns_True_ForRoundTrippedEncoding(ulong codec, int expectedLength)
    {
        var rawKey = DeterministicKey(codec, expectedLength);
        var multibase = Multikey.Encode(codec, rawKey);

        Assert.True(Multikey.TryDecode(multibase, out var decodedCodec, out var decodedKey));
        Assert.Equal(codec, decodedCodec);
        Assert.Equal(rawKey, decodedKey);
    }

    [Fact]
    public void Encode_Throws_OnUnknownCodec()
    {
        var ex = Assert.Throws<ArgumentException>(
            () => Multikey.Encode(Multicodec.Raw, new byte[32]));

        Assert.Equal("keyCodec", ex.ParamName);
    }

    [Theory]
    [MemberData(nameof(KeyCodecsAndLengths))]
    public void Encode_UnknownCodecMessage_NamesEverySupportedCodec(ulong codec, int expectedLength)
    {
        Assert.True(expectedLength > 0);
        Assert.True(Multicodec.TryGetName(codec, out var name));

        var ex = Assert.Throws<ArgumentException>(
            () => Multikey.Encode(Multicodec.Raw, new byte[32]));

        Assert.Contains(name!, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Encode_Throws_OnContentCodecDagPb()
    {
        var ex = Assert.Throws<ArgumentException>(
            () => Multikey.Encode(Multicodec.DagPb, new byte[32]));

        Assert.Equal("keyCodec", ex.ParamName);
    }

    [Theory]
    [MemberData(nameof(KeyCodecsAndLengths))]
    public void Encode_Throws_OnWrongKeyLength(ulong codec, int expectedLength)
    {
        foreach (var length in new[] { expectedLength - 1, expectedLength + 1 })
        {
            var wrong = DeterministicKey(codec, length);

            var ex = Assert.Throws<ArgumentException>(
                () => Multikey.Encode(codec, wrong));

            Assert.Equal("rawKey", ex.ParamName);
            Assert.Contains($"{length} does not match the expected {expectedLength} bytes", ex.Message, StringComparison.Ordinal);
        }
    }

    [Theory]
    [MemberData(nameof(KeyCodecsAndLengths))]
    public void Decode_Rejects_KeyOneByteShortOrLong(ulong codec, int expectedLength)
    {
        foreach (var length in new[] { expectedLength - 1, expectedLength + 1 })
        {
            // Built without Multikey.Encode, which would refuse the length itself.
            var prefixed = Multicodec.Prefix(codec, DeterministicKey(codec, length));
            var multibase = Multibase.Encode(prefixed, ExpectedEncoding(codec), includePrefix: true);

            // The text itself decodes and uses the codec's own multibase, so the refusal below comes from the key length and not
            // from Multibase.DefaultMaxInputLength.
            Assert.True(Multibase.TryDecode(multibase, out _, out _));

            Assert.False(Multikey.TryDecode(multibase, out var decodedCodec, out var decodedKey));
            Assert.Equal(0UL, decodedCodec);
            Assert.Null(decodedKey);
            Assert.Throws<CidFormatException>(() => Multikey.Decode(multibase));
        }
    }

    [Fact]
    public void MlDsa87_MatchesTheDidKeySpecificationVector()
    {
        // The did:key specification requires base64url ('u') for ML-DSA-87 and an error for any
        // other multibase, so the base58btc form of the same key must be refused. See issue #74.
        var (codec, rawKey) = Multikey.Decode(DidKeySpecVectors.MlDsa87);

        Assert.Equal(Multicodec.MlDsa87Pub, codec);
        Assert.Equal(2592, rawKey.Length);
        Assert.Equal(DidKeySpecVectors.MlDsa87, Multikey.Encode(codec, rawKey));
        Assert.StartsWith("uki", DidKeySpecVectors.MlDsa87, StringComparison.Ordinal);
        Assert.Equal(3460, DidKeySpecVectors.MlDsa87.Length);
    }

    [Fact]
    public void MlKem1024_MatchesKnownAnswer()
    {
        // The expected text was produced by a separate base58btc implementation (Python integers),
        // not by NetCid. It is pinned by its ends and SHA-256 because the full text is thousands of
        // characters. Raw key: byte i is (i + 1) modulo 256. See issue #74.
        var multibase = Multikey.Encode(Multicodec.MlKem1024Pub, DeterministicKey(1568));

        Assert.Equal(2145, multibase.Length);
        Assert.StartsWith("zmsXduVKYquV98Yc", multibase, StringComparison.Ordinal);
        Assert.EndsWith("286rUZBKhCgFN9b5", multibase, StringComparison.Ordinal);
        Assert.Equal(
            "21d13c645a46a418f6b5e4b0051d85e118134e6da9ff2384502e4c00d9db5b55",
            Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(multibase))));
    }

    [Theory]
    [MemberData(nameof(KeyCodecsAndLengths))]
    public void TryDecode_Returns_False_ForEveryOtherMultibase(ulong codec, int expectedLength)
    {
        // A valid key in any multibase but its codec's own is refused, so each key has one text value.
        var prefixed = Multicodec.Prefix(codec, DeterministicKey(codec, expectedLength));

        foreach (var encoding in Enum.GetValues<MultibaseEncoding>())
        {
            // Raised limit: the base32 form of an ML-DSA-87 key is longer than the default allows.
            var multibase = Multibase.Encode(prefixed, encoding, includePrefix: true);
            Assert.True(Multibase.TryDecode(multibase, out _, out _, maxInputLength: 8192));

            Assert.Equal(encoding == ExpectedEncoding(codec), Multikey.TryDecode(multibase, out _, out _));
        }
    }

    [Theory]
    [InlineData(0x120BUL, 800)]  // mlkem-512-pub
    [InlineData(0x120CUL, 1184)] // mlkem-768-pub
    [InlineData(0x120EUL, 1216)] // mlkem-768-x25519-pub
    [InlineData(0x1210UL, 1312)] // mldsa-44-pub
    [InlineData(0x1211UL, 1952)] // mldsa-65-pub
    public void UnsupportedPostQuantumCodecs_AreRefused(ulong codec, int registryLength)
    {
        var rawKey = DeterministicKey(registryLength);

        var ex = Assert.Throws<ArgumentException>(() => Multikey.Encode(codec, rawKey));
        Assert.Equal("keyCodec", ex.ParamName);

        foreach (var encoding in new[] { MultibaseEncoding.Base58Btc, MultibaseEncoding.Base64Url })
        {
            var multibase = Multibase.Encode(Multicodec.Prefix(codec, rawKey), encoding, includePrefix: true);
            Assert.False(Multikey.TryDecode(multibase, out _, out _));
        }
    }

    [Fact]
    public void TryDecode_Returns_False_OnWrongLengthPayload()
    {
        // Build base58btc(varint(Ed25519Pub) || 16-byte payload) — codec is valid, length is not.
        var prefixed = Multicodec.Prefix(Multicodec.Ed25519Pub, new byte[16]);
        var multibase = Multibase.Encode(prefixed, MultibaseEncoding.Base58Btc, includePrefix: true);

        Assert.False(Multikey.TryDecode(multibase, out var codec, out var raw));
        Assert.Equal(0UL, codec);
        Assert.Null(raw);
    }

    [Fact]
    public void TryDecode_Returns_False_OnNonBase58Multibase()
    {
        // Same prefixed bytes, but encoded as base32 ('b' prefix) instead of base58btc.
        var prefixed = Multicodec.Prefix(Multicodec.Ed25519Pub, DeterministicKey(32));
        var base32 = Multibase.Encode(prefixed, MultibaseEncoding.Base32Lower, includePrefix: true);

        Assert.False(Multikey.TryDecode(base32, out _, out _));
    }

    [Fact]
    public void TryDecode_Returns_False_OnBase64UrlMultibase()
    {
        // Ed25519 Multikeys are base58btc only — base64url ('u') must be rejected even with a valid key payload.
        var prefixed = Multicodec.Prefix(Multicodec.Ed25519Pub, DeterministicKey(32));
        var base64url = Multibase.Encode(prefixed, MultibaseEncoding.Base64Url, includePrefix: true);

        Assert.False(Multikey.TryDecode(base64url, out _, out _));
    }

    [Fact]
    public void TryDecode_Returns_False_OnContentCodecPrefix()
    {
        // Multicodec.Raw (0x55) is a content codec, not a key type. Reject even with a 32-byte payload.
        var prefixed = Multicodec.Prefix(Multicodec.Raw, DeterministicKey(32));
        var multibase = Multibase.Encode(prefixed, MultibaseEncoding.Base58Btc, includePrefix: true);

        Assert.False(Multikey.TryDecode(multibase, out _, out _));
    }

    [Fact]
    public void TryDecode_Returns_False_OnEmptyOrNullInput()
    {
        Assert.False(Multikey.TryDecode(string.Empty, out _, out _));
        Assert.False(Multikey.TryDecode(null!, out _, out _));
    }

    [Fact]
    public void Decode_Throws_CidFormatException_OnInvalidInput()
    {
        Assert.Throws<CidFormatException>(() => Multikey.Decode("not-a-multikey"));
    }

    [Fact]
    public void Encode_ProducesMultikeySignaturePrefix_ForEd25519()
    {
        // Every 32-byte Ed25519 publicKeyMultibase begins with "z6Mk" because the
        // varint multicodec prefix is [0xED, 0x01] for ed25519-pub (0xED).
        var rawKey = DeterministicKey(32);
        var multibase = Multikey.Encode(Multicodec.Ed25519Pub, rawKey);

        Assert.StartsWith("z6Mk", multibase, StringComparison.Ordinal);
    }

    [Fact]
    public void Decode_DeterministicEd25519Key_RoundTrips()
    {
        // Deterministic 32-byte raw key (bytes 0..31) encoded with the new API,
        // decoded with TryDecode, then asserted byte-equal. Catches any prefix-handling regression.
        var rawKey = new byte[32];
        for (var i = 0; i < rawKey.Length; i++)
        {
            rawKey[i] = (byte)i;
        }

        var multibase = Multikey.Encode(Multicodec.Ed25519Pub, rawKey);

        Assert.True(Multikey.TryDecode(multibase, out var codec, out var decoded));
        Assert.Equal(Multicodec.Ed25519Pub, codec);
        Assert.NotNull(decoded);
        Assert.Equal(32, decoded!.Length);
        Assert.Equal(rawKey, decoded);
    }

    public static TheoryData<ulong, int> Sec1KeyCodecsAndLengths => new()
    {
        { Multicodec.Secp256k1Pub, 33 },
        { Multicodec.P256Pub, 33 },
        { Multicodec.P384Pub, 49 },
        { Multicodec.P521Pub, 67 },
    };

    public static TheoryData<ulong, int, byte> Sec1CodecsWithInvalidPrefixes()
    {
        var data = new TheoryData<ulong, int, byte>();
        foreach (var prefix in new byte[] { 0x00, 0x01, 0x04, 0x05, 0xFF })
        {
            data.Add(Multicodec.Secp256k1Pub, 33, prefix);
            data.Add(Multicodec.P256Pub, 33, prefix);
            data.Add(Multicodec.P384Pub, 49, prefix);
            data.Add(Multicodec.P521Pub, 67, prefix);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Sec1CodecsWithInvalidPrefixes))]
    public void Encode_Throws_OnInvalidSec1PointPrefix(ulong codec, int length, byte prefix)
    {
        // W3C Controlled Identifiers / vc-di-ecdsa mandate the SEC1 *compressed* point form
        // (leading byte 0x02/0x03) for the Weierstrass-curve codecs; 0x04 (uncompressed) and
        // every other prefix must be rejected, not silently minted into a did:key. See issue #45.
        var rawKey = DeterministicKey(codec, length);
        rawKey[0] = prefix;

        var ex = Assert.Throws<ArgumentException>(() => Multikey.Encode(codec, rawKey));

        Assert.Equal("rawKey", ex.ParamName);
    }

    [Theory]
    [MemberData(nameof(Sec1CodecsWithInvalidPrefixes))]
    public void TryDecode_Returns_False_OnInvalidSec1PointPrefix(ulong codec, int length, byte prefix)
    {
        // Build the multibase value manually (bypassing Encode's own validation) so the
        // consumer path is exercised independently of the producer path. See issue #45.
        var rawKey = DeterministicKey(codec, length);
        rawKey[0] = prefix;
        var prefixed = Multicodec.Prefix(codec, rawKey);
        var multibase = Multibase.Encode(prefixed, MultibaseEncoding.Base58Btc, includePrefix: true);

        Assert.False(Multikey.TryDecode(multibase, out var decodedCodec, out var decodedKey));
        Assert.Equal(0UL, decodedCodec);
        Assert.Null(decodedKey);
        Assert.Throws<CidFormatException>(() => Multikey.Decode(multibase));
    }

    [Theory]
    [MemberData(nameof(Sec1KeyCodecsAndLengths))]
    public void EncodeDecode_RoundTrips_BothCompressedPrefixes(ulong codec, int length)
    {
        foreach (var prefix in new byte[] { 0x02, 0x03 })
        {
            var rawKey = DeterministicKey(codec, length);
            rawKey[0] = prefix;

            var multibase = Multikey.Encode(codec, rawKey);

            Assert.True(Multikey.TryDecode(multibase, out var decodedCodec, out var decodedKey));
            Assert.Equal(codec, decodedCodec);
            Assert.Equal(rawKey, decodedKey);
        }
    }

    [Theory]
    [InlineData((byte)0x00)]
    [InlineData((byte)0x01)]
    public void P521_AcceptsFieldRangeTopByte(byte topByte)
    {
        var rawKey = DeterministicKey(Multicodec.P521Pub, 67);
        rawKey[1] = topByte;

        var multibase = Multikey.Encode(Multicodec.P521Pub, rawKey);

        Assert.True(Multikey.TryDecode(multibase, out _, out var decodedKey));
        Assert.Equal(rawKey, decodedKey);
    }

    [Fact]
    public void P521_RejectsCoordinateAboveFieldRange()
    {
        // P-521's 66-byte big-endian x-coordinate is bounded by 2^521 - 1, so its top byte is
        // 0x00 or 0x01; a larger top byte cannot be a field element. See issue #45.
        var rawKey = DeterministicKey(Multicodec.P521Pub, 67);
        rawKey[1] = 0x02;

        Assert.Throws<ArgumentException>(() => Multikey.Encode(Multicodec.P521Pub, rawKey));

        var prefixed = Multicodec.Prefix(Multicodec.P521Pub, rawKey);
        var multibase = Multibase.Encode(prefixed, MultibaseEncoding.Base58Btc, includePrefix: true);
        Assert.False(Multikey.TryDecode(multibase, out _, out _));
    }

    [Theory]
    [InlineData(Multicodec.Ed25519Pub, 32)]
    [InlineData(Multicodec.X25519Pub, 32)]
    [InlineData(Multicodec.Bls12381G1Pub, 48)]
    [InlineData(Multicodec.Bls12381G2Pub, 96)]
    [InlineData(Multicodec.MlKem1024Pub, 1568)]
    [InlineData(Multicodec.MlDsa87Pub, 2592)]
    public void NonSec1KeyTypes_AcceptAnyLeadingByte(ulong codec, int length)
    {
        // These keys are not SEC1 points — the prefix guard must not apply (#45, #74).
        foreach (var leading in new byte[] { 0x00, 0x04, 0xFF })
        {
            var rawKey = DeterministicKey(codec, length);
            rawKey[0] = leading;

            var multibase = Multikey.Encode(codec, rawKey);

            Assert.True(Multikey.TryDecode(multibase, out var decodedCodec, out var decodedKey));
            Assert.Equal(codec, decodedCodec);
            Assert.Equal(rawKey, decodedKey);
        }
    }

    private static MultibaseEncoding ExpectedEncoding(ulong codec) =>
        codec == Multicodec.MlDsa87Pub ? MultibaseEncoding.Base64Url : MultibaseEncoding.Base58Btc;

    private static byte[] DeterministicKey(int length) => DeterministicKey(Multicodec.Ed25519Pub, length);

    private static byte[] DeterministicKey(ulong codec, int length)
    {
        var bytes = new byte[length];
        for (var i = 0; i < length; i++)
        {
            bytes[i] = (byte)(i + 1);
        }

        if (codec is Multicodec.Secp256k1Pub or Multicodec.P256Pub or Multicodec.P384Pub or Multicodec.P521Pub)
        {
            bytes[0] = 0x02; // SEC1 compressed-point prefix

            if (codec == Multicodec.P521Pub)
            {
                bytes[1] = 0x01; // top byte of the 66-byte x-coordinate must be 0x00/0x01
            }
        }

        return bytes;
    }
}
