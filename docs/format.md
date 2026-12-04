# The ObjectStateFormatter format

There is no published specification. This table is what the decoder implements, and where each entry comes from.

A value starts with `0xFF 0x01` (format marker, version 1), then one value, then (when `EnableViewStateMac` is on)
the MAC. Integers marked *7-bit* use `BinaryWriter.Write7BitEncodedInt`; strings are a 7-bit byte length then UTF-8.
A **type** is one of `0x29` (assembly-qualified name, added to the type table), `0x2A` (`System.Web` full name,
added) or `0x2B` (7-bit index into the type table).

**Sources.** *RS*: the .NET Framework reference source (`System.Web/UI/ObjectStateFormatter.cs`), as recalled when
this was written; it still has to be re-checked line by line (roadmap item 1). *PY*: agrees with the MIT-licensed
Python decoder [yuvadm/viewstate](https://github.com/yuvadm/viewstate) 0.7.0. No entry has been checked against
ViewState captured from a running app yet.

| Token | Name | Payload | Source |
|---|---|---|---|
| `0x01` | Int16 | 2 bytes, little-endian | RS. PY reads no payload |
| `0x02` | Int32 | 7-bit int | RS, PY |
| `0x03` | Byte | 1 byte | RS |
| `0x04` | Char | 1–3 bytes UTF-8 | RS |
| `0x05` | String | string | RS, PY |
| `0x06` | DateTime | 8 bytes, `DateTime.ToBinary` | RS; PY skips 8 bytes |
| `0x07` | Double | 8 bytes | RS |
| `0x08` | Single | 4 bytes | RS |
| `0x09` | Color | 4 bytes ARGB | RS, PY |
| `0x0A` | KnownColor | 7-bit int | RS. PY reads 1 byte (same below 128) |
| `0x0B` | IntEnum | type, 7-bit int | RS, PY |
| `0x0C` | EmptyColor | none | RS, PY |
| `0x0F` | Pair | 2 values | RS, PY |
| `0x10` | Triplet | 3 values | RS, PY |
| `0x14` | Array | type, 7-bit length, values | RS, PY |
| `0x15` | StringArray | 7-bit length, strings | RS, PY |
| `0x16` | ArrayList | 7-bit count, values | RS, PY |
| `0x17` | Hashtable | 7-bit count, key and value pairs | RS |
| `0x18` | HybridDictionary | 7-bit count, key and value pairs | RS. PY reads the count as 1 byte |
| `0x19` | Type | type | RS |
| `0x1B` | Unit | 8-byte double, 4-byte unit type | RS, PY (12 bytes) |
| `0x1C` | EmptyUnit | none | RS |
| `0x1D` | EventValidationStore | not decoded yet: decoding stops with an error | RS |
| `0x1E` | IndexedStringAdd | string, added to the string table | RS, PY |
| `0x1F` | IndexedString | 1-byte index into the string table | RS. PY reads a 7-bit int (same below 128) |
| `0x28` | StringFormatted | type, string | RS, PY |
| `0x32` | BinarySerialized | 7-bit length, bytes (kept opaque) | RS, PY |
| `0x3C` | SparseArray | type, 7-bit length, 7-bit count, then 7-bit index and value per item | RS, PY |
| `0x64` | Null | none | RS, PY |
| `0x65` | EmptyString | none | RS, PY |
| `0x66` | ZeroInt32 | none | RS, PY |
| `0x67` | True | none | RS, PY |
| `0x68` | False | none | RS, PY |

## MAC

After the value, the rest of the bytes are the MAC. Its length suggests the algorithm (20 HMACSHA1, 32 HMACSHA256,
48 HMACSHA384, 64 HMACSHA512, 16 MD5). It is reported, not verified.
