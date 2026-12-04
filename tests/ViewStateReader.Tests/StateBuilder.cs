using System.Text;

namespace ViewStateReader.Tests;

/// <summary>
/// Writes ObjectStateFormatter bytes by hand, token by token, so tests can build exact inputs. A test-only writer:
/// it follows docs/format.md, so it checks the decoder against the documented format, not against real pages.
/// </summary>
internal sealed class StateBuilder
{
    private readonly List<byte> _bytes = [0xFF, 0x01];

    public StateBuilder Token(ViewStateToken token) => Byte((byte)token);

    public StateBuilder Byte(byte value)
    {
        _bytes.Add(value);
        return this;
    }

    public StateBuilder Bytes(params byte[] values)
    {
        _bytes.AddRange(values);
        return this;
    }

    public StateBuilder Int7(int value)
    {
        var v = (uint)value;
        while (v >= 0x80)
        {
            _bytes.Add((byte)(v | 0x80));
            v >>= 7;
        }

        _bytes.Add((byte)v);
        return this;
    }

    public StateBuilder RawString(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        Int7(bytes.Length);
        _bytes.AddRange(bytes);
        return this;
    }

    public StateBuilder String(string value) => Token(ViewStateToken.String).RawString(value);

    public StateBuilder Int(int value) => Token(ViewStateToken.Int32).Int7(value);

    public StateBuilder TypeAdd(string name) => Token(ViewStateToken.TypeRefAdd).RawString(name);

    public StateBuilder TypeRef(int index) => Token(ViewStateToken.TypeRef).Int7(index);

    public byte[] ToArray() => [.. _bytes];

    public string ToBase64() => Convert.ToBase64String(ToArray());
}
