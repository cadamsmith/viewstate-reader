namespace ViewStateReader.Tests;

public class DecoderTests
{
    [Fact]
    public void Decodes_the_python_viewstate_package_documentation_sample()
    {
        // The usage example of the MIT-licensed `viewstate` Python package (yuvadm/viewstate):
        // Pair("abcde", Pair(true, 1)), no MAC.
        var state = ViewStateDecoder.Decode("/wEPBQVhYmNkZQ9nAgE=");

        state.Root.Token.ShouldBe(ViewStateToken.Pair);
        state.Root.Items[0]!.Value.ShouldBe("abcde");
        var inner = state.Root.Items[1]!;
        inner.Token.ShouldBe(ViewStateToken.Pair);
        inner.Items[0]!.Value.ShouldBe(true);
        inner.Items[1]!.Value.ShouldBe(1);
        state.Signature.ShouldBeEmpty();
        state.SignatureAlgorithmGuess.ShouldBeNull();
    }

    [Fact]
    public void Decodes_every_scalar_token()
    {
        var bytes = new StateBuilder()
            .Token(ViewStateToken.ArrayList).Int7(16)
            .Token(ViewStateToken.Int16).Bytes(0xFE, 0xFF)
            .Int(300)
            .Token(ViewStateToken.Byte).Byte(7)
            .Token(ViewStateToken.Char).Bytes(0xC3, 0xA9) // é
            .String("héllo")
            .Token(ViewStateToken.DateTime).Bytes(BitConverter.GetBytes(new DateTime(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc).ToBinary()))
            .Token(ViewStateToken.Double).Bytes(BitConverter.GetBytes(1.5))
            .Token(ViewStateToken.Single).Bytes(BitConverter.GetBytes(2.5f))
            .Token(ViewStateToken.Color).Bytes(BitConverter.GetBytes(unchecked((int)0xFF336699)))
            .Token(ViewStateToken.KnownColor).Int7(35)
            .Token(ViewStateToken.EmptyColor)
            .Token(ViewStateToken.Unit).Bytes(BitConverter.GetBytes(10.0)).Bytes(BitConverter.GetBytes(1))
            .Token(ViewStateToken.Null)
            .Token(ViewStateToken.EmptyString)
            .Token(ViewStateToken.ZeroInt32)
            .Token(ViewStateToken.False)
            .ToArray();

        var items = ViewStateDecoder.Decode(bytes).Root.Items.Select(i => i!.Value).ToList();

        items.ShouldBe(
        [
            (short)-2, 300, (byte)7, 'é', "héllo", new DateTime(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc), 1.5, 2.5f,
            ViewStateColor.FromArgb(unchecked((int)0xFF336699)), ViewStateColor.FromKnownColor(35), ViewStateColor.Empty,
            new ViewStateUnit(10.0, 1), null, string.Empty, 0, false,
        ]);
    }

    [Fact]
    public void Resolves_indexed_strings_and_type_references()
    {
        var bytes = new StateBuilder()
            .Token(ViewStateToken.Triplet)
            .Token(ViewStateToken.IndexedStringAdd).RawString("Text")
            .Token(ViewStateToken.IndexedString).Byte(0)
            .Token(ViewStateToken.Pair)
            .Token(ViewStateToken.IntEnum).TypeAdd("System.Web.UI.WebControls.TextBoxMode, System.Web").Int7(2)
            .Token(ViewStateToken.IntEnum).TypeRef(4).Int7(1) // indexes 0-3 are the four known types
            .ToArray();

        var root = ViewStateDecoder.Decode(bytes).Root;

        root.Items[0]!.Value.ShouldBe("Text");
        root.Items[1]!.Value.ShouldBe("Text");
        root.Items[1]!.Token.ShouldBe(ViewStateToken.IndexedString);
        var pair = root.Items[2]!;
        pair.Items[0]!.TypeName.ShouldBe("System.Web.UI.WebControls.TextBoxMode, System.Web");
        pair.Items[0]!.Value.ShouldBe(2);
        pair.Items[1]!.TypeName.ShouldBe("System.Web.UI.WebControls.TextBoxMode, System.Web");
        pair.Items[1]!.Value.ShouldBe(1);
    }

    [Theory]
    [InlineData(0, "System.Object")]
    [InlineData(1, "System.Int32")]
    [InlineData(2, "System.String")]
    [InlineData(3, "System.Boolean")]
    public void The_type_table_starts_with_four_known_types(int index, string name)
    {
        // ObjectStateFormatter seeds its type table with object, int, string and bool and never writes them out, so
        // an object[] is written as Array + TypeRef 0 with no type added first.
        var bytes = new StateBuilder().Token(ViewStateToken.Array).TypeRef(index).Int7(1).Token(ViewStateToken.Null).ToArray();

        ViewStateDecoder.Decode(bytes).Root.TypeName.ShouldBe(name);
    }

    [Fact]
    public void A_type_reference_past_the_table_is_rejected()
    {
        var bytes = new StateBuilder().Token(ViewStateToken.Type).TypeRef(4).ToArray();

        Should.Throw<ViewStateFormatException>(() => ViewStateDecoder.Decode(bytes)).Message.ShouldContain("never added");
    }

