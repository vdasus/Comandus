using Comandus;

var currencies = new Dictionary<string, string> { ["E"] = "EUR", ["U"] = "USD" };

var builder = SchemaSet.Create();
var s = builder.Schema("policy");
var type = s.Key("TP").Lookup(
        ("CA", PolicyType.CivilLiability),
        ("VCA", PolicyType.VehicleCivilLiability),
        ("KS", PolicyType.Casco))
    .Named("PolicyType").Required();
var amount = s.Key("SUM").Money("EUR", currencies).Named("Amount").Required();
// Keyless fields: recognized by their shape, so the operator types no key at all.
var personalCode = s.Pattern("PersonalCode").Custom(Lithuania.PersonalCode).Required();
var risks = s.Pattern("Risk").Regex("R[0-9]+").Many();
var plate = s.Pattern("Plate").Regex(Lithuania.PLATE_PATTERN, isPrefix: Lithuania.IsPlatePrefix).Required();
var schemas = builder.Build();

string[] inputs = args.Length > 0
    ? [string.Join(' ', args)]
    : [
        "TPVCA37106207008SUM10000E#R1GGG123",    // digits only: minor units, 100.00 EUR
        "TPCA 49001011238 SUM100.50 R1 R7 ABC777", // with '.': major units; no suffix: default currency
        "TPKS38503150046SUM250,5U#ZZZ999",       // ',' works too; U = USD; no risk
        "TPXX37106207008SUM10000E#R1GGG123",     // unknown policy type
        "TPVCA37106207008SUM100.",               // still typing the amount
    ];

foreach (var input in inputs)
{
    var result = schemas.Parse(input);
    Console.WriteLine($"{input}  ->  {result.State}");
    if (result.Has(type)) Console.WriteLine($"  type:   {result.Get(type)}");
    if (result.Has(personalCode)) Console.WriteLine($"  person: {result.Get(personalCode)}");
    if (result.Has(amount)) Console.WriteLine($"  amount: {result.Get(amount)}");
    if (result.Has(risks)) Console.WriteLine($"  risks:  {string.Join(", ", result.GetAll(risks))}");
    if (result.Has(plate)) Console.WriteLine($"  plate:  {result.Get(plate)}");
    foreach (var d in result.Diagnostics)
        Console.WriteLine($"  {d.Span} {d.Code}: {d.Message}");
    Console.WriteLine();
}

internal enum PolicyType { CivilLiability, VehicleCivilLiability, Casco }
