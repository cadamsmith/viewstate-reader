# Security policy

ViewStateReader exists to read ViewState that may be hostile, so a way to break that promise is a security bug.

## Reporting

Report privately through GitHub: **[Report a vulnerability](https://github.com/cadamsmith/viewstate-reader/security/advisories/new)**
(the repository's Security tab). Please don't open a public issue or pull request for it.

Include the input that triggers it (base64 is fine) or a `StateBuilder` snippet, and what happens. Don't send
ViewState captured from a real site or app: it can hold personal data. Build an input that shows the same thing.

You should hear back within a week. Once a fix is released, the advisory is published with credit, unless you'd
rather not be named.

## In scope

The guarantees in the [README](https://github.com/cadamsmith/viewstate-reader#safe-by-design), for any input to
`ViewStateDecoder`, `ViewStateFields` and the `viewstate` tool:

- anything that loads a type, runs code, or deserializes a payload named in the input;
- an exception other than `ViewStateFormatException` from decoding (or `ArgumentNullException` for a null argument);
- a crash, including a stack overflow, or a hang;
- memory or time out of proportion to the input, past the limits in `ViewStateDecoderOptions`;
- `BinaryFormatter` payload bytes appearing in JSON output without `--include-binary` / `includeBinary`.

## Not in scope

- The MAC is not verified, and the decoder never claims it is; it reads data that may be forged.
- Encrypted ViewState is not read.
- Vulnerabilities in ASP.NET itself, or in an app's ViewState. Report those to Microsoft or to the app's owner.

## Supported versions

Only the latest release gets fixes while the package is in prerelease.