    [Fact]
    public void The_string_table_wraps_after_255_entries()
    {
        var builder = new StateBuilder().Token(ViewStateToken.ArrayList).Int7(258);
        for (var i = 0; i < 256; i++)
        {
            builder.Token(ViewStateToken.IndexedStringAdd).RawString("s" + i.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        builder.Token(ViewStateToken.IndexedString).Byte(0); // overwritten by the 256th string
        builder.Token(ViewStateToken.IndexedString).Byte(1); // still the second

        var items = ViewStateDecoder.Decode(builder.ToArray()).Root.Items;

        items[256]!.Value.ShouldBe("s255");
        items[257]!.Value.ShouldBe("s1");
    }

    [Fact]
    public void Indexed_string_255_is_outside_the_table()
    {
        var builder = new StateBuilder().Token(ViewStateToken.ArrayList).Int7(256);
        for (var i = 0; i < 255; i++)
        {
            builder.Token(ViewStateToken.IndexedStringAdd).RawString("x");
        }

        builder.Token(ViewStateToken.IndexedString).Byte(255);

        Should.Throw<ViewStateFormatException>(() => ViewStateDecoder.Decode(builder.ToArray()));
    }

    [Fact]
    public void Decodes_containers()
    {
        var bytes = new StateBuilder()
            .Token(ViewStateToken.Triplet)
            .Token(ViewStateToken.Array).TypeAdd("System.Int32").Int7(2).Int(1).Int(2)
            .Token(ViewStateToken.HybridDictionary).Int7(1).String("key").Token(ViewStateToken.True)
            .Token(ViewStateToken.SparseArray).Token(ViewStateToken.TypeRefAddLocal).RawString("System.Object").Int7(4).Int7(1).Int7(2).String("x")
            .ToArray();

        var root = ViewStateDecoder.Decode(bytes).Root;

        var array = root.Items[0]!;
        array.TypeName.ShouldBe("System.Int32");
        array.Items.Select(i => i!.Value).ShouldBe([1, 2]);
        var dictionary = root.Items[1]!;
        dictionary.Entries.ShouldHaveSingleItem();
        dictionary.Entries[0].Key.Value.ShouldBe("key");
        dictionary.Entries[0].Value.Value.ShouldBe(true);
        var sparse = root.Items[2]!;
        sparse.Items.Count.ShouldBe(4);
        sparse.Items[2]!.Value.ShouldBe("x");
        sparse.Items[0].ShouldBeNull();
    }

    [Fact]
    public void Keeps_binary_formatter_payloads_as_opaque_bytes()
    {
        var bytes = new StateBuilder().Token(ViewStateToken.BinarySerialized).Int7(3).Bytes(0x00, 0x01, 0x02).ToArray();

        var node = ViewStateDecoder.Decode(bytes).Root;

        node.Value.ShouldBe(new byte[] { 0x00, 0x01, 0x02 });
    }

    [Theory]
    [InlineData(20, "HMACSHA1")]
    [InlineData(32, "HMACSHA256")]
    [InlineData(64, "HMACSHA512")]
    [InlineData(7, "unknown")]
    public void Trailing_bytes_are_the_signature(int length, string algorithm)
    {
        var bytes = new StateBuilder().Token(ViewStateToken.Null).Bytes(new byte[length]).ToArray();

        var state = ViewStateDecoder.Decode(bytes);

        state.Signature.Length.ShouldBe(length);
        state.SignatureAlgorithmGuess.ShouldBe(algorithm);
    }

    [Fact]
    public void Accepts_url_encoded_values_and_whitespace()
    {
        var state = ViewStateDecoder.Decode("  %2FwEPBQVhYmNkZQ9nAgE%3D\n");

        state.Root.Items[0]!.Value.ShouldBe("abcde");
    }

    [Theory]
    [InlineData("not base64!")]
    [InlineData("AAAA")] // wrong header
    [InlineData("/wE=")] // header only
    [InlineData("/wEF")] // string with no length
    [InlineData("/wEFBWFi")] // string longer than the data
    [InlineData("/wEf")] // indexed string never added
    [InlineData("/wEd")] // event validation store, not supported yet
    [InlineData("/wHI")] // unknown token 0xC8
    public void Bad_input_throws_only_ViewStateFormatException(string value)
    {
        Should.Throw<ViewStateFormatException>(() => ViewStateDecoder.Decode(value));
        ViewStateDecoder.TryDecode(value, out var result).ShouldBeFalse();
        result.ShouldBeNull();
    }

    [Fact]
    public void TryDecode_takes_bytes_too()
    {
        var bytes = new StateBuilder().Token(ViewStateToken.True).ToArray();

        ViewStateDecoder.TryDecode(bytes, out var state).ShouldBeTrue();
        state.Root.Value.ShouldBe(true); // no null-forgiving needed: NotNullWhen(true)
        ViewStateDecoder.TryDecode([0x00, 0x01], out var bad).ShouldBeFalse();
        bad.ShouldBeNull();
    }

    [Fact]
    public void A_forged_length_does_not_allocate_past_the_input()
    {
        var bytes = new StateBuilder().Token(ViewStateToken.ArrayList).Int7(int.MaxValue).ToArray();

        Should.Throw<ViewStateFormatException>(() => ViewStateDecoder.Decode(bytes));
    }

    [Fact]
    public void A_forged_sparse_length_hits_the_node_limit()
    {
        var bytes = new StateBuilder().Token(ViewStateToken.SparseArray).TypeAdd("T").Int7(int.MaxValue).Int7(0).ToArray();

        Should.Throw<ViewStateFormatException>(() => ViewStateDecoder.Decode(bytes));
    }

    [Fact]
    public void Deep_nesting_stops_at_the_depth_limit()
    {
        var builder = new StateBuilder();
        for (var i = 0; i < 10_000; i++)
        {
            builder.Token(ViewStateToken.Pair);
        }

        Should.Throw<ViewStateFormatException>(() => ViewStateDecoder.Decode(builder.ToArray()))
            .Message.ShouldContain("deeper");
    }

    [Fact]
    public void Nesting_up_to_the_highest_depth_limit_decodes_and_writes_json()
    {
        var builder = new StateBuilder();
        for (var i = 0; i < ViewStateDecoderOptions.MaxDepthLimit; i++)
        {
            builder.Token(ViewStateToken.Array).TypeRef(0).Int7(1);
        }

        builder.Token(ViewStateToken.Null);
        var options = new ViewStateDecoderOptions { MaxDepth = ViewStateDecoderOptions.MaxDepthLimit };

        var json = ViewStateJson.Write(ViewStateDecoder.Decode(builder.ToArray(), options));

        System.Text.Json.JsonDocument.Parse(json, new System.Text.Json.JsonDocumentOptions { MaxDepth = 4000 }).ShouldNotBeNull();
    }

    [Fact]
    public void A_small_stack_ends_in_a_format_exception_not_a_crash()
    {
        var builder = new StateBuilder();
        for (var i = 0; i < ViewStateDecoderOptions.MaxDepthLimit; i++)
        {
            builder.Token(ViewStateToken.Array).TypeRef(0).Int7(1);
        }

        var bytes = builder.Token(ViewStateToken.Null).ToArray(); // valid, and decodes on a normal stack
        var options = new ViewStateDecoderOptions { MaxDepth = ViewStateDecoderOptions.MaxDepthLimit };
        Exception? caught = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    ViewStateDecoder.Decode(bytes, options);
                }
                catch (Exception e)
                {
                    caught = e;
                }
            },
            maxStackSize: 64 * 1024);
        thread.Start();
        thread.Join();

