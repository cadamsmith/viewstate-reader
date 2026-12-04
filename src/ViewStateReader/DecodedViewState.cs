namespace ViewStateReader;

/// <summary>The result of decoding one ViewState value.</summary>
public sealed class DecodedViewState
{
    internal DecodedViewState(ViewStateNode root, byte[] signature, int payloadLength)
    {
        Root = root;
        Signature = signature;
        PayloadLength = payloadLength;
    }

    /// <summary>The decoded state: usually a <see cref="ViewStateToken.Pair"/> of page state and control state.</summary>
    public ViewStateNode Root { get; }

    /// <summary>
    /// The bytes after the state: the MAC when <c>EnableViewStateMac</c> is on (the default), empty otherwise. It is
    /// not checked; see <see cref="SignatureAlgorithmGuess"/>.
    /// </summary>
    public byte[] Signature { get; }

    /// <summary>The length of the base64-decoded value, state and signature together.</summary>
    public int PayloadLength { get; }

    /// <summary>
    /// The MAC algorithm the signature length suggests: <c>HMACSHA1</c> (20 bytes), <c>HMACSHA256</c> (32),
    /// <c>HMACSHA384</c> (48), <c>HMACSHA512</c> (64) or <c>MD5</c> (16); <see langword="null"/> when there is no
    /// signature, and <c>unknown</c> for any other length. A guess from the length only: the MAC is not verified.
    /// </summary>
    public string? SignatureAlgorithmGuess => Signature.Length switch
    {
        0 => null,
        16 => "MD5",
        20 => "HMACSHA1",
        32 => "HMACSHA256",
        48 => "HMACSHA384",
        64 => "HMACSHA512",
        _ => "unknown",
    };
}
