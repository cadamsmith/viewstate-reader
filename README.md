# 🔍 viewstate-reader

[![CI](https://github.com/cadamsmith/viewstate-reader/actions/workflows/ci.yml/badge.svg)](https://github.com/cadamsmith/viewstate-reader/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/cadamsmith/viewstate-reader/blob/main/LICENSE)

A safe, read-only decoder for ASP.NET Web Forms ViewState, for **both** modern .NET and .NET Framework 4.8.

- **See what a page keeps in `__VIEWSTATE`.** Point the CLI at a saved page and get the decoded state as JSON: for
  moving a page off Web Forms, testing it, or checking what personal data it carries.
- **Safe on untrusted input.** It reads the token stream as data and never deserializes anything, so a hostile
  ViewState can't run code, crash it or make it allocate without limit.

```sh
viewstate saved-page.html          # finds __VIEWSTATE in the page and prints it as JSON
viewstate - < value.txt            # or decode a raw base64 value
```

```csharp
var html = await File.ReadAllTextAsync("Default.aspx.html");
var state = ViewStateDecoder.Decode(ViewStateFields.FindViewState(html)!);
Console.WriteLine(ViewStateJson.Write(state));
```

> **Status: early alpha.** The decoder, page-field lookup, JSON output and CLI work on **unencrypted** ViewState
> only. Most apps on .NET Framework 4.5 or later encrypt theirs; for those, decrypt inside the app first and pass
> the plain bytes to `ViewStateDecoder.Decode(byte[])`. See
> [what it reads](#what-it-reads) and the [roadmap](#roadmap).

## installation

Prerelease packages on NuGet:

```sh
dotnet add package ViewStateReader --prerelease          # the library
dotnet tool install -g ViewStateReader.Tool --prerelease # the viewstate command
```

Or from source:

```sh
git clone https://github.com/cadamsmith/viewstate-reader
cd viewstate-reader
dotnet run --project src/ViewStateReader.Cli -- saved-page.html
```

## why

Web Forms pages keep their state in a base64 blob that you can't read. When you move a page off Web Forms, or test
it, or check what personal data it carries, you need to see what's inside. The existing decoders are written in
Python or are GPL desktop tools, and the formatter built into .NET Framework is a deserializer: running it on
untrusted input is a known way to run attacker-chosen code.

## safe by design

- **Never deserializes.** The `ObjectStateFormatter` token stream is read as plain data. No type named in the
  ViewState is loaded or instantiated; type names are just strings.
- **BinaryFormatter payloads stay opaque bytes.** The JSON output shows only their length unless you ask for the bytes.
- **Bounded.** Every length is checked against the bytes actually left, and depth, total values and payload size have
  limits (`ViewStateDecoderOptions`). Bad input ends in a `ViewStateFormatException`, never a crash, a hang or a huge
  allocation. A fuzz test holds it to that.

Found a way around any of this? Please report it privately: see [SECURITY.md](SECURITY.md).

## what it reads

- Unencrypted ViewState in the `ObjectStateFormatter` format (`0xFF 0x01`).
- Values split across fields by `MaxPageStateFieldLength` (`__VIEWSTATE1`, … with `__VIEWSTATEFIELDCOUNT`).
- The MAC signature after the state: its length and a guess at the algorithm, **not verified**.

**Which apps that covers.** An app whose `Web.config` has `<httpRuntime targetFramework="4.5" />` or later runs in
ASP.NET 4.5 crypto mode. There, ViewState is always encrypted and signed, whatever `ViewStateEncryptionMode` says.
That includes every project made from the 4.5+ templates. Both test apps tried so far (targetFramework 4.6.1 and
4.8) are in this mode, and every page captured from one of them was encrypted. Unencrypted ViewState comes from apps
without that setting, such as apps upgraded from .NET 4.0 or earlier that never added it.

Not planned: decryption. Not yet: MAC verification, the 4.5+ event validation store, and the
.NET 1.x text format.
The token table and how sure each entry is are in [docs/format.md](docs/format.md).

## requirements

`netstandard2.0` (so a .NET Framework 4.8 `IHttpModule` can use it) and `net10.0`. No package dependencies on
either, so it adds one DLL to a .NET Framework app and no binding redirects.

## roadmap

1. Check the decoder against plain ViewState captured from a running Web Forms app, decrypted inside the app, and
   add it as test fixtures. Every token has been checked against the .NET Framework reference source, and the
   `net48` tests decode bytes from the real `ObjectStateFormatter`; no captured page is tested yet.
2. The event validation store token, so `__EVENTVALIDATION` decodes too.
3. Optional reading of `BinaryFormatter` payloads with `System.Formats.Nrbf` (still without deserializing).
4. A structural diff of two decoded states, for comparing a page before and after a change.

Decrypting ViewState offline with a supplied `machineKey` isn't planned. This library decodes the plain bytes; getting
them is left to code running inside the app, where ASP.NET already holds the keys.

## build

```sh
dotnet build
dotnet test --solution ViewStateReader.slnx
```

## license

MIT. Built alongside Quelvo, a tool that migrates .NET Framework apps to modern .NET.
