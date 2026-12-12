namespace ViewStateReader.Tests;

public class FieldsAndJsonTests
{
    [Fact]
    public void Finds_the_viewstate_field_in_a_page()
    {
        const string html = """
            <form method="post" action="./Default.aspx" id="form1">
            <input type="hidden" name="__VIEWSTATE" id="__VIEWSTATE" value="/wEPBQVhYmNkZQ9nAgE=" />
            <input type='hidden' name='__EVENTVALIDATION' value='/wFk' />
            """;

        ViewStateFields.FindViewState(html).ShouldBe("/wEPBQVhYmNkZQ9nAgE=");
        ViewStateFields.FindEventValidation(html).ShouldBe("/wFk");
    }

    [Fact]
    public void Joins_viewstate_split_across_fields()
    {
        const string html = """
            <input type="hidden" name="__VIEWSTATEFIELDCOUNT" value="3" />
            <input type="hidden" name="__VIEWSTATE" value="/wEPBQ" />
            <input type="hidden" name="__VIEWSTATE1" value="VhYmNkZQ" />
            <input type="hidden" name="__VIEWSTATE2" value="9nAgE=" />
            """;

        ViewStateFields.FindViewState(html).ShouldBe("/wEPBQVhYmNkZQ9nAgE=");
    }

    [Fact]
    public void A_page_without_viewstate_has_none()
    {
        ViewStateFields.FindViewState("<p>MVC page</p>").ShouldBeNull();
    }

    [Fact]
    public void Finds_only_hidden_inputs()
    {
        const string html = """
            <input type="text" name="__VIEWSTATE" value="typed" />
            <input type="hidden" name="__VIEWSTATE" value="/wEPBQVhYmNkZQ9nAgE=" />
            <input name="Search" value="no type is a text box" />
            <input type="submit" name="Save" value="Save" />
            <input type="Hidden" id="Token" value="t" />
            """;

        var inputs = ViewStateFields.FindInputs(html);

        inputs.Keys.ShouldBe(["__VIEWSTATE", "Token"]);
        inputs["__VIEWSTATE"].ShouldBe("/wEPBQVhYmNkZQ9nAgE=");
        ViewStateFields.FindViewState(html).ShouldBe("/wEPBQVhYmNkZQ9nAgE=");
    }

    [Fact]
    public void Lists_hidden_inputs_in_page_order_with_repeats()
    {
        const string html = """
            <input type="hidden" name="__VIEWSTATE1" value="VhYmNkZQ" />
            <input type="hidden" name="__VIEWSTATEFIELDCOUNT" value="2" />
            <input type="text" name="Search" value="skipped" />
            <input type="hidden" name="__VIEWSTATE" value="/wEPBQ" />
            <input type="hidden" value="no name or id: skipped" />
            <input type="hidden" name="Tag" value="a" />
            <input type="hidden" name="Tag" value="b&amp;c" />
            <input type="hidden" id="Token" />
            """;

        ViewStateFields.FindInputList(html).ShouldBe(
        [
            new("__VIEWSTATE1", "VhYmNkZQ"),
            new("__VIEWSTATEFIELDCOUNT", "2"),
            new("__VIEWSTATE", "/wEPBQ"),
            new("Tag", "a"),
            new("Tag", "b&c"),
            new("Token", ""),
        ]);
        ViewStateFields.FindInputs(html)["Tag"].ShouldBe("a");
    }

    [Fact]
    public void Finds_the_state_fields_a_postback_carries()
    {
        const string html = """
            <input type="hidden" name="__EVENTTARGET" id="__EVENTTARGET" value="" />
            <input type="hidden" name="__VIEWSTATEFIELDCOUNT" id="__VIEWSTATEFIELDCOUNT" value="3" />
            <input type="hidden" name="__VIEWSTATE" id="__VIEWSTATE" value="/wEPBQ" />
            <input type="hidden" name="__VIEWSTATE1" id="__VIEWSTATE1" value="VhYmNkZQ" />
            <input type="hidden" name="__VIEWSTATE2" id="__VIEWSTATE2" value="9nAgE=" />
            <input type="hidden" name="__VIEWSTATEGENERATOR" id="__VIEWSTATEGENERATOR" value="CA0B0334" />
            <input type="hidden" name="__VIEWSTATEX" value="not a part" />
            <input type="hidden" name="__VIEWSTATEENCRYPTED" id="__VIEWSTATEENCRYPTED" value="" />
            <input type="hidden" name="__PREVIOUSPAGE" id="__PREVIOUSPAGE" value="a&amp;b" />
            <input type="hidden" name="__EVENTVALIDATION" id="__EVENTVALIDATION" value="/wFk" />
            <input type="text" name="__VIEWSTATE3" value="visible: skipped" />
            <input type="hidden" name="ctl00$Name" value="x" />
            """;

        ViewStateFields.FindStateFields(html).ShouldBe(
        [
            new("__VIEWSTATEFIELDCOUNT", "3"),
            new("__VIEWSTATE", "/wEPBQ"),
            new("__VIEWSTATE1", "VhYmNkZQ"),
            new("__VIEWSTATE2", "9nAgE="),
            new("__VIEWSTATEENCRYPTED", ""),
            new("__PREVIOUSPAGE", "a&b"),
            new("__EVENTVALIDATION", "/wFk"),
        ]);
    }

