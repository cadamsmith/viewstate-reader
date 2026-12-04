namespace ViewStateReader;

/// <summary>
/// One decoded value. Every node is plain data: no type named in the ViewState is ever loaded or instantiated.
/// </summary>
public sealed class ViewStateNode
{
    private static readonly IReadOnlyList<ViewStateNode?> NoItems = new ViewStateNode?[0];
    private static readonly IReadOnlyList<KeyValuePair<ViewStateNode, ViewStateNode>> NoEntries =
        new KeyValuePair<ViewStateNode, ViewStateNode>[0];

    internal ViewStateNode(
        ViewStateToken token,
        int offset,
        object? value = null,
        string? typeName = null,
        IReadOnlyList<ViewStateNode?>? items = null,
        IReadOnlyList<KeyValuePair<ViewStateNode, ViewStateNode>>? entries = null)
    {
        Token = token;
        Offset = offset;
        Value = value;
        TypeName = typeName;
        Items = items ?? NoItems;
        Entries = entries ?? NoEntries;
    }

    /// <summary>The token the value was written with.</summary>
    public ViewStateToken Token { get; }

    /// <summary>Where the token starts, in bytes from the start of the decoded payload (after base64).</summary>
    public int Offset { get; }

    /// <summary>
    /// The value of a scalar: <see cref="string"/>, <see cref="int"/>, <see cref="short"/>, <see cref="byte"/>,
    /// <see cref="char"/>, <see cref="double"/>, <see cref="float"/>, <see cref="bool"/>,
    /// <see cref="System.DateTime"/>, <see cref="ViewStateUnit"/>, <see cref="ViewStateColor"/> or <see cref="T:byte[]"/>
    /// (the opaque bytes of a <see cref="ViewStateToken.BinarySerialized"/>). <see langword="null"/> for containers and
    /// for <see cref="ViewStateToken.Null"/>.
    /// </summary>
    public object? Value { get; }

    /// <summary>
    /// The type named by an <see cref="ViewStateToken.IntEnum"/>, <see cref="ViewStateToken.Array"/>,
    /// <see cref="ViewStateToken.SparseArray"/>, <see cref="ViewStateToken.StringFormatted"/> or
    /// <see cref="ViewStateToken.Type"/>, as written. Only a name: it is never resolved.
    /// </summary>
    public string? TypeName { get; }

    /// <summary>
    /// The values of a pair, triplet, array or list, in order. A sparse array has <see langword="null"/> where no value
    /// was written.
    /// </summary>
    public IReadOnlyList<ViewStateNode?> Items { get; }

    /// <summary>The key and value pairs of a <see cref="ViewStateToken.Hashtable"/> or <see cref="ViewStateToken.HybridDictionary"/>.</summary>
    public IReadOnlyList<KeyValuePair<ViewStateNode, ViewStateNode>> Entries { get; }

    /// <inheritdoc />
    public override string ToString() => Value is null ? Token.ToString() : $"{Token}: {Value}";
}

/// <summary>A <c>System.Web.UI.WebControls.Unit</c>: a number and what it measures.</summary>
public readonly struct ViewStateUnit : IEquatable<ViewStateUnit>
{
    /// <summary>Creates a unit.</summary>
    public ViewStateUnit(double value, int unitType)
    {
        Value = value;
        UnitType = unitType;
    }

    /// <summary>The number.</summary>
    public double Value { get; }

    /// <summary>The <c>UnitType</c> enum value: 1 pixel, 2 point, 3 pica, 4 inch, 5 mm, 6 cm, 7 percentage, 8 em, 9 ex.</summary>
    public int UnitType { get; }

    /// <summary>The CSS suffix for <see cref="UnitType"/>, or <c>?N</c> for a value outside the enum.</summary>
    public string Suffix => UnitType switch
    {
        1 => "px",
        2 => "pt",
        3 => "pc",
        4 => "in",
        5 => "mm",
        6 => "cm",
        7 => "%",
        8 => "em",
        9 => "ex",
        _ => "?" + UnitType.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    /// <inheritdoc />
    public override string ToString() => Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + Suffix;

    /// <inheritdoc />
    public bool Equals(ViewStateUnit other) => Value.Equals(other.Value) && UnitType == other.UnitType;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is ViewStateUnit other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => (Value.GetHashCode() * 397) ^ UnitType;

    /// <summary>Equality.</summary>
    public static bool operator ==(ViewStateUnit left, ViewStateUnit right) => left.Equals(right);

    /// <summary>Inequality.</summary>
    public static bool operator !=(ViewStateUnit left, ViewStateUnit right) => !left.Equals(right);
}

/// <summary>A colour: either 32-bit ARGB, a <c>KnownColor</c> enum value, or empty.</summary>
public readonly struct ViewStateColor : IEquatable<ViewStateColor>
{
    private ViewStateColor(int? argb, int? knownColor)
    {
        Argb = argb;
        KnownColor = knownColor;
    }

    /// <summary>The ARGB value, for a <see cref="ViewStateToken.Color"/>.</summary>
    public int? Argb { get; }

    /// <summary>The <c>System.Drawing.KnownColor</c> value, for a <see cref="ViewStateToken.KnownColor"/>.</summary>
    public int? KnownColor { get; }

    /// <summary>True for <c>Color.Empty</c>.</summary>
    public bool IsEmpty => Argb is null && KnownColor is null;

    /// <summary>A colour from its ARGB value.</summary>
    public static ViewStateColor FromArgb(int argb) => new(argb, null);

    /// <summary>A colour from its <c>KnownColor</c> value.</summary>
    public static ViewStateColor FromKnownColor(int knownColor) => new(null, knownColor);

    /// <summary><c>Color.Empty</c>.</summary>
    public static ViewStateColor Empty => default;

    /// <inheritdoc />
    public override string ToString() =>
        Argb is { } argb ? "#" + argb.ToString("X8", System.Globalization.CultureInfo.InvariantCulture)
        : KnownColor is { } known ? "KnownColor:" + known.ToString(System.Globalization.CultureInfo.InvariantCulture)
        : "Empty";

    /// <inheritdoc />
    public bool Equals(ViewStateColor other) => Argb == other.Argb && KnownColor == other.KnownColor;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is ViewStateColor other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => ((Argb ?? 0) * 397) ^ (KnownColor ?? -1);

    /// <summary>Equality.</summary>
    public static bool operator ==(ViewStateColor left, ViewStateColor right) => left.Equals(right);

    /// <summary>Inequality.</summary>
    public static bool operator !=(ViewStateColor left, ViewStateColor right) => !left.Equals(right);
}
