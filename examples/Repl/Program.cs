using System.Text.RegularExpressions;
using Comandus;

const string PROMPT = "> ";

// Windows consoles default to a code page without Lithuanian letters.
Console.OutputEncoding = System.Text.Encoding.UTF8;

var builder = SchemaSet.Create().WithMessages(Lithuanian);
var s = builder.Schema("policy");
s.Key("AK").Digits(11).Named("AsmensKodas").Required();
s.Key("NR").Regex("[A-Z]{3}[0-9]{3}", RegexOptions.IgnoreCase, IsPlatePrefix).Named("Numeris");
s.Key("TP").Lookup(("VCA", "VCA"), ("KAS", "KASKO")).Named("Tipas");
s.Key("SUM").Money(suffixes: new Dictionary<string, string> { ["E"] = "EUR", ["U"] = "USD" }).Named("Suma");
s.Key("REP").Text().Named("Ataskaita").Many();
var schemas = builder.Build();

string[] demo =
[
    "AK37106207008NRGGG123",                   // complete
    "TPVCA AK37106207008 SUM100.50U REPa@b.lt", // complete, spaces and money
    "AK3710620",                               // incomplete value
    "AK37106207008 NRGG",                      // incomplete plate (prefix predicate)
    "AK37106207008 S",                         // incomplete key
    "AK371X NRGGG123",                         // invalid value
    "AK37106207008 ??? NRGGG123",              // unrecognized, then recovery at the next key
    "NRGGG123 NRAAA111",                       // duplicate and missing required field
];

if (args.Contains("--demo") || Console.IsInputRedirected)
{
    foreach (var line in demo)
    {
        Console.WriteLine(PROMPT + line);
        Show(schemas.Parse(line));
    }
    return;
}

Console.WriteLine("Įveskite eilutę (tuščia eilutė - išeiti).");
while (true)
{
    Console.Write(PROMPT);
    var line = Console.ReadLine();
    if (string.IsNullOrWhiteSpace(line)) break;
    Show(schemas.Parse(line));
}

static void Show(ParseResult result)
{
    Console.WriteLine($"  būsena: {result.State}");
    foreach (var c in result.Commands) Console.WriteLine($"  {c.Name,-12} = {c.Value}");
    Console.WriteLine("  žetonai: " + string.Join(" ", result.Tokens.Select(t => $"{t.Text}:{t.State}")));
    foreach (var d in result.Diagnostics)
    {
        Console.WriteLine($"  {result.Input}");
        Console.WriteLine($"  {new string(' ', d.Span.Start)}{new string('^', Math.Max(1, d.Span.Length))} {d.Code}: {d.Message}");
    }
    Console.WriteLine("  galima: " + string.Join(", ", result.AvailableFields.Select(f => f.Key ?? f.Name)));
    Console.WriteLine();
}

// Lets a half-typed plate be "still typing" instead of "wrong".
static bool IsPlatePrefix(string rest) => Regex.IsMatch(rest, "^[A-Z]{1,3}$|^[A-Z]{3}[0-9]{1,2}$", RegexOptions.IgnoreCase);

static string? Lithuanian(Diagnostic d) => d.Code switch
{
    DiagnosticCode.UnknownSchema => "Įvestis neprasideda schemos raktu.",
    DiagnosticCode.Unrecognized => $"Neatpažinta įvestis '{d.Text}'.",
    DiagnosticCode.MissingValue => $"Laukui '{d.Field}' trūksta reikšmės.",
    DiagnosticCode.InvalidValue => $"Netinkama lauko '{d.Field}' reikšmė '{d.Text}'.",
    DiagnosticCode.IncompleteValue => $"Lauko '{d.Field}' reikšmė dar neužbaigta.",
    DiagnosticCode.IncompleteKey => $"Neužbaigtas raktas '{d.Text}'.",
    DiagnosticCode.Ambiguous => $"Įvestis '{d.Text}' tinka keliems laukams.",
    DiagnosticCode.Duplicate => $"Laukas '{d.Field}' nurodytas daugiau nei kartą.",
    DiagnosticCode.Missing => $"Trūksta privalomo lauko '{d.Field}'.",
    _ => null,
};
