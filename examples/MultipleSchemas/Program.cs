using Comandus;

// One input box for three forms. The first key of each schema selects it: AK, INV or HTTP.
var schemas = SchemaSet.Create()
    .Schema("policy", s =>
    {
        s.Key("AK").Custom(Lithuania.PersonalCode).Named("PersonalCode").Required();
        s.Key("NR").Regex(Lithuania.PLATE_PATTERN).Named("Plate").Required();
    })
    .Schema("invoice", s =>
    {
        s.Key("INV").Digits().Named("Number");
        s.Key("L").Money().Named("Line").Many().Required();
    })
    .Schema("sink", s =>
    {
        s.Key("HTTP").Text().Named("Url").Required();
        s.Key("REP").Text().Named("ReportTo").Many();
    })
    .Build();

foreach (var warning in schemas.Warnings) Console.WriteLine($"warning: {warning}");

if (args.Length > 0)
{
    Show(schemas.Parse(string.Join(' ', args)));
    return;
}

Show(schemas.Parse("AK37106207008NRGGG123"));
Show(schemas.Parse("INV1001L120.00L35.50"));
Show(schemas.Parse("HTTPhttps://api.example.com#REPuser@example.lt"));
Show(schemas.Parse("L120.00L35.50", "invoice")); // no selector key: pick the schema explicitly
Show(schemas.Parse("AK37106207008"));             // schema known, plate still to type
Show(schemas.Parse("NRGGG123AK37106207008"));     // only the first key of a schema selects it
Show(schemas.Parse(""));                          // nothing typed: which keys start a schema

static void Show(ParseResult result)
{
    Console.WriteLine($"'{result.Input}'  ->  schema {result.Schema?.Name ?? "(none)"}, {result.State}");
    foreach (var c in result.Commands) Console.WriteLine($"  {c}");
    foreach (var d in result.Diagnostics) Console.WriteLine($"  {d.Span} {d.Code}: {d.Message}");
    if (!result.IsComplete)
        Console.WriteLine($"  can type: {string.Join(", ", result.AvailableFields.Select(f => f.DisplayName))}");
    Console.WriteLine();
}
