namespace ViewStateReader;

/// <summary>
/// The one-byte tokens of the <c>ObjectStateFormatter</c> format (format marker <c>0xFF</c>, version <c>0x01</c>), which
/// ASP.NET Web Forms uses for <c>__VIEWSTATE</c> and control state. There is no published specification; see
/// <c>docs/format.md</c> for where each value comes from and how sure it is.
/// </summary>
public enum ViewStateToken : byte
{
    /// <summary>A 16-bit integer, two bytes little-endian.</summary>
    Int16 = 0x01,

    /// <summary>A 32-bit integer, 7-bit encoded.</summary>
    Int32 = 0x02,

    /// <summary>One byte.</summary>
    Byte = 0x03,

    /// <summary>One character, UTF-8 encoded.</summary>
    Char = 0x04,

    /// <summary>A string: 7-bit encoded byte length, then UTF-8.</summary>
    String = 0x05,

    /// <summary>A <see cref="System.DateTime"/> as the 64-bit value of <c>DateTime.ToBinary</c>.</summary>
    DateTime = 0x06,

    /// <summary>A 64-bit float.</summary>
    Double = 0x07,

    /// <summary>A 32-bit float.</summary>
    Single = 0x08,

    /// <summary>A colour as a 32-bit ARGB value.</summary>
    Color = 0x09,

    /// <summary>A colour as a 7-bit encoded <c>KnownColor</c> value.</summary>
    KnownColor = 0x0A,

    /// <summary>An enum value: its type, then a 7-bit encoded integer.</summary>
    IntEnum = 0x0B,

    /// <summary><c>Color.Empty</c>.</summary>
    EmptyColor = 0x0C,

    /// <summary>A <c>System.Web.UI.Pair</c>: two values.</summary>
    Pair = 0x0F,

    /// <summary>A <c>System.Web.UI.Triplet</c>: three values.</summary>
    Triplet = 0x10,

    /// <summary>A typed array: element type, 7-bit encoded length, then each value.</summary>
    Array = 0x14,

    /// <summary>A string array: 7-bit encoded length, then each string.</summary>
    StringArray = 0x15,

    /// <summary>An <c>ArrayList</c>: 7-bit encoded count, then each value.</summary>
    ArrayList = 0x16,

    /// <summary>A <c>Hashtable</c>: 7-bit encoded count, then key and value pairs.</summary>
    Hashtable = 0x17,

    /// <summary>A <c>HybridDictionary</c>: 7-bit encoded count, then key and value pairs.</summary>
    HybridDictionary = 0x18,

    /// <summary>A <see cref="System.Type"/> reference.</summary>
    Type = 0x19,

    /// <summary>A <c>System.Web.UI.WebControls.Unit</c>: a 64-bit float, then a 32-bit unit type.</summary>
    Unit = 0x1B,

    /// <summary><c>Unit.Empty</c>.</summary>
    EmptyUnit = 0x1C,

    /// <summary>The event validation store (.NET 4.5+). Not decoded yet.</summary>
    EventValidationStore = 0x1D,

    /// <summary>A string that is also added to the string table.</summary>
    IndexedStringAdd = 0x1E,

    /// <summary>
    /// A reference to an earlier <see cref="IndexedStringAdd"/>, by one-byte index into a table of 255 slots that wraps
    /// back to slot 0 when full.
    /// </summary>
    IndexedString = 0x1F,

    /// <summary>A value written through its <c>TypeConverter</c>: its type, then a string.</summary>
    StringFormatted = 0x28,

    /// <summary>A type, by assembly-qualified name, added to the type table.</summary>
    TypeRefAdd = 0x29,

    /// <summary>A type from <c>System.Web</c>, by full name, added to the type table.</summary>
    TypeRefAddLocal = 0x2A,

    /// <summary>
    /// A reference to an earlier type, by 7-bit encoded index into the type table. Indexes 0 to 3 are always
    /// <c>object</c>, <c>int</c>, <c>string</c> and <c>bool</c>, which are never written out.
    /// </summary>
    TypeRef = 0x2B,

    /// <summary>
    /// A <c>BinaryFormatter</c> payload: 7-bit encoded length, then the bytes. Kept as opaque bytes; never deserialized.
    /// </summary>
    BinarySerialized = 0x32,

    /// <summary>A sparse array: element type, length, count of set items, then index and value for each.</summary>
    SparseArray = 0x3C,

    /// <summary><see langword="null"/>.</summary>
    Null = 0x64,

    /// <summary>The empty string.</summary>
    EmptyString = 0x65,

    /// <summary>The integer zero.</summary>
    ZeroInt32 = 0x66,

    /// <summary><see langword="true"/>.</summary>
    True = 0x67,

    /// <summary><see langword="false"/>.</summary>
    False = 0x68,
}
