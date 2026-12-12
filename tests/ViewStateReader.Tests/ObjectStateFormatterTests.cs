#if NETFRAMEWORK
using System.Collections;
using System.Collections.Specialized;
using System.Drawing;
using System.IO;
using System.Web.UI;
using System.Web.UI.WebControls;

namespace ViewStateReader.Tests;

/// <summary>
/// Decodes bytes written by the real <c>System.Web.UI.ObjectStateFormatter</c> of .NET Framework, from object graphs
/// built here. Only <c>Serialize</c> is called: this repo never deserializes (CLAUDE.md, "Never deserialize").
/// <c>Serialize(Stream, object)</c> adds no MAC and no encryption, so there is no signature.
/// </summary>
public class ObjectStateFormatterTests
{
    private static DecodedViewState Serialize(object? graph)
    {
        using var stream = new MemoryStream();
        new ObjectStateFormatter().Serialize(stream, graph);
        var state = ViewStateDecoder.Decode(stream.ToArray());
        state.Signature.ShouldBeEmpty();
        _ = ViewStateJson.Write(state, includeBinary: true); // every decoded state must also write as JSON
        return state;
    }

    [Fact]
    public void Scalars()
    {
        var date = new DateTime(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc);
        var items = Serialize(new ArrayList
        {
            (short)-2, 300, -1, (byte)7, 'é', '€', "héllo", date, 1.5, 2.5f, null, string.Empty, 0, true, false,
        }).Root.Items;

        items.Select(i => i!.Token).ShouldBe(
        [
            ViewStateToken.Int16, ViewStateToken.Int32, ViewStateToken.Int32, ViewStateToken.Byte, ViewStateToken.Char,
            ViewStateToken.Char, ViewStateToken.String, ViewStateToken.DateTime, ViewStateToken.Double,
            ViewStateToken.Single, ViewStateToken.Null, ViewStateToken.EmptyString, ViewStateToken.ZeroInt32,
            ViewStateToken.True, ViewStateToken.False,
        ]);
        items.Select(i => i!.Value).ShouldBe(
            [(short)-2, 300, -1, (byte)7, 'é', '€', "héllo", date, 1.5, 2.5f, null, string.Empty, 0, true, false]);
    }

    [Fact]
    public void Colors_and_units()
    {
        var items = Serialize(new ArrayList
        {
            Color.FromArgb(unchecked((int)0xFF336699)), Color.Red, Color.Empty,
            Unit.Pixel(10), Unit.Percentage(50), Unit.Empty,
        }).Root.Items;

        items[0]!.Value.ShouldBe(ViewStateColor.FromArgb(unchecked((int)0xFF336699)));
        items[1]!.Value.ShouldBe(ViewStateColor.FromKnownColor((int)KnownColor.Red));
        items[2]!.Value.ShouldBe(ViewStateColor.Empty);
        items[3]!.Value.ShouldBe(new ViewStateUnit(10, (int)UnitType.Pixel));
        items[4]!.Value.ShouldBe(new ViewStateUnit(50, (int)UnitType.Percentage));
        items[5]!.Token.ShouldBe(ViewStateToken.EmptyUnit);
    }

    [Fact]
    public void Pairs_triplets_and_dictionaries()
    {
        var hybrid = new HybridDictionary { ["a"] = 1 };
        var hashtable = new Hashtable { ["b"] = true };
        var root = Serialize(new Pair(new Triplet("x", hybrid, hashtable), null)).Root;

        root.Token.ShouldBe(ViewStateToken.Pair);
        root.Items[1]!.Token.ShouldBe(ViewStateToken.Null);
        var triplet = root.Items[0]!;
        triplet.Items[0]!.Value.ShouldBe("x");
        triplet.Items[1]!.Token.ShouldBe(ViewStateToken.HybridDictionary);
        triplet.Items[1]!.Entries.ShouldHaveSingleItem().Key.Value.ShouldBe("a");
        triplet.Items[1]!.Entries[0].Value.Value.ShouldBe(1);
        triplet.Items[2]!.Token.ShouldBe(ViewStateToken.Hashtable);
        triplet.Items[2]!.Entries[0].Value.Value.ShouldBe(true);
    }

    [Fact]
    public void Arrays_use_the_known_types()
    {
        var items = Serialize(new ArrayList
        {
            new object[] { 1, "two" },        // Array of object: type reference 0, never added
            new string?[] { "a", null },            // string[] with a null: Array of string, type reference 2
            new[] { "a", "b" },               // string[] without nulls: StringArray
            new object?[10] { null, null, null, null, null, null, null, "x", null, null }, // mostly nulls: SparseArray
            new[] { new Uri("http://localhost/") }, // a type the stream has to add: index 4
            new[] { new Uri("http://localhost/b") }, // the same type again: a reference to index 4
        }).Root.Items;

        items[0]!.Token.ShouldBe(ViewStateToken.Array);
        items[0]!.TypeName.ShouldBe("System.Object");
        items[0]!.Items.Select(i => i!.Value).ShouldBe([1, "two"]);
        items[1]!.Token.ShouldBe(ViewStateToken.Array);
        items[1]!.TypeName.ShouldBe("System.String");
        items[2]!.Token.ShouldBe(ViewStateToken.StringArray);
        items[2]!.Items.Select(i => i!.Value).ShouldBe(["a", "b"]);
        items[3]!.Token.ShouldBe(ViewStateToken.SparseArray);
        items[3]!.Items.Count.ShouldBe(10);
        items[3]!.Items[7]!.Value.ShouldBe("x");
        items[4]!.TypeName.ShouldBe(typeof(Uri).AssemblyQualifiedName);
        items[5]!.TypeName.ShouldBe(typeof(Uri).AssemblyQualifiedName);
    }

    [Fact]
    public void Types_enums_and_formatted_values()
    {
        var guid = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");
        var items = Serialize(new ArrayList { typeof(string), TextBoxMode.MultiLine, guid }).Root.Items;

        items[0]!.Token.ShouldBe(ViewStateToken.Type);
        items[0]!.TypeName.ShouldBe("System.String");
        items[1]!.Token.ShouldBe(ViewStateToken.IntEnum);
        items[1]!.TypeName.ShouldBe("System.Web.UI.WebControls.TextBoxMode"); // System.Web: full name only
        items[1]!.Value.ShouldBe((int)TextBoxMode.MultiLine);
        items[2]!.Token.ShouldBe(ViewStateToken.StringFormatted);
        items[2]!.TypeName.ShouldBe(typeof(Guid).AssemblyQualifiedName);
        items[2]!.Value.ShouldBe(guid.ToString());
    }

    [Fact]
    public void Indexed_strings_past_the_table_size()
    {
        var strings = Enumerable.Range(0, 300).Select(i => "s" + i.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Concat(["s299", "s0", "s100", "s299"])
            .ToList();
        var list = new ArrayList();
        foreach (var s in strings)
        {
            list.Add(new IndexedString(s));
        }

        var items = Serialize(list).Root.Items;

        items.Select(i => i!.Value).ShouldBe(strings);
        items.Skip(300).ShouldContain(i => i!.Token == ViewStateToken.IndexedString);
    }

    [Fact]
    public void Binary_serialized_values_stay_bytes()
    {
        // List<int> has no TypeConverter to and from string, so the formatter falls back to BinaryFormatter.
        var node = Serialize(new List<int> { 1, 2 }).Root;

        node.Token.ShouldBe(ViewStateToken.BinarySerialized);
        node.Value.ShouldBeOfType<byte[]>().ShouldNotBeEmpty();
    }
}
#endif
