using System.Text.RegularExpressions;
using Comandus;

var builder = SchemaSet.Create();
var s = builder.Schema("policy");
var personalCode = s.Key("AK").Digits(11).Named("PersonalCode").Required();
var plate = s.Key("NR").Regex("[A-Z]{3}[0-9]{3}", RegexOptions.IgnoreCase).Named("Plate");
// The lookup yields a plain code; Bind converts it to the PolicyKind enum by name.
var kind = s.Key("TP").Lookup(("VCA", "CivilLiability"), ("KAS", "Casco")).Named("Kind").Default("CivilLiability");
var emails = s.Key("REP").Text().Named("Emails").Many();
var schemas = builder.Build();

string[] inputs = args.Length > 0
    ? [string.Join(' ', args)]
    : ["AK37106207008NRGGG123", "TPKAS AK37106207008 NR abc987 REPa@example.lt#REPb@example.lt", "AK3710620700 NRGG"];

foreach (var input in inputs)
{
    var result = schemas.Parse(input);
    Console.WriteLine($"> {input}");
    Console.WriteLine($"  state: {result.State}");

    // 1. Typed handles: no strings, no casts.
    Console.WriteLine($"  Get:      code={result.Get(personalCode)} kind={result.Get(kind)}");
    Console.WriteLine(result.TryGet(plate, out var p) ? $"  TryGet:   plate={p}" : "  TryGet:   no plate");
    Console.WriteLine($"  GetAll:   emails=[{string.Join(", ", result.GetAll(emails))}]");
    Console.WriteLine($"  indexer:  result[\"AK\"]={result["AK"] ?? "null"}result[\"plate\"]={result["plate"] ?? "null"}");

    // 2. Reflection binding: name convention, [Comandus] override, type conversion.
    var policy = result.Bind<Policy>();
    Console.WriteLine($"  Bind<T>:  {policy}");

    // 3. Callbacks into something that is not a POCO.
    var form = new Dictionary<string, string>();
    var plateBox = new TextBox("txtPlate");
    result.Apply(personalCode, v => form["holder"] = v)
          .Apply(emails, v => form["cc"] = form.TryGetValue("cc", out var cc) ? $"{cc}; {v}" : v)
          .Apply(plate, v => plateBox.Text = v.ToUpperInvariant());
    Console.WriteLine($"  Apply:    form={{{string.Join(", ", form.Select(kv => $"{kv.Key}={kv.Value}"))}}} {plateBox}");

    foreach (var d in result.Diagnostics)
        Console.WriteLine($"  {d}");
    Console.WriteLine();
}

enum PolicyKind { CivilLiability, Casco }

sealed class Policy
{
    [Comandus("AK")] public long HolderCode { get; set; }   // digits string to long
    public string? Plate { get; set; }                       // by field name
    public PolicyKind Kind { get; set; }                     // lookup code to enum
    public List<string> Emails { get; set; } = [];           // Many field to a list

    public override string ToString() => $"HolderCode={HolderCode} Plate={Plate ?? "null"} Kind={Kind} Emails={Emails.Count}";
}

// Stands in for a UI control that a reflection binder cannot fill by name.
sealed class TextBox(string id)
{
    public string Text { get; set; } = "";
    public override string ToString() => $"{id}.Text='{Text}'";
}
