namespace ViewStateReader;

/// <summary>
/// Limits that keep decoding cheap on hostile input. Every length in the stream is also checked against the bytes
/// actually left, so a forged length can never allocate more than the input holds.
/// </summary>
public sealed class ViewStateDecoderOptions
{
    /// <summary>The defaults.</summary>
    public static ViewStateDecoderOptions Default { get; } = new();

    /// <summary>The largest base64-decoded payload accepted. Default 16 MiB.</summary>
    public int MaxPayloadBytes { get; set; } = 16 * 1024 * 1024;

    /// <summary>How deeply values may nest. Default 256; real pages nest a few dozen levels.</summary>
    public int MaxDepth { get; set; } = 256;

    /// <summary>How many values may be decoded in total. Default 2,000,000.</summary>
    public int MaxNodes { get; set; } = 2_000_000;
}
