using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ViewStateReader;

/// <summary>Finds the ViewState hidden fields in a rendered Web Forms page.</summary>
public static class ViewStateFields
{
    private static readonly Regex InputTag = new(
        @"<input\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

    private static readonly Regex Attribute = new(
        @"\b(?<name>name|id|value)\s*=\s*(?:""(?<v>[^""]*)""|'(?<v>[^']*)'|(?<v>[^\s>]+))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(2));

    /// <summary>
    /// The page's <c>__VIEWSTATE</c> value, or <see langword="null"/> when it has none. A page that splits ViewState
    /// across fields (<c>MaxPageStateFieldLength</c>: <c>__VIEWSTATE</c>, <c>__VIEWSTATE1</c>, … with
    /// <c>__VIEWSTATEFIELDCOUNT</c>) has the parts joined back together.
    /// </summary>
    public static string? FindViewState(string html) => Find(html, "__VIEWSTATE");

    /// <summary>The page's <c>__EVENTVALIDATION</c> value, or <see langword="null"/> when it has none.</summary>
    public static string? FindEventValidation(string html) => Find(html, "__EVENTVALIDATION");

    /// <summary>Every hidden input's value by its name (or id when it has no name), HTML-decoded.</summary>
    public static IReadOnlyDictionary<string, string> FindInputs(string html)
    {
        if (html is null)
        {
            throw new ArgumentNullException(nameof(html));
        }

        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match tag in InputTag.Matches(html))
        {
            string? name = null, id = null, value = null;
            foreach (Match attribute in Attribute.Matches(tag.Value))
            {
                var text = WebUtility.HtmlDecode(attribute.Groups["v"].Value);
                switch (attribute.Groups["name"].Value.ToUpperInvariant())
                {
                    case "NAME":
                        name ??= text;
                        break;
                    case "ID":
                        id ??= text;
                        break;
                    default:
                        value ??= text;
                        break;
                }
            }

            var key = name ?? id;
            if (key is not null && !fields.ContainsKey(key))
            {
                fields[key] = value ?? string.Empty;
            }
        }

        return fields;
    }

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
