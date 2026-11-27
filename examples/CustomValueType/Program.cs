using System.Globalization;
using Comandus;

var builder = SchemaSet.Create();
var s = builder.Schema("export");
var due = s.Key("D").Custom(Dates.DateOrDays(DateOnly.FromDateTime(DateTime.Today))).Named("Due"); // D20261231 or D+30
var sinks = s.Key("SN").Custom(ReadSink).Named("Sink").Many();
var at = s.Key("T").Regex(@"([01][0-9]|2[0-3]):?([0-5][0-9])", m => new TimeOnly(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture))).Named("At");
var schemas = builder.Build();

string[] inputs = args.Length > 0
    ? [string.Join(' ', args)]
    : [
        @"D20261231 SNEXc:\temp\out#SNCSV/srv/share/a##b.csv#T0730",
        "D+30 T23:15",
        "D2026",          // incomplete: still typing the date
        "D20261340",      // invalid: month 13
        "SNXL#D+1",       // invalid kind; parsing recovers at the separator
        "SNCS",           // incomplete: kind code not finished
        "T2460",          // invalid: Regex fields are Complete or Invalid
    ];

foreach (var input in inputs)
{
    var result = schemas.Parse(input);
    Console.WriteLine($"> {input}");
    Console.WriteLine($"  {result.State}");
    if (result.TryGet(due, out var d)) Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  due:  {d:yyyy-MM-dd}"));
    foreach (var sink in result.GetAll(sinks)) Console.WriteLine($"  sink: {sink}");
    if (result.TryGet(at, out var t)) Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  at:   {t:HH:mm}"));
    foreach (var diagnostic in result.Diagnostics) Console.WriteLine($"  {diagnostic}");
    Console.WriteLine();
}

// Kind code then a path up to the separator: SNEXc:\temp, SNCSV/srv/out.
static ValueMatch<SinkTarget> ReadSink(ValueContext ctx)
{
    var rest = ctx.Rest;
    var kind = SinkTarget.Kinds.FirstOrDefault(k => rest.StartsWith(k.Key, StringComparison.OrdinalIgnoreCase));
    if (kind.Key == null)
    {
        var typing = rest.Length > 0 && SinkTarget.Kinds.Keys.Any(k => k.Length > rest.Length && k.StartsWith(rest, StringComparison.OrdinalIgnoreCase));
        return typing ? ValueMatch<SinkTarget>.Incomplete(rest.Length) : ValueMatch<SinkTarget>.Invalid(0, "expected " + string.Join(", ", SinkTarget.Kinds.Keys));
    }

    // ReadText always starts at ctx.Start, so it reads the kind code too; drop it from the result.
    var text = ctx.ReadText(out var length);
    var path = text[kind.Key.Length..];
    if (path.Length == 0)
        return length == ctx.Remaining ? ValueMatch<SinkTarget>.Incomplete(length) : ValueMatch<SinkTarget>.Invalid(length, "expected a path");
    return ValueMatch<SinkTarget>.Complete(length, new SinkTarget(kind.Value, path));
}

enum SinkKind { Excel, Csv }

sealed record SinkTarget(SinkKind Kind, string Path)
{
    public static readonly Dictionary<string, SinkKind> Kinds = new() { ["CSV"] = SinkKind.Csv, ["EX"] = SinkKind.Excel };
}