        // Windows may round the stack up to its minimum, so the decode can succeed there; it must not crash.
        if (caught is null && System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows))
        {
            return;
        }

        caught.ShouldBeOfType<ViewStateFormatException>().Message.ShouldContain("stack");
    }

    [Theory]
    [InlineData(nameof(ViewStateDecoderOptions.MaxDepth), 0)]
    [InlineData(nameof(ViewStateDecoderOptions.MaxDepth), 513)] // MaxDepthLimit + 1
    [InlineData(nameof(ViewStateDecoderOptions.MaxNodes), 0)]
    [InlineData(nameof(ViewStateDecoderOptions.MaxPayloadBytes), 1)]
    [InlineData(nameof(ViewStateDecoderOptions.MaxPayloadBytes), -1)]
    public void Options_reject_out_of_range_limits(string property, int value)
    {
        var options = new ViewStateDecoderOptions();
        Action set = property switch
        {
            nameof(ViewStateDecoderOptions.MaxDepth) => () => options.MaxDepth = value,
            nameof(ViewStateDecoderOptions.MaxNodes) => () => options.MaxNodes = value,
            _ => () => options.MaxPayloadBytes = value,
        };

        Should.Throw<ArgumentOutOfRangeException>(set).ParamName.ShouldBe(property);
    }

    [Fact]
    public void Each_decode_gets_fresh_default_limits()
    {
        // There is no shared default instance that one caller could loosen for everyone.
        typeof(ViewStateDecoderOptions).GetProperty("Default").ShouldBeNull();
        var bytes = new StateBuilder().Token(ViewStateToken.Pair).Token(ViewStateToken.Pair).Token(ViewStateToken.Null)
            .Token(ViewStateToken.Null).Token(ViewStateToken.Null).ToArray();

        Should.Throw<ViewStateFormatException>(() => ViewStateDecoder.Decode(bytes, new ViewStateDecoderOptions { MaxDepth = 1 }));
        ViewStateDecoder.Decode(bytes).Root.Token.ShouldBe(ViewStateToken.Pair);
    }

    [Fact]
    public void Random_bytes_never_throw_anything_else()
    {
        var random = new Random(20261203);
        for (var run = 0; run < 20_000; run++)
        {
            var bytes = new byte[random.Next(2, 64)];
            random.NextBytes(bytes);
            bytes[0] = 0xFF;
            bytes[1] = 0x01;

            try
            {
                ViewStateDecoder.Decode(bytes);
            }
            catch (ViewStateFormatException)
            {
            }
        }
    }
}
