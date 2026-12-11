// Native AOT smoke test for NetCid (#65). See NetCid.AotSmokeTest.csproj for how CI uses it.
// Every check compares against a known answer; the process exits 1 if any check fails.

using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using NetCid;

// The checks only prove something when reflection-based serialization is off, as it is under
// native AOT, trimming and .NET 10 file-based apps.
if (JsonSerializer.IsReflectionEnabledByDefault)
{
    Console.WriteLine("FAIL reflection-based System.Text.Json serialization is enabled; this smoke test must run with it disabled.");
    return 1;
}

var failures = 0;

// RFC 8785 §3.2.2 sample input and its canonical form.
const string Rfc8785Input = "{\"numbers\":[333333333.33333329,1E30,4.50,2e-3,0.000000000000000000000000001],\"string\":\"\\u20ac$\\u000F\\u000aA'\\u0042\\u0022\\u005c\\\\\\\"\\/\",\"literals\":[null,true,false]}";
const string Rfc8785Canonical = "{\"literals\":[null,true,false],\"numbers\":[333333333.3333333,1e+30,4.5,0.002,1e-27],\"string\":\"€$\\u000f\\nA'B\\\"\\\\\\\\\\\"/\"}";
const string Rfc8785Cid = "bafkreibnlya2gggq6cdzvnliys7crheld5so7cjbuu6ge56v4buzpc5kzm";

Check("JsonNode (parsed)", () => Utf8(JcsCanonicalizer.Canonicalize(JsonNode.Parse(Rfc8785Input))), Rfc8785Canonical);
Check("JsonNode (parsed), maxOutputBytes", () => Utf8(JcsCanonicalizer.Canonicalize(JsonNode.Parse(Rfc8785Input), 4096)), Rfc8785Canonical);
Check("JsonNode (parsed), IBufferWriter", () => ToUtf8(w => JcsCanonicalizer.Canonicalize(JsonNode.Parse(Rfc8785Input), w)), Rfc8785Canonical);
Check("JsonNode (parsed), IBufferWriter + maxOutputBytes", () => ToUtf8(w => JcsCanonicalizer.Canonicalize(JsonNode.Parse(Rfc8785Input), w, 4096)), Rfc8785Canonical);
Check("JsonElement", () => Utf8(JcsCanonicalizer.Canonicalize(JsonDocument.Parse(Rfc8785Input).RootElement)), Rfc8785Canonical);
Check(
    "JsonNode (built from primitives)",
    () => Utf8(JcsCanonicalizer.Canonicalize(new JsonObject { ["b"] = 1.5, ["a"] = new JsonArray(1, "x", true, null), ["c"] = JsonValue.Create('é') })),
    "{\"a\":[1,\"x\",true,null],\"b\":1.5,\"c\":\"é\"}");
Check(
    "JsonValue wrapping a JsonElement",
    () => Utf8(JcsCanonicalizer.Canonicalize(new JsonArray(JsonValue.Create(JsonDocument.Parse("1E30").RootElement)))),
    "[1e+30]");
Check(
    "JsonValue wrapping a CLR object (source-generated metadata)",
    () => Utf8(JcsCanonicalizer.Canonicalize(JsonValue.Create(new Payload("Ada", 2.5), SmokeJsonContext.Default.Payload))),
    "{\"amount\":2.5,\"name\":\"Ada\"}");
Check("null JsonNode", () => Utf8(JcsCanonicalizer.Canonicalize((JsonNode?)null)), "null");
Check("Cid.FromCanonicalJson", () => Cid.FromCanonicalJson(JsonNode.Parse(Rfc8785Input)).ToString(), Rfc8785Cid);

ThrowsJcsFormatException("NaN", () => JcsCanonicalizer.Canonicalize(JsonValue.Create(double.NaN)));
ThrowsJcsFormatException("duplicate member name", () => JcsCanonicalizer.Canonicalize(JsonNode.Parse("{\"a\":1,\"a\":2}")));
ThrowsJcsFormatException("unpaired surrogate", () => JcsCanonicalizer.Canonicalize(JsonValue.Create("\uD800")));
ThrowsJcsFormatException("nesting depth limit", () =>
{
    JsonNode node = 1;
    for (var i = 0; i < 65; i++)
    {
        node = new JsonArray(node);
    }

    JcsCanonicalizer.Canonicalize(node);
});
ThrowsJcsFormatException("output size limit", () => JcsCanonicalizer.Canonicalize(JsonNode.Parse(Rfc8785Input), 8));

Console.WriteLine(failures == 0 ? "All checks passed." : $"{failures} check(s) failed.");
return failures == 0 ? 0 : 1;

void Check(string name, Func<string> actual, string expected)
{
    string result;
    try
    {
        result = actual();
    }
    catch (Exception ex)
    {
        result = $"threw {ex.GetType().FullName}: {ex.Message}";
    }

    Report(name, result, expected);
}

void ThrowsJcsFormatException(string name, Action action)
{
    string result;
    try
    {
        action();
        result = "no exception";
    }
    catch (JcsFormatException)
    {
        result = nameof(JcsFormatException);
    }
    catch (Exception ex)
    {
        result = $"threw {ex.GetType().FullName}: {ex.Message}";
    }

    Report(name, result, nameof(JcsFormatException));
}

void Report(string name, string actual, string expected)
{
    if (actual == expected)
    {
        Console.WriteLine($"PASS {name}");
        return;
    }

    failures++;
    Console.WriteLine($"FAIL {name}");
    Console.WriteLine($"     expected: {expected}");
    Console.WriteLine($"     actual:   {actual}");
}

static string Utf8(byte[] bytes) => Encoding.UTF8.GetString(bytes);

static string ToUtf8(Action<IBufferWriter<byte>> write)
{
    var writer = new ArrayBufferWriter<byte>();
    write(writer);
    return Encoding.UTF8.GetString(writer.WrittenSpan);
}

internal sealed record Payload(string Name, double Amount);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Payload))]
internal sealed partial class SmokeJsonContext : JsonSerializerContext;
