using Comandus;

// One schema: AK = personal code (checked), NR = car plate.
var builder = SchemaSet.Create();
var schema = builder.Schema("ca-policy");
var personalCode = schema.Key("AK").Custom(Lithuania.PersonalCode).Named("PersonalCode").Required();
var plate = schema.Key("NR").Regex(Lithuania.PLATE_PATTERN, isPrefix: Lithuania.IsPlatePrefix).Named("Plate").Required();
var schemas = builder.Build();

string[] inputs = args.Length > 0
    ? [string.Join(' ', args)]
    : [
        "AK37106207008NRGGG123",
        "ak 49001011238 nr ABC777",  // keys are case-insensitive, spaces are allowed
        "AK37106207005NRGGG123",     // checksum does not match
        "AK3710620",                 // still typing the personal code
        "AK37106207008NRGG",         // still typing the plate
        "NRGGG123",                  // personal code missing
    ];

foreach (var input in inputs)
{
    var result = schemas.Parse(input);
    Console.WriteLine($"{input}  ->  {result.State}");

    if (result.IsComplete)
    {
        var form = new PolicyForm { PersonalCode = result.Get(personalCode), Plate = result.Get(plate) };
        Console.WriteLine($"  {form}");
    }

    foreach (var d in result.Diagnostics)
        Console.WriteLine($"  {d.Span} {d.Code}: {d.Message}");
    Console.WriteLine();
}

internal sealed record PolicyForm
{
    public string PersonalCode { get; init; } = "";
    public string Plate { get; init; } = "";
}
