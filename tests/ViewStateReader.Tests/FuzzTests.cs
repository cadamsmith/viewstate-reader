using System.Diagnostics;
using System.Text;

namespace ViewStateReader.Tests;

/// <summary>
/// Holds the decoder to its contract on hostile input: bad input throws <see cref="ViewStateFormatException"/> and
/// nothing else, and anything that decodes also writes as JSON. Seeds are fixed so a failure reproduces.
/// </summary>
public class FuzzTests
{
    private static readonly ViewStateToken[] Scalars =
    [
        ViewStateToken.Int16, ViewStateToken.Int32, ViewStateToken.Byte, ViewStateToken.Char, ViewStateToken.String,
        ViewStateToken.DateTime, ViewStateToken.Double, ViewStateToken.Single, ViewStateToken.Color,
        ViewStateToken.KnownColor, ViewStateToken.IntEnum, ViewStateToken.EmptyColor, ViewStateToken.Type,
        ViewStateToken.Unit, ViewStateToken.EmptyUnit, ViewStateToken.IndexedStringAdd, ViewStateToken.IndexedString,
        ViewStateToken.StringFormatted, ViewStateToken.BinarySerialized, ViewStateToken.Null,
        ViewStateToken.EmptyString, ViewStateToken.ZeroInt32, ViewStateToken.True, ViewStateToken.False,
    ];

    private static readonly ViewStateToken[] Containers =
    [
        ViewStateToken.Pair, ViewStateToken.Triplet, ViewStateToken.Array, ViewStateToken.StringArray,
        ViewStateToken.ArrayList, ViewStateToken.Hashtable, ViewStateToken.HybridDictionary, ViewStateToken.SparseArray,
    ];

    [Fact]
    public void Generated_states_decode_and_write_json()
    {
        var random = new Random(1);
        for (var run = 0; run < 2_000; run++)
        {
            var bytes = Generate(random);

            var state = ViewStateDecoder.Decode(bytes);

            ViewStateJson.Write(state, includeBinary: true).ShouldNotBeNullOrEmpty();
        }
    }

    [Fact]
    public void Mutated_states_throw_only_ViewStateFormatException()
    {
        var random = new Random(2);
        for (var run = 0; run < 20_000; run++)
        {
            var bytes = Mutate(Generate(random), random);

            DecodeOrReject(() => ViewStateDecoder.Decode(bytes));
        }
    }

    [Fact]
    public void Mutated_strings_throw_only_ViewStateFormatException()
    {
        const string Noise = "%%2F%3D%zz%2+ =\r\n\t/+AZaz09-_.!~*'()<>&#;é\u0000";
        var random = new Random(3);
        for (var run = 0; run < 10_000; run++)
        {
            var text = new StringBuilder(Convert.ToBase64String(Generate(random)));
            for (var edits = random.Next(0, 4); edits > 0; edits--)
            {
                var at = random.Next(text.Length + 1);
                switch (random.Next(3))
                {
                    case 0:
                        text.Insert(at, Noise[random.Next(Noise.Length)]);
                        break;
                    case 1 when at < text.Length:
                        text.Remove(at, 1);
                        break;
                    default:
                        text.Insert(at, Uri.EscapeDataString(text.ToString(0, at)));
                        break;
                }
            }

            var value = text.ToString();
            DecodeOrReject(() => ViewStateDecoder.Decode(value));
        }
    }

    [Fact]
    public void Random_html_never_throws()
    {
        string[] pieces =
        [
            "<input", "<INPUT", "<inputs", " ", "\n", "/", ">", "=", "\"", "'", "name", "id", "value", "type=hidden",
            "__VIEWSTATE", "__VIEWSTATE1", "__VIEWSTATEFIELDCOUNT", "2", "99999999999", "-1", "&amp;", "&#", "&#x",
            "&quot;", "/wEPBQVhYmNkZQ9nAgE=", "<", "<!--", "-->",
        ];
        var random = new Random(4);
        for (var run = 0; run < 20_000; run++)
        {
            var html = new StringBuilder();
            for (var i = random.Next(0, 40); i > 0; i--)
            {
                html.Append(pieces[random.Next(pieces.Length)]);
            }

            var page = html.ToString();
            ViewStateFields.FindInputs(page).ShouldNotBeNull();
            ViewStateFields.FindInputList(page).ShouldNotBeNull();
            ViewStateFields.FindStateFields(page).ShouldNotBeNull();
            var found = ViewStateFields.FindViewState(page);
            if (found is not null)
            {
                DecodeOrReject(() => ViewStateDecoder.Decode(found));
            }
        }
    }

