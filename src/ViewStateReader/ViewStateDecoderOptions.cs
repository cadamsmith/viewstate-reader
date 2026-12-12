using System.Globalization;

namespace ViewStateReader;

/// <summary>
/// Limits that keep decoding cheap on hostile input. Every length in the stream is also checked against the bytes
/// actually left, so a forged length can never allocate more than the input holds.
/// </summary>
/// <remarks>
/// Each decode copies the limits when it starts, so changing an instance later does not affect a decode already
/// running. Pass <see langword="null"/> to the decoder for the defaults.
/// </remarks>
public sealed class ViewStateDecoderOptions
{
    /// <summary>The highest <see cref="MaxDepth"/> accepted. Decoding and JSON writing recurse once per level.</summary>
    /// <remarks>A property, not a constant, so a later version can change it without recompiling callers.</remarks>
    public static int MaxDepthLimit => 512;

    private int _maxPayloadBytes = 16 * 1024 * 1024;
    private int _maxDepth = 256;
    private int _maxNodes = 2_000_000;

    /// <summary>The largest base64-decoded payload accepted, at least 2. Default 16 MiB.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 2.</exception>
    public int MaxPayloadBytes
    {
        get => _maxPayloadBytes;
        set => _maxPayloadBytes = InRange(value, 2, int.MaxValue, nameof(MaxPayloadBytes));
    }

    /// <summary>
    /// How deeply values may nest, from 1 to <see cref="MaxDepthLimit"/>. Default 256; real pages nest a few dozen
    /// levels.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside 1 to <see cref="MaxDepthLimit"/>.</exception>
    public int MaxDepth
    {
        get => _maxDepth;
        set => _maxDepth = InRange(value, 1, MaxDepthLimit, nameof(MaxDepth));
    }

    /// <summary>How many values may be decoded in total, at least 1. Default 2,000,000.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public int MaxNodes
    {
        get => _maxNodes;
        set => _maxNodes = InRange(value, 1, int.MaxValue, nameof(MaxNodes));
    }

    private static int InRange(int value, int min, int max, string name) =>
        value >= min && value <= max
            ? value
            : throw new ArgumentOutOfRangeException(
                name,
                value,
                $"{name} must be from {min.ToString(CultureInfo.InvariantCulture)} to {max.ToString(CultureInfo.InvariantCulture)}.");
}
