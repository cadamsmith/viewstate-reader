using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace ViewStateReader;

/// <summary>
/// Decodes ASP.NET Web Forms ViewState (the <c>ObjectStateFormatter</c> format) into a tree of
/// <see cref="ViewStateNode"/>s.
/// </summary>
/// <remarks>
/// <para>
/// Safe on untrusted input by design: the token stream is read as data. No type is ever loaded, no object is ever
/// constructed from the stream, and <c>BinaryFormatter</c> payloads stay opaque bytes. Every length is checked against
/// the bytes left, and <see cref="ViewStateDecoderOptions"/> bounds depth and size, so malformed input ends in a
/// <see cref="ViewStateFormatException"/> rather than a crash, a hang or a large allocation.
/// </para>
/// <para>
/// Not supported yet: encrypted ViewState (<c>ViewStateEncryptionMode</c>), verifying the MAC, the 4.5+ event
/// validation store token, and the .NET 1.x <c>LosFormatter</c> text format.
/// </para>
/// </remarks>
public static class ViewStateDecoder
{
    private const byte FormatMarker = 0xFF;
    private const byte VersionMarker = 0x01;

    private static readonly ViewStateDecoderOptions Defaults = new();

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Decodes a ViewState value as it appears in a page or a form post: base64, optionally URL-encoded, surrounding
    /// whitespace ignored.
    /// </summary>
    /// <exception cref="ViewStateFormatException">The value is not ViewState this library can read.</exception>
    public static DecodedViewState Decode(string value) => Decode(value, options: null);