    [Fact]
    public void A_page_without_state_has_no_state_fields()
    {
        ViewStateFields.FindStateFields("""<input type="hidden" name="__RequestVerificationToken" value="t" />""")
            .ShouldBeEmpty();
    }

    [Fact]
    public void Writes_json()
    {
        var json = ViewStateJson.Write(ViewStateDecoder.Decode("/wEPBQVhYmNkZQ9nAgE="));

        var document = System.Text.Json.JsonDocument.Parse(json).RootElement;
        document.GetProperty("signature").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        var pair = document.GetProperty("state").GetProperty("pair");
        pair[0].GetString().ShouldBe("abcde");
        pair[1].GetProperty("pair")[0].GetBoolean().ShouldBeTrue();
        pair[1].GetProperty("pair")[1].GetInt32().ShouldBe(1);
    }

    [Fact]
    public void Json_round_trips_awkward_strings_and_numbers()
    {
        const string Text = "q\"b\\s\n\r\t\b\f\u0001\u001f\u007f<>&'+é\u0fe4\u2028\U0001F600";
        var bytes = new StateBuilder().Token(ViewStateToken.ArrayList).Int7(8)
            .String(Text)
            .Token(ViewStateToken.Double).Bytes(BitConverter.GetBytes(0.1))
            .Token(ViewStateToken.Double).Bytes(BitConverter.GetBytes(double.Epsilon))
            .Token(ViewStateToken.Double).Bytes(BitConverter.GetBytes(double.MaxValue))
            .Token(ViewStateToken.Double).Bytes(BitConverter.GetBytes(double.NaN))
            .Int(int.MinValue)
            .Token(ViewStateToken.ArrayList).Int7(0)
            .Token(ViewStateToken.HybridDictionary).Int7(0)
            .ToArray();

        var json = ViewStateJson.Write(ViewStateDecoder.Decode(bytes));

        var items = System.Text.Json.JsonDocument.Parse(json).RootElement.GetProperty("state");
        items[0].GetString().ShouldBe(Text);
        items[1].GetDouble().ShouldBe(0.1);
        items[2].GetDouble().ShouldBe(double.Epsilon);
        items[3].GetDouble().ShouldBe(double.MaxValue);
        items[4].GetString().ShouldBe("NaN");
        items[5].GetInt32().ShouldBe(int.MinValue);
        items[6].GetArrayLength().ShouldBe(0);
        items[7].GetProperty("dictionary").GetArrayLength().ShouldBe(0);
        json.ShouldContain("[]"); // empty containers stay on one line, as Utf8JsonWriter writes them
    }

    [Fact]
    public void The_library_has_no_package_dependencies()
    {
        // Quelvo's recorder runs inside a customer's .NET Framework app and cannot add binding redirects there.
        typeof(ViewStateDecoder).Assembly.GetReferencedAssemblies().Select(a => a.Name)
            .ShouldNotContain(name => name!.StartsWith("System.Text.Json", StringComparison.Ordinal)
                || name.StartsWith("System.Memory", StringComparison.Ordinal)
                || name.StartsWith("System.Buffers", StringComparison.Ordinal));
    }

    [Fact]
    public void Json_hides_binary_payloads_unless_asked()
    {
        var bytes = new StateBuilder().Token(ViewStateToken.BinarySerialized).Int7(2).Bytes(0xAB, 0xCD).ToArray();
        var state = ViewStateDecoder.Decode(bytes);

        ViewStateJson.Write(state).ShouldNotContain("\"bytes\"");
        ViewStateJson.Write(state, includeBinary: true).ShouldContain("\"bytes\": \"q80=\"");
    }
}
