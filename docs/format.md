# The ObjectStateFormatter format

There is no published specification. This table is what the decoder implements, and where each entry comes from.

A value starts with `0xFF 0x01` (format marker, version 1), then one value, then (when `EnableViewStateMac` is on)
the MAC. Integers marked *7-bit* use `BinaryWriter.Write7BitEncodedInt`; strings are a 7-bit byte length then UTF-8.
A **type** is one of `0x29` (assembly-qualified name, added to the type table), `0x2A` (`System.Web` full name,
added) or `0x2B` (7-bit index into the type table).

**The two tables.** Both start fresh for each value (`InitializeDeserializer`, line 723).

- The **type table** starts with four types that are never written out: 0 `object`, 1 `int`, 2 `string`, 3 `bool`
  (`KnownTypes`, line 107). So an `object[]` is `0x14 0x2B 0x00 …`, and the first type the stream adds gets index 4.
  The decoder reports these four as `System.Object`, `System.Int32`, `System.String` and `System.Boolean`; those
  names are ours, not on the wire.
- The **string table** used by `0x1E`/`0x1F` has 255 slots (`StringTableSize = Byte.MaxValue`, line 121). The 256th
  added string goes back into slot 0 and replaces what was there (`AddDeserializationStringReference`).

**Sources.** *RS*: the .NET Framework reference source,
[`System.Web/UI/ObjectStateFormatter.cs`](https://github.com/microsoft/referencesource/blob/4251daa76e0aae7330139978648fc04f5c7b8ccb/System.Web/UI/ObjectStateFormatter.cs)
at commit `4251daa`. Every entry was checked line by line against it: token values at lines 48–100, reading in
`DeserializeValue` (line 499), `DeserializeIndexedString` (423) and `DeserializeType` (449), and writing in
`SerializeValue`. Line numbers on this page refer to that file. *PY*: agrees with the MIT-licensed Python decoder
[yuvadm/viewstate](https://github.com/yuvadm/viewstate) 0.7.0; where PY differs, RS decides. *OSF*: decoded from bytes
written by the real `ObjectStateFormatter.Serialize` in the `net48` tests, which run on Windows CI only. No entry has
been checked against ViewState captured from a running app yet.

| Token | Name | Payload | Source |
|---|---|---|---|
| `0x01` | Int16 | 2 bytes, little-endian | RS, OSF. PY reads no payload |
| `0x02` | Int32 | 7-bit int | RS, PY, OSF |
| `0x03` | Byte | 1 byte | RS, OSF |
| `0x04` | Char | 1–3 bytes UTF-8 | RS, OSF |
| `0x05` | String | string | RS, PY, OSF |
| `0x06` | DateTime | 8 bytes, `DateTime.ToBinary` | RS, OSF; PY skips 8 bytes |
| `0x07` | Double | 8 bytes | RS, OSF |
| `0x08` | Single | 4 bytes | RS, OSF |
| `0x09` | Color | 4 bytes ARGB | RS, PY, OSF |
| `0x0A` | KnownColor | 7-bit int | RS, OSF. PY reads 1 byte (same below 128) |
| `0x0B` | IntEnum | type, 7-bit int | RS, PY, OSF |
| `0x0C` | EmptyColor | none | RS, PY, OSF |
| `0x0F` | Pair | 2 values | RS, PY, OSF |
| `0x10` | Triplet | 3 values | RS, PY, OSF |
| `0x14` | Array | type, 7-bit length, values | RS, PY, OSF |
| `0x15` | StringArray | 7-bit length, strings | RS, PY, OSF |
| `0x16` | ArrayList | 7-bit count, values | RS, PY, OSF |
| `0x17` | Hashtable | 7-bit count, key and value pairs | RS, OSF |
| `0x18` | HybridDictionary | 7-bit count, key and value pairs | RS, OSF. PY reads the count as 1 byte |
| `0x19` | Type | type | RS, OSF |
| `0x1B` | Unit | 8-byte double, 4-byte unit type | RS, PY (12 bytes), OSF |
| `0x1C` | EmptyUnit | none | RS, OSF |
| `0x1D` | EventValidationStore | not decoded yet: decoding stops with an error | RS |
| `0x1E` | IndexedStringAdd | string, added to the string table | RS, PY, OSF |
| `0x1F` | IndexedString | 1-byte index into the 255-slot string table | RS, OSF. PY reads a 7-bit int (same below 128) |
| `0x28` | StringFormatted | type, string | RS, PY, OSF |
| `0x32` | BinarySerialized | 7-bit length, bytes (kept opaque) | RS, PY, OSF |
| `0x3C` | SparseArray | type, 7-bit length, 7-bit count, then 7-bit index and value per item | RS, PY, OSF |
| `0x64` | Null | none | RS, PY, OSF |
| `0x65` | EmptyString | none | RS, PY, OSF |
| `0x66` | ZeroInt32 | none | RS, PY, OSF |
| `0x67` | True | none | RS, PY, OSF |
| `0x68` | False | none | RS, PY, OSF |

## Page state fields

A page carries its state in hidden inputs. `ViewStateFields.FindStateFields` returns these, the ones a postback must
send back as they were rendered:

| Field | When the page renders it | Source |
|---|---|---|
| `__VIEWSTATE` | Always on a server form, empty when there is no state | `RenderViewStateFields` |
| `__VIEWSTATE1` … `__VIEWSTATEn` | ViewState longer than `MaxPageStateFieldLength`, split into parts | `RenderViewStateFields` |
| `__VIEWSTATEFIELDCOUNT` | With the split parts: how many there are, `__VIEWSTATE` included | `RenderViewStateFields`, `RequestViewStateString` |
| `__VIEWSTATEENCRYPTED` | ViewState is encrypted; the value is empty | `EndFormRenderHiddenFields` |
| `__EVENTVALIDATION` | Event validation is on and the page registered a value | `ClientScriptManager.SaveEventValidationField` |
| `__PREVIOUSPAGE` | A control posts to another page (cross-page postback) | `EndFormRenderHiddenFields` |

A split part's name is `__VIEWSTATE` and then the part's number in invariant-culture digits, from 1. The parts are
joined in number order up to the field count (`RequestViewStateString`), so `FindViewState` joins them that way.

Not state, so left out: `__VIEWSTATEGENERATOR` (a hash of the page's type in hex, used only to choose an error
message, line 2261), and `__EVENTTARGET`, `__EVENTARGUMENT`, `__LASTFOCUS` and the scroll positions, which the
browser sets for each postback.

**Source.** [`System.Web/UI/Page.cs`](https://github.com/microsoft/referencesource/blob/4251daa76e0aae7330139978648fc04f5c7b8ccb/System.Web/UI/Page.cs)
at commit `4251daa`: the names at lines 319–337, `RequestViewStateString` (line 1043), `RenderViewStateFields`
(2219) and `EndFormRenderHiddenFields` (2421); and
[`System.Web/UI/ClientScriptManager.cs`](https://github.com/microsoft/referencesource/blob/4251daa76e0aae7330139978648fc04f5c7b8ccb/System.Web/UI/ClientScriptManager.cs)
`SaveEventValidationField` (line 167). Not yet checked against a captured page.

## MAC

After the value, the rest of the bytes are the MAC. Its length suggests the algorithm (20 HMACSHA1, 32 HMACSHA256,
48 HMACSHA384, 64 HMACSHA512, 16 MD5). It is reported, not verified.
