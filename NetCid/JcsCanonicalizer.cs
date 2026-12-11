using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace NetCid;

/// <summary>
/// JSON Canonicalization Scheme (JCS) per
/// <see href="https://www.rfc-editor.org/rfc/rfc8785">RFC 8785</see>.
/// Produces a deterministic byte-for-byte stable UTF-8 serialization of a JSON value
/// so that two writers of the same logical value produce identical bytes — and therefore
/// identical CIDs, hashes, or signatures.
/// </summary>
/// <remarks>
/// <para>
/// Supports objects, arrays, strings, IEEE-754 double-precision numbers (per ECMA-262
/// §6.1.6.1.20, as RFC 8785 §3.2.2.3 requires), <c>true</c>, <c>false</c>, and <c>null</c>.
/// <c>NaN</c> and <c>±infinity</c> throw <see cref="JcsFormatException"/>.
/// </para>
/// <para>
/// Strings (and object member names) must be well-formed UTF-16. An unpaired surrogate has no
/// UTF-8 representation; rather than let System.Text.Json silently substitute U+FFFD
/// — which would collapse two distinct malformed inputs to identical bytes — it throws
/// <see cref="JcsFormatException"/>. Valid surrogate pairs and a legitimate U+FFFD are unaffected.
/// This guard covers parsed input (<see cref="JsonElement"/>, <see cref="JsonNode.Parse(string,JsonNodeOptions?,JsonDocumentOptions)"/>)
/// and <see cref="JsonValue"/> nodes built from <see langword="string"/> or <see langword="char"/>
/// primitives. A <see cref="JsonValue"/> wrapping an arbitrary CLR object (e.g.
/// <c>JsonValue.Create(someObject)</c>, a dictionary, or a collection) is serialized by
/// System.Text.Json, which substitutes U+FFFD <em>before</em> this validation can
/// inspect its members; when canonicalizing untrusted UTF-16, pass parsed JSON or primitive-built
/// nodes rather than a node wrapping a raw CLR object.
/// </para>
/// <para>
/// Every overload is reflection-free and safe to use in trimmed and native AOT applications.
/// A <see cref="JsonNode"/> is canonicalized exactly as <see cref="JsonNode.ToJsonString(JsonSerializerOptions?)"/>
/// would write it: a <see cref="JsonValue"/> wrapping a CLR object is serialized with the
/// <see cref="System.Text.Json.Serialization.Metadata.JsonTypeInfo"/> it was created with, including
/// that metadata's naming policy and converters. In a trimmed or native AOT application, create such
/// values with source-generated metadata, e.g. <c>JsonValue.Create(value, MyContext.Default.MyType)</c>.
/// </para>
/// <para>
/// If such a value cannot be serialized, canonicalization throws <see cref="JcsFormatException"/>
/// with the original exception as <see cref="Exception.InnerException"/>. This covers every exception
/// type System.Text.Json uses to report a value it cannot write — <see cref="JsonException"/>,
/// <see cref="NotSupportedException"/> (e.g. a <see cref="Type"/> or <see cref="IntPtr"/> member),
/// <see cref="ArgumentException"/> (e.g. <c>NaN</c>), <see cref="FormatException"/> and
/// <see cref="InvalidOperationException"/> — including when the value's property getters or custom
/// converters throw them. Any other exception from that caller code, and
/// <see cref="ObjectDisposedException"/> for a <see cref="JsonElement"/> whose
/// <see cref="JsonDocument"/> was disposed, propagates unchanged.
/// </para>
/// <para>
/// Object member names must be unique. RFC 8785 builds on I-JSON (RFC 7493 §2.3), which
/// forbids duplicate member names; duplicates — which <see cref="JsonDocument"/> preserves —
/// throw <see cref="JcsFormatException"/> rather than producing ambiguous, non-canonical
/// output that two parsers could read differently (a signature-confusion vector).
/// </para>
/// <para>
/// JSON nested deeper than 64 levels throws <see cref="JcsFormatException"/> rather than
/// overflowing the stack. Because JCS processes untrusted credential JSON, the unbounded
/// recursion that would otherwise occur is a denial-of-service vector: a
/// <see cref="StackOverflowException"/> cannot be caught in .NET and terminates the process.
/// </para>
/// <para>Thread-safe — all members are static and stateless.</para>
/// </remarks>
public static class JcsCanonicalizer
{
    /// <summary>
    /// Default maximum size, in bytes, of the canonical UTF-8 output. Canonicalization that
    /// would produce more than this throws <see cref="JcsFormatException"/>. This is a
    /// defense-in-depth bound for applications canonicalizing untrusted JSON, mirroring the
    /// input limits on the CID/Multibase parse paths (<c>1 MiB</c>). Callers processing
    /// known-safe, larger documents can raise it via the <c>maxOutputBytes</c> overloads.
    /// </summary>
    public const int DefaultMaxOutputByteLength = 1_048_576;

