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
    public void Json_hides_binary_payloads_unless_asked()
    {
        var bytes = new StateBuilder().Token(ViewStateToken.BinarySerialized).Int7(2).Bytes(0xAB, 0xCD).ToArray();
        var state = ViewStateDecoder.Decode(bytes);

        ViewStateJson.Write(state).ShouldNotContain("\"bytes\"");
        ViewStateJson.Write(state, includeBinary: true).ShouldContain("\"bytes\": \"q80=\"");
    }
}
