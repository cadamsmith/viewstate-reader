using ViewStateReader;

const string Usage = """
    Usage: viewstate [<file>|-] [--field __VIEWSTATE|__EVENTVALIDATION] [--include-binary]

    Decodes ASP.NET Web Forms ViewState to JSON. The input is a saved page (HTML) or a raw value (base64,
    optionally URL-encoded). With no file, or "-", it reads standard input.

      --field           Which hidden field to read from a page. Default: __VIEWSTATE.
      --include-binary  Include BinaryFormatter payloads as base64 (they are never deserialized).

    Exit codes: 0 decoded, 1 not readable ViewState, 2 usage error.
    """;

string? path = null;
var field = "__VIEWSTATE";
var includeBinary = false;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "-h" or "--help":
            Console.Out.WriteLine(Usage);
            return 0;
        case "--include-binary":
            includeBinary = true;
            break;
        case "--field" when i + 1 < args.Length:
            field = args[++i];
            break;
        case var arg when path is null && (arg == "-" || !arg.StartsWith("--", StringComparison.Ordinal)):
            path = arg;
            break;
        default:
            Console.Error.WriteLine($"Unknown argument: {args[i]}");
            Console.Error.WriteLine(Usage);
            return 2;
    }
}

string input;
try
{
    input = path is null or "-" ? await Console.In.ReadToEndAsync() : await File.ReadAllTextAsync(path);
}
catch (IOException e)
{
    Console.Error.WriteLine(e.Message);
    return 2;
}
catch (UnauthorizedAccessException e)
{
    Console.Error.WriteLine(e.Message);
    return 2;
}

var value = input;
if (input.Contains('<', StringComparison.Ordinal))
{
    var found = field switch
    {
        "__VIEWSTATE" => ViewStateFields.FindViewState(input),
        "__EVENTVALIDATION" => ViewStateFields.FindEventValidation(input),
        _ => ViewStateFields.FindInputs(input).TryGetValue(field, out var v) ? v : null,
    };

    if (found is null)
    {
        Console.Error.WriteLine($"The page has no {field} field.");
        return 1;
    }

    value = found;
}

try
{
    Console.Out.WriteLine(ViewStateJson.Write(ViewStateDecoder.Decode(value), includeBinary));
    return 0;
}
catch (ViewStateFormatException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
