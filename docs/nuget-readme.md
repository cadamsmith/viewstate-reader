# ViewStateReader

A safe, read-only decoder for ASP.NET Web Forms ViewState, for **both** modern .NET and .NET Framework 4.8.

- **See what a page keeps in `__VIEWSTATE`**, as a tree of values or as JSON: for moving a page off Web Forms,
  testing it, or checking what personal data it carries.
- **Safe on untrusted input.** It reads the token stream as data and never deserializes anything, so a hostile
  ViewState can't run code, crash it or make it allocate without limit.

> **Early release (0.x): the API may still change.** It reads **unencrypted** ViewState only. Most apps on .NET Framework 4.5 or later encrypt theirs;
> for those, decrypt inside the app first and pass the plain bytes to `ViewStateDecoder.Decode(byte[])`.
> [What it reads](https://github.com/cadamsmith/viewstate-reader#what-it-reads).

## Library

```sh
dotnet add package ViewStateReader
```

```csharp
using ViewStateReader;

var html = await File.ReadAllTextAsync("Default.aspx.html");
var state = ViewStateDecoder.Decode(ViewStateFields.FindViewState(html)!);
Console.WriteLine(ViewStateJson.Write(state));
```

Bad input throws `ViewStateFormatException` and nothing else; `ViewStateDecoder.TryDecode` returns `false` instead.
Limits on size, depth and value count are in `ViewStateDecoderOptions`.

Targets `netstandard2.0` (so a .NET Framework 4.8 `IHttpModule` can use it) and `net10.0`, with no package
dependencies: it adds one DLL to an app, and no binding redirects.

## Command-line tool

```sh
dotnet tool install -g ViewStateReader.Tool

viewstate saved-page.html          # finds __VIEWSTATE in the page and prints it as JSON
viewstate - < value.txt            # or decode a raw base64 value
```

## More

- [Source, issues and roadmap](https://github.com/cadamsmith/viewstate-reader)
- [The token format, and where each entry comes from](https://github.com/cadamsmith/viewstate-reader/blob/main/docs/format.md)
- [Reporting a security issue](https://github.com/cadamsmith/viewstate-reader/security/policy)

MIT licensed.
