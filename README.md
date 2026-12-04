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

> **Status: early alpha.** The decoder, page-field lookup, JSON output and CLI work, and are tested against
> hand-built inputs and one public sample. They have not yet been checked against ViewState from a real running app;
> see the [roadmap](#roadmap).

## installation

Not on NuGet yet. Build from source:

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

## what it reads

- Unencrypted ViewState in the `ObjectStateFormatter` format (`0xFF 0x01`), the format of .NET Framework 2.0 to 4.8.
- Values split across fields by `MaxPageStateFieldLength` (`__VIEWSTATE1`, … with `__VIEWSTATEFIELDCOUNT`).
- The MAC signature after the state: its length and a guess at the algorithm, **not verified**.

Not yet: encrypted ViewState, MAC verification, the 4.5+ event validation store, and the .NET 1.x text format.
The token table and how sure each entry is are in [docs/format.md](docs/format.md).

## requirements

`netstandard2.0` (so a .NET Framework 4.8 `IHttpModule` can use it) and `net10.0`. No dependencies on .NET 10;
`System.Text.Json` on `netstandard2.0`.

## roadmap

1. Check every token against the .NET Framework reference source and against real pages captured from a running
   Web Forms app, and add those pages as test fixtures.
2. MAC verification from a supplied `machineKey`, including .NET 4.5 purpose-based key derivation.
3. The event validation store token, so `__EVENTVALIDATION` decodes too.
4. Optional reading of `BinaryFormatter` payloads with `System.Formats.Nrbf` (still without deserializing).
5. A structural diff of two decoded states, for comparing a page before and after a change.
6. Decryption from a supplied `machineKey`.

## build

```sh
dotnet build
dotnet test --solution ViewStateReader.slnx
```

## license

MIT. Built alongside Quelvo, a tool that migrates .NET Framework apps to modern .NET.