    /// <inheritdoc cref="Decode(string)"/>
    /// <param name="value">The value.</param>
    /// <param name="options">Limits for hostile input; <see langword="null"/> for the defaults.</param>
    public static DecodedViewState Decode(string value, ViewStateDecoderOptions? options)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }

        var limits = new Limits(options ?? Defaults);
        var text = value.Trim();
        if (text.IndexOf('%') >= 0)
        {
            text = Uri.UnescapeDataString(text);
        }

        // Every 4 base64 characters hold 3 bytes: refuse before allocating anything.
        if ((long)text.Length / 4 * 3 > limits.MaxPayloadBytes)
        {
            throw new ViewStateFormatException(
                $"The value is longer than {limits.MaxPayloadBytes.ToString(CultureInfo.InvariantCulture)} bytes once decoded.");
        }

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(text);
        }
        catch (FormatException e)
        {
            throw new ViewStateFormatException("The value is not valid base64.", e);
        }

        return Decode(bytes, limits);
    }

    /// <summary>Decodes ViewState that has already been base64-decoded.</summary>
    /// <exception cref="ViewStateFormatException">The bytes are not ViewState this library can read.</exception>
    public static DecodedViewState Decode(byte[] payload) => Decode(payload, options: null);

    /// <inheritdoc cref="Decode(byte[])"/>
    /// <param name="payload">The bytes.</param>
    /// <param name="options">Limits for hostile input; <see langword="null"/> for the defaults.</param>
    public static DecodedViewState Decode(byte[] payload, ViewStateDecoderOptions? options)
    {
        if (payload is null)
        {
            throw new ArgumentNullException(nameof(payload));
        }

        return Decode(payload, new Limits(options ?? Defaults));
    }

    private static DecodedViewState Decode(byte[] payload, Limits limits)
    {
        if (payload.Length > limits.MaxPayloadBytes)
        {
            throw new ViewStateFormatException(
                $"The payload is longer than {limits.MaxPayloadBytes.ToString(CultureInfo.InvariantCulture)} bytes.");
        }

        if (payload.Length < 2 || payload[0] != FormatMarker || payload[1] != VersionMarker)
        {
            throw new ViewStateFormatException(
                "Not ObjectStateFormatter ViewState: it does not start with 0xFF 0x01. It may be encrypted, or the .NET 1.x format.");
        }

        var reader = new Reader(payload, 2, limits);
        var root = reader.ReadValue(depth: 0);
        var signature = new byte[payload.Length - reader.Position];
        System.Array.Copy(payload, reader.Position, signature, 0, signature.Length);
        return new DecodedViewState(root, signature, payload.Length);
    }

    /// <summary>
    /// Tries to decode a value as it appears in a page or a form post; returns <see langword="false"/> instead of
    /// throwing when it is not readable ViewState.
    /// </summary>
    public static bool TryDecode(string value, [NotNullWhen(true)] out DecodedViewState? result) =>
        TryDecode(value, options: null, out result);

    /// <inheritdoc cref="TryDecode(string, out DecodedViewState)"/>
    /// <param name="value">The value.</param>
    /// <param name="options">Limits for hostile input; <see langword="null"/> for the defaults.</param>
    /// <param name="result">The decoded state, or <see langword="null"/> when it returns <see langword="false"/>.</param>
    public static bool TryDecode(
        string value,
        ViewStateDecoderOptions? options,
        [NotNullWhen(true)] out DecodedViewState? result)
    {
        try
        {
            result = Decode(value, options);
            return true;
        }
        catch (ViewStateFormatException)
        {
            result = null;
            return false;
        }
    }

    /// <summary>
    /// Tries to decode ViewState that has already been base64-decoded; returns <see langword="false"/> instead of
    /// throwing when it is not readable ViewState.
    /// </summary>
    public static bool TryDecode(byte[] payload, [NotNullWhen(true)] out DecodedViewState? result) =>
        TryDecode(payload, options: null, out result);

    /// <inheritdoc cref="TryDecode(byte[], out DecodedViewState)"/>
    /// <param name="payload">The bytes.</param>
    /// <param name="options">Limits for hostile input; <see langword="null"/> for the defaults.</param>
    /// <param name="result">The decoded state, or <see langword="null"/> when it returns <see langword="false"/>.</param>
    public static bool TryDecode(
        byte[] payload,
        ViewStateDecoderOptions? options,
        [NotNullWhen(true)] out DecodedViewState? result)
    {
        try
        {
            result = Decode(payload, options);
            return true;
        }
        catch (ViewStateFormatException)
        {
            result = null;
            return false;
        }
    }

    /// <summary>The options' values, copied when a decode starts so later changes to the options cannot reach it.</summary>
    private readonly struct Limits(ViewStateDecoderOptions options)
    {
        public int MaxPayloadBytes { get; } = options.MaxPayloadBytes;

        public int MaxDepth { get; } = options.MaxDepth;

        public int MaxNodes { get; } = options.MaxNodes;
    }

    private sealed class Reader(byte[] bytes, int position, Limits options)
    {
        // ObjectStateFormatter.InitializeDeserializer: the string table is a ring of 255 slots that wraps back to
        // slot 0, and the type table starts with four known types at indexes 0-3 (KnownTypes). The writer never
        // puts those four on the wire; the names below are ours.
        private const int StringTableSize = byte.MaxValue;
        private static readonly string[] KnownTypes = ["System.Object", "System.Int32", "System.String", "System.Boolean"];

        private readonly string?[] _strings = new string?[StringTableSize];
        private readonly List<string> _types = [.. KnownTypes];
        private int _stringCount;
        private int _nodes;

        public int Position => position;

        public ViewStateNode ReadValue(int depth)
        {
            if (depth > options.MaxDepth)
            {
                throw Error($"Values nest deeper than {options.MaxDepth.ToString(CultureInfo.InvariantCulture)} levels");
            }

            // A thread with a small stack (IIS worker threads, for one) could overflow before MaxDepth, and a stack
            // overflow ends the process.
            try
            {
                RuntimeHelpers.EnsureSufficientExecutionStack();
            }
            catch (InsufficientExecutionStackException e)
            {
                throw new ViewStateFormatException($"Values nest too deeply for this thread's stack (at byte {position.ToString(CultureInfo.InvariantCulture)})", e);
            }

            Count(1);
            var offset = position;
            var raw = ReadByte();
            var token = (ViewStateToken)raw;
            switch (token)
            {
                case ViewStateToken.Int16:
                    return new(token, offset, BitConverter.ToInt16(Take(2), 0));
                case ViewStateToken.Int32:
                    return new(token, offset, Read7BitInt());
                case ViewStateToken.Byte:
                    return new(token, offset, ReadByte());
                case ViewStateToken.Char:
                    return new(token, offset, ReadChar());
                case ViewStateToken.String:
                    return new(token, offset, ReadString());
                case ViewStateToken.DateTime:
                    return new(token, offset, ReadDateTime());
                case ViewStateToken.Double:
                    return new(token, offset, BitConverter.ToDouble(Take(8), 0));
                case ViewStateToken.Single:
                    return new(token, offset, BitConverter.ToSingle(Take(4), 0));
                case ViewStateToken.Color:
                    return new(token, offset, ViewStateColor.FromArgb(BitConverter.ToInt32(Take(4), 0)));
                case ViewStateToken.KnownColor:
                    return new(token, offset, ViewStateColor.FromKnownColor(Read7BitInt()));
                case ViewStateToken.EmptyColor:
                    return new(token, offset, ViewStateColor.Empty);
                case ViewStateToken.IntEnum:
                {
                    var type = ReadType();
                    return new(token, offset, Read7BitInt(), type);
                }

                case ViewStateToken.Pair:
                    return new(token, offset, items: [ReadValue(depth + 1), ReadValue(depth + 1)]);
                case ViewStateToken.Triplet:
                    return new(token, offset, items: [ReadValue(depth + 1), ReadValue(depth + 1), ReadValue(depth + 1)]);
                case ViewStateToken.Array:
                {
                    var type = ReadType();
                    return new(token, offset, typeName: type, items: ReadValues(ReadCount(1), depth));
                }

                case ViewStateToken.StringArray:
                {
                    var count = ReadCount(1);
                    var items = new ViewStateNode?[count];
                    for (var i = 0; i < count; i++)
                    {
                        Count(1);
                        items[i] = new ViewStateNode(ViewStateToken.String, position, ReadString());
                    }

                    return new(token, offset, items: items);
                }

                case ViewStateToken.ArrayList:
                    return new(token, offset, items: ReadValues(ReadCount(1), depth));
                case ViewStateToken.Hashtable:
                case ViewStateToken.HybridDictionary:
                {
                    var count = ReadCount(2);
                    var entries = new KeyValuePair<ViewStateNode, ViewStateNode>[count];
                    for (var i = 0; i < count; i++)
                    {
                        var key = ReadValue(depth + 1);
                        entries[i] = new(key, ReadValue(depth + 1));
                    }

                    return new(token, offset, entries: entries);
                }

                case ViewStateToken.Type:
                    return new(token, offset, typeName: ReadType());
                case ViewStateToken.Unit:
                {
                    var value = BitConverter.ToDouble(Take(8), 0);
                    return new(token, offset, new ViewStateUnit(value, BitConverter.ToInt32(Take(4), 0)));
                }

                case ViewStateToken.EmptyUnit:
                    return new(token, offset);
                case ViewStateToken.IndexedStringAdd:
                {
                    var value = ReadString();
                    if (_stringCount == StringTableSize)
                    {
                        _stringCount = 0; // wraps around, overwriting the oldest entries
                    }

                    _strings[_stringCount++] = value;
                    return new(token, offset, value);
                }

                case ViewStateToken.IndexedString:
                {
                    int index = ReadByte();
                    if (index >= StringTableSize || _strings[index] is not { } indexed)
                    {
                        throw Error($"Indexed string {index.ToString(CultureInfo.InvariantCulture)} was never added");
                    }

                    return new(token, offset, indexed);
                }

                case ViewStateToken.StringFormatted:
                {
                    var type = ReadType();
                    return new(token, offset, ReadString(), type);
                }

                case ViewStateToken.BinarySerialized:
                    // Never deserialized: BinaryFormatter on untrusted input runs attacker-chosen code.
                    return new(token, offset, Take(ReadCount(1)));
                case ViewStateToken.SparseArray:
                {
                    var type = ReadType();
                    var length = Read7BitInt();
                    var set = Read7BitInt();
                    if (length < 0 || set < 0 || set > length)
                    {
                        throw Error("Sparse array has a bad length or item count", offset);
                    }

                    Count(length); // the result holds a slot per index, set or not
                    if (set > Remaining / 2)
                    {
                        throw Error("Sparse array claims more items than there are bytes left", offset);
                    }

                    var items = new ViewStateNode?[length];
                    for (var i = 0; i < set; i++)
                    {
                        var index = Read7BitInt();
                        if (index < 0 || index >= length)
                        {
                            throw Error("Sparse array index is out of range");
                        }

                        items[index] = ReadValue(depth + 1);
                    }

                    return new(token, offset, typeName: type, items: items);
                }

                case ViewStateToken.Null:
                    return new(token, offset);
                case ViewStateToken.EmptyString:
                    return new(token, offset, string.Empty);
                case ViewStateToken.ZeroInt32:
                    return new(token, offset, 0);
                case ViewStateToken.True:
                    return new(token, offset, true);
                case ViewStateToken.False:
                    return new(token, offset, false);
                case ViewStateToken.EventValidationStore:
                    throw Error("The event validation store token (0x1D) is not supported yet", offset);
                default:
                    throw Error($"Unknown token 0x{raw.ToString("X2", CultureInfo.InvariantCulture)}", offset);
            }
        }

        private ViewStateNode?[] ReadValues(int count, int depth)
        {
            var items = new ViewStateNode?[count];
            for (var i = 0; i < count; i++)
            {
                items[i] = ReadValue(depth + 1);
            }

            return items;
        }

        private string ReadType()
        {
            var offset = position;
            var token = (ViewStateToken)ReadByte();
            switch (token)
            {
                case ViewStateToken.TypeRefAdd:
                case ViewStateToken.TypeRefAddLocal:
                {
                    var name = ReadString();
                    _types.Add(name);
                    return name;
                }

                case ViewStateToken.TypeRef:
                {
                    var index = Read7BitInt();
                    if (index < 0 || index >= _types.Count)
                    {
                        throw Error($"Type reference {index.ToString(CultureInfo.InvariantCulture)} was never added", offset);
                    }

                    return _types[index];
                }

                default:
                    throw Error("Expected a type reference (0x29, 0x2A or 0x2B)", offset);
            }
        }

        /// <summary>A count of items that each take at least <paramref name="minBytesEach"/> bytes.</summary>
        private int ReadCount(int minBytesEach)
        {
            var offset = position;
            var count = Read7BitInt();
            if (count < 0 || count > Remaining / minBytesEach)
            {
                throw Error("A length is negative or longer than the bytes left", offset);
            }

            return count;
        }

        private string ReadString()
        {
            var length = ReadCount(1);
            var offset = position;
            try
            {
                return StrictUtf8.GetString(Take(length));
            }
            catch (DecoderFallbackException e)
            {
                throw new ViewStateFormatException($"A string is not valid UTF-8 (at byte {offset.ToString(CultureInfo.InvariantCulture)})", e);
            }
        }

        private char ReadChar()
        {
            var offset = position;
            var first = bytes[position < bytes.Length ? position : throw Error("Unexpected end of data")];
            var length = first < 0x80 ? 1 : first is >= 0xC2 and <= 0xDF ? 2 : first is >= 0xE0 and <= 0xEF ? 3 : 0;
            if (length == 0)
            {
                throw Error("A char is not a valid UTF-8 character", offset);
            }

            string decoded;
            try
            {
                decoded = StrictUtf8.GetString(Take(length));
            }
            catch (DecoderFallbackException e)
            {
                throw new ViewStateFormatException($"A char is not valid UTF-8 (at byte {offset.ToString(CultureInfo.InvariantCulture)})", e);
            }

            return decoded.Length == 1 ? decoded[0] : throw Error("A char is not a single UTF-16 character", offset);
        }

        private DateTime ReadDateTime()
        {
            var offset = position;
            var binary = BitConverter.ToInt64(Take(8), 0);
            try
            {
                return DateTime.FromBinary(binary);
            }
            catch (ArgumentException e)
            {
                throw new ViewStateFormatException($"A DateTime is out of range (at byte {offset.ToString(CultureInfo.InvariantCulture)})", e);
            }
        }

        /// <summary>The 7-bit encoded int of <c>BinaryWriter.Write7BitEncodedInt</c>: at most five bytes.</summary>
        private int Read7BitInt()
        {
            var offset = position;
            uint result = 0;
            for (var shift = 0; shift < 35; shift += 7)
            {
                var b = ReadByte();
                if (shift == 28 && b > 0x0F)
                {
                    break;
                }

                result |= (uint)(b & 0x7F) << shift;
                if ((b & 0x80) == 0)
                {
                    return (int)result;
                }
            }

            throw Error("A 7-bit encoded integer is longer than five bytes", offset);
        }

        private byte ReadByte()
        {
            if (position >= bytes.Length)
            {
                throw Error("Unexpected end of data");
            }

            return bytes[position++];
        }

        private byte[] Take(int count)
        {
            if (count > Remaining)
            {
                throw Error("Unexpected end of data");
            }

            var result = new byte[count];
            System.Array.Copy(bytes, position, result, 0, count);
            position += count;
            return result;
        }

        private int Remaining => bytes.Length - position;

        private void Count(int nodes)
        {
            _nodes += nodes;
            if (_nodes > options.MaxNodes || _nodes < 0)
            {
                throw Error($"More than {options.MaxNodes.ToString(CultureInfo.InvariantCulture)} values");
            }
        }

        private ViewStateFormatException Error(string message) => new(message, position);

        private static ViewStateFormatException Error(string message, int offset) => new(message, offset);
    }
}
