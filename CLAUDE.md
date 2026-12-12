# CLAUDE.md

Rules for AI agents (and humans) working in this repo. Read [README.md](README.md) for what this is.

## Commands

```sh
dotnet build                                     # must pass with zero warnings (warnings are errors)
dotnet test --solution ViewStateReader.slnx      # xUnit v3 on Microsoft.Testing.Platform
dotnet run --project src/ViewStateReader.Cli -- <page.html>
```

## Hard rules

- **Never deserialize.** No `BinaryFormatter`, `LosFormatter`, `ObjectStateFormatter`, `Type.GetType` or
  `Activator` on anything read from a ViewState. Type names stay strings; `BinarySerialized` payloads stay bytes.
- **Bounded on hostile input.** Every length read from the stream is checked against the bytes left before anything
  is allocated. Bad input throws `ViewStateFormatException` and nothing else; the fuzz test enforces it.
- **No real ViewState from anyone's app or site in the repo.** It can carry personal data and machine-specific MACs.
  Test fixtures come from apps written for testing, with that stated next to them.
- **Keep `netstandard2.0` building.** A .NET Framework 4.8 module must be able to use the library: no records, `init`,
  ranges or APIs missing from `netstandard2.0` in `src/ViewStateReader`.
- **Format claims need a source.** A change to how a token is read updates [docs/format.md](docs/format.md) with where
  the knowledge came from.

## Code conventions

- C# latest, nullable enabled, implicit usings, file-scoped namespaces. Package versions only in
  `Directory.Packages.props`.
- Public API is tracked in `src/ViewStateReader/PublicAPI.*.txt` (the build fails on an unlisted change). New API goes
  in `PublicAPI.Unshipped.txt`. At a release, move its lines to `PublicAPI.Shipped.txt` and set
  `PackageValidationBaselineVersion` in `src/ViewStateReader/ViewStateReader.csproj` to the shipped version. Overloads, not optional
  parameters, for public methods.
- Tests: xUnit v3 + Shouldly. Build test inputs with `StateBuilder`, not opaque base64, unless the input is a captured
  fixture.
