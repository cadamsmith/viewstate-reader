using System.Globalization;
using System.Net;
using System.Text;

namespace ViewStateReader;

/// <summary>Finds the ViewState hidden fields in a rendered Web Forms page.</summary>
public static class ViewStateFields
{
    /// <summary>
    /// The page's <c>__VIEWSTATE</c> value, or <see langword="null"/> when it has none. A page that splits ViewState
    /// across fields (<c>MaxPageStateFieldLength</c>: <c>__VIEWSTATE</c>, <c>__VIEWSTATE1</c>, … with
    /// <c>__VIEWSTATEFIELDCOUNT</c>) has the parts joined back together.
    /// </summary>
    public static string? FindViewState(string html) => Find(html, "__VIEWSTATE");

    /// <summary>The page's <c>__EVENTVALIDATION</c> value, or <see langword="null"/> when it has none.</summary>
    public static string? FindEventValidation(string html) => Find(html, "__EVENTVALIDATION");

    /// <summary>
    /// Every hidden input's value by its name (or id when it has no name), HTML-decoded. Only inputs with
    /// <c>type="hidden"</c> (in any case) count; when a name repeats, the first one in the page wins. Use
    /// <see cref="FindInputList"/> for the inputs in page order.
    /// </summary>
    public static IReadOnlyDictionary<string, string> FindInputs(string html)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var field in FindInputList(html))
        {
            if (!fields.ContainsKey(field.Key))
            {
                fields[field.Key] = field.Value;
            }
        }

        return fields;
    }

    /// <summary>
    /// Every hidden input as a name/value pair, in page order, repeated names included: the order a browser posts
    /// them in. The name is the input's <c>name</c>, or its <c>id</c> when it has no name; an input with neither is
    /// left out. Values are HTML-decoded. Only inputs with <c>type="hidden"</c> (in any case) count.
    /// </summary>
    public static IReadOnlyList<KeyValuePair<string, string>> FindInputList(string html)
    {
        if (html is null)
        {
            throw new ArgumentNullException(nameof(html));
        }

        var fields = new List<KeyValuePair<string, string>>();
        var position = 0;
        while (NextInput(html, ref position, out var type, out var name, out var id, out var value))
        {
            if (!string.Equals(type, "hidden", StringComparison.OrdinalIgnoreCase))
            {
                continue; // a text box, button, check box, …: not page state, and must not shadow a hidden field
            }

            if ((name ?? id) is { } key)
            {
                fields.Add(new KeyValuePair<string, string>(key, value ?? string.Empty));
            }
        }

        return fields;
    }

    /// <summary>
    /// The page's state fields as raw name/value pairs, in page order: what a postback from this page must carry back.
    /// They are <c>__VIEWSTATE</c> and its split parts <c>__VIEWSTATE1</c> … <c>__VIEWSTATEn</c>,
    /// <c>__VIEWSTATEFIELDCOUNT</c>, <c>__VIEWSTATEENCRYPTED</c>, <c>__EVENTVALIDATION</c> and
    /// <c>__PREVIOUSPAGE</c>, from hidden inputs only. Split parts are not joined (see <see cref="FindViewState"/>
    /// for that). Values are HTML-decoded, as a browser would post them.
    /// </summary>
    public static IReadOnlyList<KeyValuePair<string, string>> FindStateFields(string html)
    {
        var fields = new List<KeyValuePair<string, string>>();
        foreach (var field in FindInputList(html))
        {
            if (IsStateField(field.Key))
            {
                fields.Add(field);
            }
        }

        return fields;
    }

    private static bool IsStateField(string name)
    {
        switch (name)
        {
            case "__VIEWSTATE":
            case "__VIEWSTATEFIELDCOUNT":
            case "__VIEWSTATEENCRYPTED":
            case "__EVENTVALIDATION":
            case "__PREVIOUSPAGE":
                return true;
        }

        const string prefix = "__VIEWSTATE"; // a split part: the prefix, then the part's number
        if (name.Length == prefix.Length || !name.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        for (var i = prefix.Length; i < name.Length; i++)
        {
            if (name[i] is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Reads the next <c>&lt;input&gt;</c> tag from <paramref name="position"/>: one pass, no regular expressions, so
    /// it takes time linear in the page whatever the page holds. Attribute values follow HTML: quoted with either
    /// quote (a <c>&gt;</c> inside the quotes does not end the tag) or unquoted up to whitespace or <c>&gt;</c>.
    /// </summary>
    private static bool NextInput(
        string html, ref int position, out string? type, out string? name, out string? id, out string? value)
    {
        type = name = id = value = null;
        while (true)
        {
            var start = html.IndexOf("<input", position, StringComparison.OrdinalIgnoreCase);
            if (start < 0)
            {
                position = html.Length;
                return false;
            }

            var i = start + "<input".Length;
            if (i < html.Length && !IsSpace(html[i]) && html[i] != '/' && html[i] != '>')
            {
                position = i; // <inputs, <input-x: not an input tag
                continue;
            }

            while (true)
            {
                while (i < html.Length && (IsSpace(html[i]) || html[i] == '/'))
                {
                    i++;
                }

                if (i >= html.Length)
                {
                    position = html.Length; // the tag never closes, so no later tag can either
                    return false;
                }

                if (html[i] == '>')
                {
                    position = i + 1;
                    return true;
                }

                var nameStart = i;
                while (i < html.Length && !IsSpace(html[i]) && html[i] is not ('=' or '>' or '/'))
                {
                    i++;
                }

                var attribute = html.Substring(nameStart, i - nameStart);
                while (i < html.Length && IsSpace(html[i]))
                {
                    i++;
                }

                if (i >= html.Length || html[i] != '=')
                {
                    continue; // an attribute without a value
                }

                i++;
                while (i < html.Length && IsSpace(html[i]))
                {
                    i++;
                }

                int valueStart, valueEnd;
                if (i < html.Length && html[i] is '"' or '\'')
                {
                    var close = html.IndexOf(html[i], i + 1);
                    if (close < 0)
                    {
                        position = html.Length; // an unclosed quote runs to the end: the tag never closes
                        return false;
                    }

                    valueStart = i + 1;
                    valueEnd = close;
                    i = close + 1;
                }
                else
                {
                    valueStart = i;
                    while (i < html.Length && !IsSpace(html[i]) && html[i] != '>')
                    {
                        i++;
                    }

                    valueEnd = i;
                }

                if (string.Equals(attribute, "type", StringComparison.OrdinalIgnoreCase))
                {
                    type ??= Value();
                }
                else if (string.Equals(attribute, "name", StringComparison.OrdinalIgnoreCase))
                {
                    name ??= Value();
                }
                else if (string.Equals(attribute, "id", StringComparison.OrdinalIgnoreCase))
                {
                    id ??= Value();
                }
                else if (string.Equals(attribute, "value", StringComparison.OrdinalIgnoreCase))
                {
                    value ??= Value();
                }

                string Value() => WebUtility.HtmlDecode(html.Substring(valueStart, valueEnd - valueStart));
            }
        }
    }

    private static bool IsSpace(char c) => c is ' ' or '\t' or '\n' or '\r' or '\f';

    private static string? Find(string html, string field)
    {
        var fields = FindInputs(html);
        if (!fields.TryGetValue(field, out var first))
        {
            return null;
        }

        if (!fields.TryGetValue(field + "FIELDCOUNT", out var countText)
            || !int.TryParse(countText, NumberStyles.None, CultureInfo.InvariantCulture, out var count)
            || count <= 1)
        {
            return first;
        }

        var joined = new StringBuilder(first);
        for (var i = 1; i < count; i++)
        {
            if (!fields.TryGetValue(field + i.ToString(CultureInfo.InvariantCulture), out var part))
            {
                return null; // a part is missing: the value cannot be put back together
            }

            joined.Append(part);
        }

        return joined.ToString();
    }
}