    private const int StackBufferThreshold = 256;

    /// <summary>
    /// Maximum JSON nesting depth accepted during canonicalization. Matches the default
    /// <see cref="JsonSerializerOptions.MaxDepth"/> of 64. Input nested deeper than this
    /// throws <see cref="JcsFormatException"/> instead of overflowing the stack.
    /// </summary>
    private const int MaxDepth = 64;

    // Make our depth guard the single source of truth: validation already rejects anything
    // past MaxDepth, so the re-parse of a validated node only ever sees depth ≤ MaxDepth. The +1
    // of headroom guarantees a value at exactly MaxDepth is never rejected by System.Text.Json's
    // own default depth limit with a different error. MaxDepth is the only changed option, so the
    // parsed document — and thus the canonical bytes — is unaffected.
    private static readonly JsonDocumentOptions DocumentOptions = new() { MaxDepth = MaxDepth + 1 };

    // The JsonNode overloads write the node into a staging buffer and re-parse it. Cap the writer
    // at the re-parse's depth, as 1.6.0's JsonSerializer did. A JsonValue wrapping a CLR object is
    // written with its own metadata, whose MaxDepth the caller may have raised; the writer must
    // stop at our limit rather than serialize the rest of the graph (running its property getters)
    // only for the re-parse to reject it.
    private static readonly JsonWriterOptions WriterOptions = new() { MaxDepth = MaxDepth + 1 };

    // Initial size of the pooled staging buffer: System.Text.Json's default buffer size (16 KiB),
    // which 1.6.0's JsonSerializer.SerializeToDocument also started from.
    private const int StagingBufferInitialSize = 16 * 1024;

    /// <summary>
    /// Canonicalize <paramref name="node"/> per RFC 8785. A <see langword="null"/>
    /// reference is treated as the JSON literal <c>null</c>.
    /// </summary>
    /// <returns>UTF-8 encoded canonical JSON bytes.</returns>
    /// <exception cref="JcsFormatException">
    /// The node contains a value JCS cannot represent deterministically — <c>NaN</c>
    /// or <c>±infinity</c> — has duplicate object member names, nests deeper than the
    /// supported limit of 64 levels, or
    /// canonicalizes to more than <see cref="DefaultMaxOutputByteLength"/> bytes.
    /// A <see cref="JsonValue"/> wrapping a CLR object that cannot be serialized also throws it; see the remarks on <see cref="JcsCanonicalizer"/>.
    /// </exception>
    public static byte[] Canonicalize(JsonNode? node)
        => Canonicalize(node, DefaultMaxOutputByteLength);

    /// <summary>
    /// Canonicalize <paramref name="node"/> per RFC 8785, rejecting output larger than
    /// <paramref name="maxOutputBytes"/>.
    /// </summary>
    /// <returns>UTF-8 encoded canonical JSON bytes.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxOutputBytes"/> is less than 1.</exception>
    /// <exception cref="JcsFormatException">
    /// The node contains a value JCS cannot represent deterministically, has duplicate object member
    /// names, nests deeper than the supported limit of 64 levels, or canonicalizes to more than
    /// <paramref name="maxOutputBytes"/> bytes.
    /// A <see cref="JsonValue"/> wrapping a CLR object that cannot be serialized also throws it; see the remarks on <see cref="JcsCanonicalizer"/>.
    /// </exception>
    public static byte[] Canonicalize(JsonNode? node, int maxOutputBytes)
    {
        var writer = new ArrayBufferWriter<byte>();
        Canonicalize(node, writer, maxOutputBytes);
        return writer.WrittenSpan.ToArray();
    }

    /// <summary>
    /// Canonicalize a <see cref="JsonElement"/> per RFC 8785.
    /// </summary>
    /// <returns>UTF-8 encoded canonical JSON bytes.</returns>
    /// <exception cref="JcsFormatException">
    /// The element contains a value JCS cannot represent deterministically, has duplicate object member
    /// names, nests deeper than the supported limit of 64 levels, or canonicalizes to more than
    /// <see cref="DefaultMaxOutputByteLength"/> bytes.
    /// </exception>
    public static byte[] Canonicalize(JsonElement element)
        => Canonicalize(element, DefaultMaxOutputByteLength);

