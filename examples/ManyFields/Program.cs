using System.Globalization;
using Comandus;

var builder = SchemaSet.Create();
var s = builder.Schema("invoice");
var number = s.Key("INV").Integer().Named("Number").Required();
var currency = s.Key("CUR").Lookup(("EUR", "EUR"), ("USD", "USD")).Named("Currency").Required().Default("EUR");
var lines = s.Key("L").Regex("([0-9]+)x([0-9]+(?:[.,][0-9]+)?)", m => new InvoiceLine(
    int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
    decimal.Parse(m.Groups[2].Value.Replace(',', '.'), CultureInfo.InvariantCulture))).Named("Line").Many();
var emails = s.Key("REP").Text().Named("Email").Many();
var schemas = builder.Build();

string[] inputs = args.Length > 0
    ? [string.Join(' ', args)]
    : [
        "INV1001 L2x10.50 L1x99 REPbuh@example.lt#REPboss@example.lt",
        "INV1002 CURUSD L3x4,20",
        "L1x5 REPa@example.lt",     // Number is required and has no default
        "INV1003 INV1004 CURUSD CUREUR L1x1", // Single fields given twice
    ];

foreach (var input in inputs)
{
    var result = schemas.Parse(input);
    Console.WriteLine($"> {input}");
    Console.WriteLine($"  {result.State}: invoice {result.Get(number)}, currency {result.Get(currency)}{(result.Has(currency) ? "" : " (default)")}");

    var all = result.GetAll(lines);
    foreach (var line in all) Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  line: {line.Quantity} x {line.Price:0.00} = {line.Total:0.00}"));
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  total: {all.Sum(l => l.Total):0.00} {result.Get(currency)}, {all.Count} line(s)"));
    result.Apply(emails, e => Console.WriteLine($"  send to: {e}"));

    foreach (var d in result.Diagnostics) Console.WriteLine($"  {d}");
    Console.WriteLine();
}

sealed record InvoiceLine(int Quantity, decimal Price)
{
    public decimal Total => Quantity * Price;
}
