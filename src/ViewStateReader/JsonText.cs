using System.Globalization;
using System.Text;

namespace ViewStateReader;

/// <summary>
/// A small indented JSON writer with the few methods <see cref="ViewStateJson"/> needs, named as on
/// <c>Utf8JsonWriter</c>. Hand-written so the library has no package dependencies: on .NET Framework,
/// System.Text.Json brings System.Memory, System.Buffers and others that a legacy app often has at other versions,
/// and a module dropped into that app cannot add the binding redirects.
/// </summary>
/// <remarks>
/// Output matches <c>Utf8JsonWriter</c> with <c>Indented</c> and <c>UnsafeRelaxedJsonEscaping</c>: two-space indent,
/// <c>"name": value</c>, and only quotes, backslashes and control characters escaped. Callers write well-formed
/// sequences; it does not check them.
/// </remarks>
internal sealed class JsonText
{
    private static readonly string NewLine = Environment.NewLine;

    private readonly StringBuilder _text = new();
    private int _depth;
    private bool _empty = true; // the current container has nothing in it yet
    private bool _afterName;

    public override string ToString() => _text.ToString();

    public void WriteStartObject() => Start('{');

    public void WriteStartObject(string name)
    {
        WritePropertyName(name);
        Start('{');
    }

    public void WriteEndObject() => End('}');

    public void WriteStartArray() => Start('[');

    public void WriteStartArray(string name)
    {
        WritePropertyName(name);
        Start('[');
    }

    public void WriteEndArray() => End(']');

    public void WritePropertyName(string name)
    {
        BeforeValue();
        Quoted(name);
        _text.Append(": ");
        _afterName = true;
    }

    public void WriteNullValue() => Raw("null");

    public void WriteBooleanValue(bool value) => Raw(value ? "true" : "false");

    public void WriteNumberValue(int value) => Raw(value.ToString(CultureInfo.InvariantCulture));

    /// <summary>Shortest text that reads back as the same double; G17 where R does not round-trip (.NET Framework).</summary>
    public void WriteNumberValue(double value)
    {
        var text = value.ToString("R", CultureInfo.InvariantCulture);
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var back) || !back.Equals(value))
        {
            text = value.ToString("G17", CultureInfo.InvariantCulture);
        }

        Raw(text);
    }

    public void WriteStringValue(string? value)
    {
        if (value is null)
        {
            WriteNullValue();
            return;
        }

        BeforeValue();
        Quoted(value);
    }

    public void WriteString(string name, string? value)
    {
        WritePropertyName(name);
        WriteStringValue(value);
    }

    public void WriteNumber(string name, int value)
    {
        WritePropertyName(name);
        WriteNumberValue(value);
    }

    public void WriteBoolean(string name, bool value)
    {
        WritePropertyName(name);
        WriteBooleanValue(value);
    }

    public void WriteBase64String(string name, byte[] bytes) => WriteString(name, Convert.ToBase64String(bytes));

    private void Start(char open)
    {
        BeforeValue();
        _text.Append(open);
        _depth++;
        _empty = true;
    }

    private void End(char close)
    {
        _depth--;
        if (!_empty)
        {
            _text.Append(NewLine).Append(' ', _depth * 2);
        }

        _text.Append(close);
        _empty = false;
    }

    private void Raw(string text)
    {
        BeforeValue();
        _text.Append(text);
    }

    /// <summary>A comma, new line and indent before each item in a container; nothing after a property name.</summary>
    private void BeforeValue()
    {
        if (_afterName)
        {
            _afterName = false;
            return;
        }

        if (_depth > 0)
        {
            if (!_empty)
            {
                _text.Append(',');
            }

            _text.Append(NewLine).Append(' ', _depth * 2);
        }

        _empty = false;
    }

    private void Quoted(string value)
    {
        _text.Append('"');
        foreach (var c in value)
        {
            switch (c)
            {
                case '"':
                    _text.Append("\\\"");
                    break;
                case '\\':
                    _text.Append("\\\\");
                    break;
                case '\n':
                    _text.Append("\\n");
                    break;
                case '\r':
                    _text.Append("\\r");
                    break;
                case '\t':
                    _text.Append("\\t");
                    break;
                case '\b':
                    _text.Append("\\b");
                    break;
                case '\f':
                    _text.Append("\\f");
                    break;
                case < ' ':
                    _text.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                    break;
                default:
                    _text.Append(c);
                    break;
            }
        }

        _text.Append('"');
    }
}