    /// <summary>
    /// Canonicalize a <see cref="JsonElement"/> per RFC 8785, rejecting output larger than
    /// <paramref name="maxOutputBytes"/>.
    /// </summary>
    /// <returns>UTF-8 encoded canonical JSON bytes.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxOutputBytes"/> is less than 1.</exception>
    /// <exception cref="JcsFormatException">
    /// The element contains a value JCS cannot represent deterministically, has duplicate object member
    /// names, nests deeper than the supported limit of 64 levels, or canonicalizes to more than
    /// <paramref name="maxOutputBytes"/> bytes.
    /// </exception>
    public static byte[] Canonicalize(JsonElement element, int maxOutputBytes)
    {
        ValidateOutputLimit(maxOutputBytes);

        // A string or member name escaping an unpaired UTF-16 surrogate is rejected where it is read
        // (ReadString/ReadName). On any failure the local buffer is discarded, so no partial — and
        // no silently U+FFFD-substituted — output escapes.
        var writer = new ArrayBufferWriter<byte>();
        WriteElement(element, new LimitedBufferWriter(writer, maxOutputBytes), 0);
        return writer.WrittenSpan.ToArray();
    }

    /// <summary>
    /// Canonicalize <paramref name="node"/> and write the bytes directly into
    /// <paramref name="destination"/>. Useful for hashing pipelines that do not want
    /// an intermediate <c>byte[]</c> allocation.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="destination"/> is <see langword="null"/>.</exception>
    /// <exception cref="JcsFormatException">
    /// The node contains a value JCS cannot represent deterministically, has duplicate object member
    /// names, nests deeper than the supported limit of 64 levels, or canonicalizes to more than
    /// <see cref="DefaultMaxOutputByteLength"/> bytes.
    /// A <see cref="JsonValue"/> wrapping a CLR object that cannot be serialized also throws it; see the remarks on <see cref="JcsCanonicalizer"/>.
    /// </exception>
    public static void Canonicalize(JsonNode? node, IBufferWriter<byte> destination)
        => Canonicalize(node, destination, DefaultMaxOutputByteLength);

    /// <summary>
    /// Canonicalize <paramref name="node"/> into <paramref name="destination"/>, rejecting
    /// output larger than <paramref name="maxOutputBytes"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="destination"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxOutputBytes"/> is less than 1.</exception>
    /// <exception cref="JcsFormatException">
    /// The node contains a value JCS cannot represent deterministically, has duplicate object member
    /// names, nests deeper than the supported limit of 64 levels, or canonicalizes to more than
    /// <paramref name="maxOutputBytes"/> bytes.
    /// A <see cref="JsonValue"/> wrapping a CLR object that cannot be serialized also throws it; see the remarks on <see cref="JcsCanonicalizer"/>.
    /// </exception>
    public static void Canonicalize(JsonNode? node, IBufferWriter<byte> destination, int maxOutputBytes)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ValidateOutputLimit(maxOutputBytes);

        // Enforce the output cap at the single choke point through which every byte is
        // committed; the wrapper throws before the byte that would cross the limit is counted.
        var writer = new LimitedBufferWriter(destination, maxOutputBytes);

        if (node is null)
        {
            WriteRaw(writer, "null"u8);
            return;
        }

        // JsonNode may wrap raw .NET doubles/floats holding NaN/±infinity, or strings and member
        // names containing unpaired UTF-16 surrogates. Writing the node to JSON would silently
        // rewrite a surrogate to U+FFFD (collapsing distinct malformed inputs to identical bytes)
        // or throw a non-JCS exception; surface a JcsFormatException instead so callers can handle
        // it uniformly. This walk runs first, so its depth guard protects the write step below
        // from overflowing on a deeply nested node, and it inspects raw strings before writing
        // can mangle them.
        try
        {
            ValidateNode(node, 0);
        }
        catch (InvalidOperationException ex) when (ex is not ObjectDisposedException)
        {
            // A parsed JsonNode holding an element-backed unpaired surrogate makes the value/key
            // accessors in the walk throw InvalidOperationException ("incomplete UTF-16"); convert
            // it to the same JcsFormatException the raw-string check produces. ObjectDisposedException
            // (a JsonValue wrapping an element of a JsonDocument the caller disposed) is a caller
            // error and propagates as is, as on the JsonElement overload.
            throw new JcsFormatException(UnpairedSurrogateMessage, ex);
        }