    [Theory]
    [InlineData("<input ")] // tags that never close
    [InlineData("<input name=\"x")] // quotes that never close
    [InlineData("<input name=x ")]
    [InlineData("<input name=\"x\" value=\"y\">")] // many closed tags
    [InlineData("<inputs")]
    public void Pathological_pages_take_linear_time(string repeated)
    {
        var page = string.Concat(Enumerable.Repeat(repeated, 200_000));
        var watch = Stopwatch.StartNew();

        ViewStateFields.FindInputs(page);

        // Quadratic work on this input is about 10^11 steps; linear is a few milliseconds.
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Quoted_values_may_hold_angle_brackets()
    {
        const string html = """<input value='a>b' type=hidden name="__VIEWSTATE"><input type=HIDDEN name=__EVENTVALIDATION value=/wFk>""";

        ViewStateFields.FindViewState(html).ShouldBe("a>b");
        ViewStateFields.FindEventValidation(html).ShouldBe("/wFk");
    }

    private static void DecodeOrReject(Func<DecodedViewState> decode)
    {
        DecodedViewState state;
        try
        {
            state = decode();
        }
        catch (ViewStateFormatException)
        {
            return;
        }

        ViewStateJson.Write(state, includeBinary: true).ShouldNotBeNullOrEmpty();
    }

    private static byte[] Mutate(byte[] bytes, Random random)
    {
        var list = bytes.ToList();
        for (var edits = random.Next(1, 4); edits > 0; edits--)
        {
            var at = random.Next(2, list.Count + 1); // keep the header: past it is where the decoder works
            switch (random.Next(5))
            {
                case 0 when at < list.Count:
                    list[at] ^= (byte)(1 << random.Next(8));
                    break;
                case 1 when at < list.Count:
                    list[at] = (byte)random.Next(256);
                    break;
                case 2:
                    list.Insert(at, (byte)random.Next(256));
                    break;
                case 3 when at < list.Count:
                    list.RemoveAt(at);
                    break;
                default:
                    list.RemoveRange(at, list.Count - at); // truncate
                    break;
            }
        }

        return [.. list];
    }

    /// <summary>A random but well-formed state, using every token the decoder reads.</summary>
    private static byte[] Generate(Random random)
    {
        var builder = new StateBuilder();
        var context = new Context(random);
        Value(builder, context, depth: 0);
        if (random.Next(3) == 0)
        {
            builder.Bytes(new byte[random.Next(2) == 0 ? 20 : 32]); // a MAC
        }

        return builder.ToArray();
    }

    private static void Value(StateBuilder b, Context c, int depth)
    {
        var r = c.Random;
        var token = depth < 6 && r.Next(3) == 0 ? Containers[r.Next(Containers.Length)] : Scalars[r.Next(Scalars.Length)];
        switch (token)
        {
            case ViewStateToken.Int16:
                b.Token(token).Bytes(BitConverter.GetBytes((short)r.Next(short.MinValue, short.MaxValue)));
                break;
            case ViewStateToken.Int32:
            case ViewStateToken.KnownColor:
                b.Token(token).Int7(r.Next(int.MinValue, int.MaxValue));
                break;
            case ViewStateToken.Byte:
                b.Token(token).Byte((byte)r.Next(256));
                break;
            case ViewStateToken.Char:
                b.Token(token).Bytes(Encoding.UTF8.GetBytes(((char)r.Next(0x20, 0xD7FF)).ToString()));
                break;
            case ViewStateToken.String:
                b.String(Text(r));
                break;
            case ViewStateToken.DateTime:
                b.Token(token).Bytes(BitConverter.GetBytes(new DateTime(r.Next(1, 9999), 1, 1).ToBinary()));
                break;
            case ViewStateToken.Double:
                b.Token(token).Bytes(BitConverter.GetBytes(r.NextDouble() * 1e6));
                break;
            case ViewStateToken.Single:
                b.Token(token).Bytes(BitConverter.GetBytes((float)r.NextDouble()));
                break;
            case ViewStateToken.Color:
                b.Token(token).Bytes(BitConverter.GetBytes(r.Next()));
                break;
            case ViewStateToken.IntEnum:
                b.Token(token);
                TypeOf(b, c);
                b.Int7(r.Next(100));
                break;
            case ViewStateToken.Type:
                b.Token(token);
                TypeOf(b, c);
                break;
            case ViewStateToken.Unit:
                b.Token(token).Bytes(BitConverter.GetBytes(r.NextDouble() * 100)).Bytes(BitConverter.GetBytes(r.Next(1, 10)));
                break;
            case ViewStateToken.IndexedStringAdd:
                b.Token(token).RawString(Text(r));
                c.Strings++;
                break;
            case ViewStateToken.IndexedString when c.Strings > 0:
                b.Token(token).Byte((byte)r.Next(Math.Min(c.Strings, 255)));
                break;
            case ViewStateToken.IndexedString:
                b.Token(ViewStateToken.Null);
                break;
            case ViewStateToken.StringFormatted:
                b.Token(token);
                TypeOf(b, c);
                b.RawString(Text(r));
                break;
            case ViewStateToken.BinarySerialized:
            {
                var payload = new byte[r.Next(0, 40)];
                r.NextBytes(payload);
                b.Token(token).Int7(payload.Length).Bytes(payload);
                break;
            }

            case ViewStateToken.Pair:
            case ViewStateToken.Triplet:
                b.Token(token);
                for (var i = token == ViewStateToken.Pair ? 2 : 3; i > 0; i--)
                {
                    Value(b, c, depth + 1);
                }

                break;
            case ViewStateToken.Array:
            case ViewStateToken.ArrayList:
            {
                b.Token(token);
                if (token == ViewStateToken.Array)
                {
                    TypeOf(b, c);
                }

                var count = r.Next(0, 5);
                b.Int7(count);
                for (var i = 0; i < count; i++)
                {
                    Value(b, c, depth + 1);
                }

                break;
            }

            case ViewStateToken.StringArray:
            {
                var count = r.Next(0, 5);
                b.Token(token).Int7(count);
                for (var i = 0; i < count; i++)
                {
                    b.RawString(Text(r));
                }

                break;
            }

            case ViewStateToken.Hashtable:
            case ViewStateToken.HybridDictionary:
            {
                var count = r.Next(0, 4);
                b.Token(token).Int7(count);
                for (var i = 0; i < count * 2; i++)
                {
                    Value(b, c, depth + 1);
                }

                break;
            }

            case ViewStateToken.SparseArray:
            {
                b.Token(token);
                TypeOf(b, c);
                var length = r.Next(4, 20);
                var set = r.Next(0, 3);
                b.Int7(length).Int7(set);
                for (var i = 0; i < set; i++)
                {
                    b.Int7(r.Next(length));
                    Value(b, c, depth + 1);
                }

                break;
            }

            default:
                b.Token(token); // tokens with no payload
                break;
        }
    }

    private static void TypeOf(StateBuilder b, Context c)
    {
        if (c.Random.Next(2) == 0)
        {
            b.TypeRef(c.Random.Next(c.Types));
        }
        else
        {
            b.TypeAdd("T" + c.Types.ToString(System.Globalization.CultureInfo.InvariantCulture));
            c.Types++;
        }
    }

    private static string Text(Random r)
    {
        var chars = new char[r.Next(1, 12)];
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = (char)r.Next(0x20, 0x3000);
        }

        return new string(chars);
    }

    private sealed class Context(Random random)
    {
        public Random Random { get; } = random;

        public int Types { get; set; } = 4; // the four known types

        public int Strings { get; set; }
    }
}
