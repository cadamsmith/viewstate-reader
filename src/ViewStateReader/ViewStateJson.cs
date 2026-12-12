using System.Globalization;
using System.Runtime.CompilerServices;

namespace ViewStateReader;

/// <summary>Writes decoded ViewState as JSON, for reading and for diffing two pages' state.</summary>
/// <remarks>
/// Shape: strings, numbers, booleans and null as themselves; everything else as a one-property object naming what it
/// is, such as <c>{"pair":[a,b]}</c>, <c>{"unit":"10px"}</c> or <c>{"array":{"type":"…","items":[…]}}</c>.
/// <c>BinaryFormatter</c> payloads show only their length unless <c>includeBinary</c> is set, because they can hold
/// anything, including personal data.
/// </remarks>
public static class ViewStateJson
{
    /// <summary>The decoded state and its signature summary as indented JSON.</summary>
    /// <exception cref="InsufficientExecutionStackException">
    /// The state nests too deeply for the calling thread's stack. Decoding on the same thread stops first.
    /// </exception>
    public static string Write(DecodedViewState state) => Write(state, includeBinary: false);

    /// <inheritdoc cref="Write(DecodedViewState)"/>
    /// <param name="state">The decoded state.</param>
    /// <param name="includeBinary">
    /// Include <c>BinaryFormatter</c> payloads as base64. They are never deserialized, but can hold personal data.
    /// </param>
    public static string Write(DecodedViewState state, bool includeBinary)
    {
        if (state is null)
        {
            throw new ArgumentNullException(nameof(state));
        }

        var writer = new JsonText();
        writer.WriteStartObject();
        writer.WritePropertyName("signature");
        if (state.Signature.Length == 0)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteStartObject();
            writer.WriteNumber("length", state.Signature.Length);
            writer.WriteString("algorithmGuess", state.SignatureAlgorithmGuess);
            writer.WriteBoolean("verified", false);
            writer.WriteEndObject();
        }

        writer.WritePropertyName("state");
        WriteNode(writer, state.Root, includeBinary);
        writer.WriteEndObject();
        return writer.ToString();
    }

    /// <summary>Writes one node.</summary>
    internal static void WriteNode(JsonText writer, ViewStateNode? node, bool includeBinary = false)
    {
        if (writer is null)
        {
            throw new ArgumentNullException(nameof(writer));
        }

        if (node is null)
        {
            writer.WriteNullValue();
            return;
        }

        RuntimeHelpers.EnsureSufficientExecutionStack();

        switch (node.Value)
        {
            case null when node.Token == ViewStateToken.Null:
                writer.WriteNullValue();
                return;
            case string s when node.Token == ViewStateToken.StringFormatted:
                writer.WriteStartObject();
                writer.WriteStartObject("formatted");
                writer.WriteString("type", node.TypeName);
                writer.WriteString("value", s);
                writer.WriteEndObject();
                writer.WriteEndObject();
                return;
            case string s:
                writer.WriteStringValue(s);
                return;
            case bool b:
                writer.WriteBooleanValue(b);
                return;
            case int i when node.Token == ViewStateToken.IntEnum:
                writer.WriteStartObject();
                writer.WriteStartObject("enum");
                writer.WriteString("type", node.TypeName);
                writer.WriteNumber("value", i);
                writer.WriteEndObject();
                writer.WriteEndObject();
                return;
            case int i:
                writer.WriteNumberValue(i);
                return;
            case short i:
                writer.WriteNumberValue(i);
                return;
            case byte i:
                writer.WriteNumberValue(i);
                return;
            case double d:
                WriteNumberOrString(writer, d);
                return;
            case float f:
                WriteNumberOrString(writer, f);
                return;
            case char c:
                Single(writer, "char", c.ToString());
                return;
            case DateTime d:
                Single(writer, "dateTime", d.ToString("o", CultureInfo.InvariantCulture));
                return;
            case ViewStateUnit u:
                Single(writer, "unit", u.ToString());
                return;
            case ViewStateColor c:
                Single(writer, "color", c.ToString());
                return;
            case byte[] bytes:
                writer.WriteStartObject();
                writer.WriteStartObject("binarySerialized");
                writer.WriteNumber("length", bytes.Length);
                if (includeBinary)
                {
                    writer.WriteBase64String("bytes", bytes);
                }

                writer.WriteEndObject();
                writer.WriteEndObject();
                return;
        }

        switch (node.Token)
        {
            case ViewStateToken.Pair:
                Items(writer, "pair", node, includeBinary);
                return;
            case ViewStateToken.Triplet:
                Items(writer, "triplet", node, includeBinary);
                return;
            case ViewStateToken.ArrayList:
            case ViewStateToken.StringArray:
                writer.WriteStartArray();
                foreach (var item in node.Items)
                {
                    WriteNode(writer, item, includeBinary);
                }

                writer.WriteEndArray();
                return;
            case ViewStateToken.Array:
            case ViewStateToken.SparseArray:
                writer.WriteStartObject();
                writer.WriteStartObject(node.Token == ViewStateToken.Array ? "array" : "sparseArray");
                writer.WriteString("type", node.TypeName);
                writer.WriteStartArray("items");
                foreach (var item in node.Items)
                {
                    WriteNode(writer, item, includeBinary);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
                writer.WriteEndObject();
                return;
            case ViewStateToken.Hashtable:
            case ViewStateToken.HybridDictionary:
                writer.WriteStartObject();
                writer.WriteStartArray("dictionary");
                foreach (var entry in node.Entries)
                {
                    writer.WriteStartObject();
                    writer.WritePropertyName("key");
                    WriteNode(writer, entry.Key, includeBinary);
                    writer.WritePropertyName("value");
                    WriteNode(writer, entry.Value, includeBinary);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
                return;
            case ViewStateToken.Type:
                Single(writer, "type", node.TypeName ?? string.Empty);
                return;
            default:
                Single(writer, "token", node.Token.ToString());
                return;
        }
    }

    private static void Items(JsonText writer, string name, ViewStateNode node, bool includeBinary)
    {
        writer.WriteStartObject();
        writer.WriteStartArray(name);
        foreach (var item in node.Items)
        {
            WriteNode(writer, item, includeBinary);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void Single(JsonText writer, string name, string value)
    {
        writer.WriteStartObject();
        writer.WriteString(name, value);
        writer.WriteEndObject();
    }

    // JSON has no NaN or infinity.
    private static void WriteNumberOrString(JsonText writer, double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));
        }
        else
        {
            writer.WriteNumberValue(value);
        }
    }
}