        // Write the node to UTF-8 JSON and re-parse it, so both overload families share the one
        // JsonElement walker. JsonNode.WriteTo and JsonDocument.Parse are reflection-free, so this is
        // safe under trimming and native AOT (#65); JsonSerializer.SerializeToDocument was not. A
        // JsonValue wrapping a CLR object is written with the JsonTypeInfo it was created with,
        // exactly as node.ToJsonString() writes it. The staging memory is rented from ArrayPool:
        // JsonDocument.Parse reads it in place without copying, so it stays rented until the end of
        // this method, after the document has been disposed.
        using var staging = new PooledBufferWriter(StagingBufferInitialSize);
        JsonDocument document;
        try
        {
            using (var jsonWriter = new Utf8JsonWriter(staging, WriterOptions))
            {
                node.WriteTo(jsonWriter);
            }

            document = JsonDocument.Parse(staging.WrittenMemory, DocumentOptions);
        }
        catch (Exception ex) when (ex is JsonException
            or NotSupportedException
            or (FormatException and not JcsFormatException)
            or (InvalidOperationException and not ObjectDisposedException))
        {
            // The exception types System.Text.Json uses to report a value it cannot write — also
            // when a wrapped CLR object's getter or custom converter throws them — surface as
            // JcsFormatException with the original as InnerException:
            // - JsonException: e.g. an object cycle or a depth limit in the value's own metadata,
            //   or written JSON nested past the depth limit (the re-parse rejects it).
            // - NotSupportedException: a member type System.Text.Json cannot serialize (e.g.
            //   System.Type or IntPtr).
            // - FormatException: a converter could not format a value. JcsFormatException is a
            //   FormatException too and propagates as is.
            // - InvalidOperationException: writing reached WriterOptions.MaxDepth, a converter left
            //   the writer in an invalid state, or a parsed object that ValidateNode had to skip
            //   (see ValidateNode) holds an unpaired surrogate. ObjectDisposedException means the
            //   caller disposed a JsonDocument and propagates as a caller error.
            // Any other exception from caller code propagates unchanged.
            // A parsed object whose dictionary could not be built writes its original element, and
            // JsonDocument.Parse keeps duplicate names, so an exact duplicate still reaches
            // WriteObject below and is reported with its key-naming message (RFC 8785 / RFC 7493).
            throw new JcsFormatException(
                "JSON value cannot be serialized for canonicalization.", ex);
        }
        catch (ArgumentException ex)
        {
            // Utf8JsonWriter rejects a value with a plain ArgumentException. The usual cause is
            // NaN/±infinity inside a JsonValue wrapping a CLR object (e.g. a Dictionary/POCO),
            // which ValidateNode cannot see into (#47); others include an empty raw value written
            // by a converter, or a converter's own ArgumentException. System.Text.Json offers
            // nothing but message text to tell them apart, so the message names NaN/infinity only
            // as an example. Distinct from the colliding-member-name ArgumentException, which
            // ValidateNode handles per object.
            throw new JcsFormatException(
                "JSON value cannot be serialized for canonicalization: a value was rejected while writing it, such as NaN or infinity, which JSON cannot represent.",
                ex);
        }

