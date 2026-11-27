using Comandus;

var builder = SchemaSet.Create();
var s = builder.Schema("export");
var http = s.Key("HTTP").Text().Named("HttpUrl");
// The body is followed directly by the next command (BD=id1SNEXC...), so it ends at the next key, not only at '#'.
// Fragile: a body that contains a key text (e.g. "REP") is cut there; see Field.EndsAtNextKey.
var body = s.Key("BD=").Text().EndsAtNextKey().Named("Body");
var excel = s.Key("SNEXC").Text().Named("ExcelFolder").Many();
var reportTo = s.Key("REP").Text().Named("ReportTo").Many();
var schemas = builder.Build();

string[] inputs = args.Length > 0
    ? [string.Join(' ', args)]
    : [
        @"HTTPhttps://api.example.com#BD=id1SNEXCc:\temp#REPuser@example.lt",
        @"SNEXCc:\temp#SNEXCd:\backup\daily#REPuser@example.lt#REPops@example.lt",
        @"HTTPhttps://api.example.com/v2#BD=a##b",  // '##' is a literal '#'
        @"HTTPhttps://a.example.com#HTTPhttps://b.example.com", // HTTP is single: a repeat is an error
        @"SNEXCc:\temp#RE",                        // still typing a key
    ];

foreach (var input in inputs)
{
    var result = schemas.Parse(input);
    Console.WriteLine($"{input}  ->  {result.State}");

    if (result.IsComplete)
    {
        foreach (var job in ToJobs(result)) Console.WriteLine($"  {job}");
    }

    foreach (var d in result.Diagnostics)
        Console.WriteLine($"  {d.Span} {d.Code}: {d.Message}");
    Console.WriteLine();
}

IEnumerable<ExportJob> ToJobs(ParseResult result)
{
    if (result.Has(http)) yield return new HttpJob(result.Get(http), result.TryGet(body, out var b) ? b : null);
    foreach (var folder in result.GetAll(excel)) yield return new ExcelJob(folder);
    if (result.Has(reportTo)) yield return new ReportJob(result.GetAll(reportTo));
}

internal abstract record ExportJob;
internal sealed record HttpJob(string Url, string? Body) : ExportJob;
internal sealed record ExcelJob(string Folder) : ExportJob;
internal sealed record ReportJob(IReadOnlyList<string> Recipients) : ExportJob
{
    public override string ToString() => $"ReportJob {{ Recipients = {string.Join(", ", Recipients)} }}";
}
