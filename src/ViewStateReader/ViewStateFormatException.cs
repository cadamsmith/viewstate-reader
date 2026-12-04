namespace ViewStateReader;

/// <summary>
/// The input is not ViewState this library can read: bad base64, a bad header, a truncated or malformed token stream,
/// a token not supported yet, or a limit in <see cref="ViewStateDecoderOptions"/> was reached. The only exception
/// <see cref="ViewStateDecoder"/> throws for bad input.
/// </summary>
public sealed class ViewStateFormatException : Exception
{
    /// <summary>Creates the exception.</summary>
    public ViewStateFormatException()
    {
    }

    /// <summary>Creates the exception with a message.</summary>
    public ViewStateFormatException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and the error that caused it.</summary>
    public ViewStateFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    internal ViewStateFormatException(string message, int offset)
        : base($"{message} (at byte {offset.ToString(System.Globalization.CultureInfo.InvariantCulture)})")
    {
        Offset = offset;
    }

    /// <summary>Where in the decoded payload the problem was found, when known.</summary>
    public int? Offset { get; }
}