        // Not wrapped in a catch: decoding failures are translated where each string is read
        // (ReadString/ReadName), so an exception thrown by the caller's destination propagates
        // unchanged. That covers text the write step could not validate, e.g. a caller's converter
        // forwarding raw JSON with an escaped unpaired surrogate.
        using (document)
        {
            WriteElement(document.RootElement, writer, 0);
        }
    }

    private static void ValidateOutputLimit(int maxOutputBytes)
    {
        if (maxOutputBytes < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxOutputBytes), maxOutputBytes, "Output size limit must be at least 1.");
        }
    }

    private static void ThrowIfTooDeep(int depth)
    {
        if (depth > MaxDepth)
        {
            throw new JcsFormatException(
                $"JSON nesting exceeds the canonicalization depth limit of {MaxDepth}.");
        }
    }

    private const string UnpairedSurrogateMessage =
        "JSON string contains invalid UTF-16 (unpaired surrogate); cannot canonicalize.";

    // RFC 8785 §3.2.2.2 serializes strings as UTF-8. An unpaired UTF-16 surrogate has no UTF-8
    // representation; System.Text.Json would silently substitute U+FFFD, so two distinct malformed
    // inputs could collapse to identical canonical bytes (a collision / signature-confusion vector).
    // Reject it instead. A valid surrogate PAIR (high followed by low) is left untouched, and a
    // legitimately-supplied U+FFFD is not a surrogate, so it passes through unchanged.
    private static void ThrowIfUnpairedSurrogate(string value)
    {
        for (var i = 0; i < value.Length; i++)
        {
            if (char.IsHighSurrogate(value[i]))
            {
                if (i + 1 >= value.Length || !char.IsLowSurrogate(value[i + 1]))
                {
                    throw new JcsFormatException(UnpairedSurrogateMessage);
                }

                i++; // valid pair — skip the paired low surrogate
            }
            else if (char.IsLowSurrogate(value[i]))
            {
                throw new JcsFormatException(UnpairedSurrogateMessage);
            }
        }
    }

    private static void ValidateNode(JsonNode node, int depth)
    {
        ThrowIfTooDeep(depth);

        switch (node)
        {
            case JsonObject obj:
                try
                {
                    // Enumerating a parsed JsonObject first builds its member dictionary, which
                    // throws ArgumentException when member names collide: exact duplicates, or
                    // names equal under JsonNodeOptions.PropertyNameCaseInsensitive. Force that
                    // build here so a collision skips only THIS object; its siblings must still be
                    // validated (PR #69 review: stopping the whole walk let a sibling's unpaired
                    // surrogate be written as U+FFFD). A skipped object is entirely parsed
                    // (element-backed) and cannot have been modified, so later stages still check
                    // it: exact duplicates are rejected by WriteObject with the keyed message, an
                    // unpaired surrogate or excessive depth fails the write or the re-parse, and
                    // case-insensitive collisions are distinct names to JCS and canonicalize
                    // normally.
                    _ = obj.Count;
                }
                catch (ArgumentException)
                {
                    break;
                }

                foreach (var (key, child) in obj)
                {
                    ThrowIfUnpairedSurrogate(key);
                    if (child is not null)
                    {
                        ValidateNode(child, depth + 1);
                    }
                }
                break;

            case JsonArray arr:
                foreach (var item in arr)
                {
                    if (item is not null)
                    {
                        ValidateNode(item, depth + 1);
                    }
                }
                break;

            case JsonValue val:
                if (val.TryGetValue<double>(out var d))
                {
                    if (double.IsNaN(d))
                    {
                        throw new JcsFormatException("JCS cannot represent NaN (RFC 8785 §3.2.2.3).");
                    }
                    if (double.IsPositiveInfinity(d))
                    {
                        throw new JcsFormatException("JCS cannot represent +infinity (RFC 8785 §3.2.2.3).");
                    }
                    if (double.IsNegativeInfinity(d))
                    {
                        throw new JcsFormatException("JCS cannot represent -infinity (RFC 8785 §3.2.2.3).");
                    }
                }
                else if (val.TryGetValue<float>(out var f))
                {
                    if (float.IsNaN(f))
                    {
                        throw new JcsFormatException("JCS cannot represent NaN (RFC 8785 §3.2.2.3).");
                    }
                    if (float.IsPositiveInfinity(f))
                    {
                        throw new JcsFormatException("JCS cannot represent +infinity (RFC 8785 §3.2.2.3).");
                    }
                    if (float.IsNegativeInfinity(f))
                    {
                        throw new JcsFormatException("JCS cannot represent -infinity (RFC 8785 §3.2.2.3).");
                    }
                }
                else if (val.TryGetValue<string>(out var s) && s is not null)
                {
                    ThrowIfUnpairedSurrogate(s);
                }
                else if (val.TryGetValue<char>(out var ch) && char.IsSurrogate(ch))
                {
                    // A char-backed JsonValue (e.g. JsonValue.Create('\uD800')) serializes as a
                    // one-code-unit JSON string. A single UTF-16 code unit can never form a
                    // surrogate PAIR, so any surrogate char is unpaired and has no UTF-8
                    // representation — reject it rather than let the serializer substitute U+FFFD.
                    // (TryGetValue<string>/<double>/<float> all return false for a char-backed
                    // value, so it reaches here; numbers and strings never match TryGetValue<char>.)
                    throw new JcsFormatException(UnpairedSurrogateMessage);
                }
                break;
        }
    }

    private static void WriteElement(JsonElement element, IBufferWriter<byte> writer, int depth)
    {
        ThrowIfTooDeep(depth);

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                WriteObject(element, writer, depth);
                break;
            case JsonValueKind.Array:
                WriteArray(element, writer, depth);
                break;
            case JsonValueKind.String:
                WriteString(ReadString(element), writer);
                break;
            case JsonValueKind.Number:
                WriteNumber(element, writer);
                break;
            case JsonValueKind.True:
                WriteRaw(writer, "true"u8);
                break;
            case JsonValueKind.False:
                WriteRaw(writer, "false"u8);
                break;
            case JsonValueKind.Null:
                WriteRaw(writer, "null"u8);
                break;
            case JsonValueKind.Undefined:
            default:
                throw new JcsFormatException(
                    $"JCS cannot canonicalize JSON value of kind '{element.ValueKind}'.");
        }
    }

    private static void WriteObject(JsonElement obj, IBufferWriter<byte> writer, int depth)
    {
        // Decode each member name once into an exactly sized array (GetPropertyCount is O(1) and
        // counts duplicate names), then sort. RFC 8785 §3.2.3: object member names are sorted by
        // UTF-16 code unit order, which is exactly what string.CompareOrdinal compares.
        var memberCount = obj.GetPropertyCount();
        if (memberCount == 0)
        {
            WriteRaw(writer, "{}"u8);
            return;
        }

        var members = new KeyValuePair<string, JsonElement>[memberCount];
        var index = 0;
        foreach (var property in obj.EnumerateObject())
        {
            members[index++] = new(ReadName(property), property.Value);
        }

        Array.Sort(members, static (a, b) => string.CompareOrdinal(a.Key, b.Key));

        // RFC 8785 builds on I-JSON (RFC 7493 §2.3), which forbids duplicate member names.
        // JsonDocument.Parse preserves duplicates, so reject them rather than emit both: two
        // members with the same name are non-canonical and let different parsers disagree on the
        // authoritative value — a signature-confusion vector. After the ordinal sort above, any
        // duplicate names are adjacent, so a single linear scan finds them.
        for (var i = 1; i < members.Length; i++)
        {
            if (string.Equals(members[i].Key, members[i - 1].Key, StringComparison.Ordinal))
            {
                throw new JcsFormatException(
                    $"Duplicate object member name '{members[i].Key}' is not allowed (RFC 8785 / RFC 7493).");
            }
        }

        WriteByte(writer, (byte)'{');

        for (var i = 0; i < members.Length; i++)
        {
            if (i > 0)
            {
                WriteByte(writer, (byte)',');
            }

            WriteString(members[i].Key, writer);
            WriteByte(writer, (byte)':');
            WriteElement(members[i].Value, writer, depth + 1);
        }

        WriteByte(writer, (byte)'}');
    }

    // JsonElement.GetString() and JsonProperty.Name decode the parsed JSON text and throw
    // InvalidOperationException when it escapes an unpaired UTF-16 surrogate (e.g. "\ud800"),
    // which has no UTF-8 representation. Translate that here, where the text is read, rather than
    // around the whole walk, so an exception thrown by a caller-supplied destination propagates
    // unchanged. ObjectDisposedException (also an InvalidOperationException) means the caller
    // disposed the element's JsonDocument and propagates as is.
    private static string ReadString(JsonElement element)
    {
        try
        {
            return element.GetString()!;
        }
        catch (InvalidOperationException ex) when (ex is not ObjectDisposedException)
        {
            throw new JcsFormatException(UnpairedSurrogateMessage, ex);
        }
    }

    private static string ReadName(JsonProperty property)
    {
        try
        {
            return property.Name;
        }
        catch (InvalidOperationException ex) when (ex is not ObjectDisposedException)
        {
            throw new JcsFormatException(UnpairedSurrogateMessage, ex);
        }
    }

    private static void WriteArray(JsonElement arr, IBufferWriter<byte> writer, int depth)
    {
        WriteByte(writer, (byte)'[');

        var first = true;
        foreach (var item in arr.EnumerateArray())
        {
            if (!first)
            {
                WriteByte(writer, (byte)',');
            }

            first = false;
            WriteElement(item, writer, depth + 1);
        }

        WriteByte(writer, (byte)']');
    }

    // RFC 8785 §3.2.2.3 requires every JSON number be quantized to an IEEE-754
    // double before ECMA-262 §6.1.6.1.20 (Number::toString) runs. Integer literals
    // with |x| ≤ 2^53 are exactly representable as doubles, so writing the integer
    // text directly produces the same bytes as the full helper without a float
    // round-trip. Above that boundary the integer text and the rounded double's
    // canonical form diverge — e.g. `9007199254740993` rounds to `9007199254740992`
    // — so we MUST fall through to the helper to keep two encoders byte-identical.
    private const long MaxSafeInteger = 9007199254740992L;
    private const ulong MaxSafeIntegerUnsigned = 9007199254740992UL;

    private static void WriteNumber(JsonElement num, IBufferWriter<byte> writer)
    {
        if (num.TryGetInt64(out var l) && l >= -MaxSafeInteger && l <= MaxSafeInteger)
        {
            WriteAscii(writer, l.ToString(CultureInfo.InvariantCulture));
            return;
        }

        if (num.TryGetUInt64(out var ul) && ul <= MaxSafeIntegerUnsigned)
        {
            WriteAscii(writer, ul.ToString(CultureInfo.InvariantCulture));
            return;
        }

        // Anything else — fractional, exponential, or an integer beyond ±2^53 — goes
        // through the IEEE-754 path. Integer literals so large they parse to ±∞ trip
        // the helper's defensive infinity check and throw with the documented message.
        var d = num.GetDouble();
        WriteAscii(writer, EcmaScriptNumber.ToCanonicalString(d));
    }

    private static void WriteString(string value, IBufferWriter<byte> writer)
    {
        WriteByte(writer, (byte)'"');

        // Encode the entire string to UTF-8 once, then walk the bytes. UTF-8 multibyte
        // continuation bytes all have the high bit set (>= 0x80), so the per-byte escape
        // table only acts on single-byte ASCII characters — multibyte sequences pass
        // through verbatim, which is exactly what JCS §3.2.2.2 requires.
        var maxBytes = Encoding.UTF8.GetMaxByteCount(value.Length);

        byte[]? rented = null;
        Span<byte> utf8 = maxBytes <= StackBufferThreshold
            ? stackalloc byte[StackBufferThreshold]
            : (rented = ArrayPool<byte>.Shared.Rent(maxBytes));

        var written = 0;
        try
        {
            written = Encoding.UTF8.GetBytes(value, utf8);
            WriteEscapedUtf8(writer, utf8[..written]);
        }
        finally
        {
            if (rented is not null)
            {
                // Clear the encoded document text before the array goes back to the shared pool.
                rented.AsSpan(0, written).Clear();
                ArrayPool<byte>.Shared.Return(rented);
            }
        }

        WriteByte(writer, (byte)'"');
    }

    private static void WriteEscapedUtf8(IBufferWriter<byte> writer, ReadOnlySpan<byte> utf8)
    {
        // Walk the UTF-8 bytes and escape only what RFC 8785 §3.2.2.2 strictly requires:
        // the seven short escapes (\" \\ \b \t \n \f \r) and \u00XX for control bytes
        // below U+0020. Solidus is NOT escaped. Bytes >= 0x80 are emitted as raw UTF-8.
        Span<byte> u = stackalloc byte[6] { (byte)'\\', (byte)'u', (byte)'0', (byte)'0', 0, 0 };

        var start = 0;
        for (var i = 0; i < utf8.Length; i++)
        {
            var b = utf8[i];

            ReadOnlySpan<byte> escape;
            switch (b)
            {
                case 0x22: escape = "\\\""u8; break;
                case 0x5C: escape = "\\\\"u8; break;
                case 0x08: escape = "\\b"u8; break;
                case 0x09: escape = "\\t"u8; break;
                case 0x0A: escape = "\\n"u8; break;
                case 0x0C: escape = "\\f"u8; break;
                case 0x0D: escape = "\\r"u8; break;
                default:
                    if (b < 0x20)
                    {
                        if (i > start)
                        {
                            WriteRaw(writer, utf8.Slice(start, i - start));
                        }

                        u[4] = HexNybble((b >> 4) & 0xF);
                        u[5] = HexNybble(b & 0xF);
                        WriteRaw(writer, u);
                        start = i + 1;
                    }
                    continue;
            }

            if (i > start)
            {
                WriteRaw(writer, utf8.Slice(start, i - start));
            }
            WriteRaw(writer, escape);
            start = i + 1;
        }

        if (start < utf8.Length)
        {
            WriteRaw(writer, utf8[start..]);
        }
    }

    private static byte HexNybble(int n) => (byte)(n < 10 ? '0' + n : 'a' + (n - 10));

    private static void WriteByte(IBufferWriter<byte> writer, byte b)
    {
        var span = writer.GetSpan(1);
        span[0] = b;
        writer.Advance(1);
    }

    private static void WriteRaw(IBufferWriter<byte> writer, ReadOnlySpan<byte> bytes)
    {
        var span = writer.GetSpan(bytes.Length);
        bytes.CopyTo(span);
        writer.Advance(bytes.Length);
    }

    private static void WriteAscii(IBufferWriter<byte> writer, string ascii)
    {
        var span = writer.GetSpan(ascii.Length);
        for (var i = 0; i < ascii.Length; i++)
        {
            span[i] = (byte)ascii[i];
        }

        writer.Advance(ascii.Length);
    }

    /// <summary>
    /// Forwards buffer requests to an inner writer while enforcing a maximum committed-byte
    /// count. Because every byte the canonicalizer emits is committed through
    /// <see cref="Advance"/>, this single choke point bounds the total output. The throw
    /// happens <em>before</em> the crossing bytes are committed to the inner writer, so a
    /// caller-supplied destination never receives more than the limit.
    /// </summary>
    private sealed class LimitedBufferWriter(IBufferWriter<byte> inner, int maxBytes) : IBufferWriter<byte>
    {
        private int _written;

        public void Advance(int count)
        {
            // `maxBytes - _written` is the remaining budget (always >= 0, since we throw before
            // exceeding it). Comparing this way avoids any int overflow on `_written + count`.
            if (count > maxBytes - _written)
            {
                throw new JcsFormatException(
                    $"Canonical output exceeds the limit of {maxBytes} bytes.");
            }

            _written += count;
            inner.Advance(count);
        }

        public Memory<byte> GetMemory(int sizeHint = 0) => inner.GetMemory(sizeHint);

        public Span<byte> GetSpan(int sizeHint = 0) => inner.GetSpan(sizeHint);
    }

    /// <summary>
    /// An <see cref="IBufferWriter{T}"/> over arrays rented from <see cref="ArrayPool{T}.Shared"/>,
    /// used to stage a node's JSON for re-parsing without allocating a new, growing buffer on every
    /// call. Disposing it returns the array; written bytes are cleared first, because they hold the
    /// document's content.
    /// </summary>
    private sealed class PooledBufferWriter(int initialCapacity) : IBufferWriter<byte>, IDisposable
    {
        private byte[] _buffer = ArrayPool<byte>.Shared.Rent(initialCapacity);
        private int _written;

        public ReadOnlyMemory<byte> WrittenMemory => _buffer.AsMemory(0, _written);

        public void Advance(int count)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            if (count > _buffer.Length - _written)
            {
                throw new InvalidOperationException("Cannot advance past the end of the buffer.");
            }

            _written += count;
        }

        public Memory<byte> GetMemory(int sizeHint = 0)
        {
            EnsureCapacity(sizeHint);
            return _buffer.AsMemory(_written);
        }

        public Span<byte> GetSpan(int sizeHint = 0)
        {
            EnsureCapacity(sizeHint);
            return _buffer.AsSpan(_written);
        }

        public void Dispose()
        {
            var buffer = _buffer;
            var written = _written;
            _buffer = [];
            _written = 0;
            Return(buffer, written);
        }

        private void EnsureCapacity(int sizeHint)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(sizeHint);
            var needed = Math.Max(sizeHint, 1);
            if (needed <= _buffer.Length - _written)
            {
                return;
            }

            // Grow by doubling, but always to at least the requested size. No array can hold more
            // than Array.MaxLength bytes, so a larger JSON value cannot be canonicalized.
            var required = (long)_written + needed;
            if (required > Array.MaxLength)
            {
                throw new JcsFormatException("JSON value is too large to canonicalize.");
            }

            var newSize = (int)Math.Min(Math.Max(required, (long)_buffer.Length * 2), Array.MaxLength);
            var grown = ArrayPool<byte>.Shared.Rent(newSize);
            _buffer.AsSpan(0, _written).CopyTo(grown);
            Return(_buffer, _written);
            _buffer = grown;
        }

        private static void Return(byte[] buffer, int written)
        {
            if (buffer.Length == 0)
            {
                return;
            }

            buffer.AsSpan(0, written).Clear();
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
