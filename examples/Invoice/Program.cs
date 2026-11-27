using System.Globalization;
using Comandus;

var today = DateOnly.FromDateTime(DateTime.Today);

var builder = SchemaSet.Create();
var s = builder.Schema("invoice");
var client = s.Key("C").Digits(4, 8).Named("Client").Required();
var lines = s.Key("L").Money().Named("Line").Many().Required();
var vatRate = s.Key("VAT").Lookup(("21", 0.21m), ("9", 0.09m), ("5", 0.05m), ("0", 0m)).Named("VatRate").Default(0.21m);
var due = s.Key("D").Custom(Dates.DateOrDays(today)).Named("DueDate").Default(today.AddDays(14));
var schemas = builder.Build();

string[] inputs = args.Length > 0
    ? [string.Join(' ', args)]
    : [
        "C10234L120.00L35.50VAT21D20261231",
        "C10234 L12000 L3550 L990 VAT9 D+30", // amounts in cents; due in 30 days
        "C55501L49.99",                       // default VAT and due date
        "C10234L120.00VAT7D20261331",         // unknown VAT rate, no such date
        "C10234L120.00D2026",                 // still typing the date
        "C10234VAT21",                        // no lines
    ];

foreach (var input in inputs)
{
    var result = schemas.Parse(input);
    Console.WriteLine($"{input}  ->  {result.State}");

    if (result.IsComplete)
    {
        var net = result.GetAll(lines).Sum(l => l.Amount);
        var vat = Math.Round(net * result.Get(vatRate), 2, MidpointRounding.AwayFromZero);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  client {result.Get(client)}, {result.GetAll(lines).Count} line(s), due {result.Get(due):yyyy-MM-dd}"));
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  net {net:0.00} + VAT {result.Get(vatRate) * 100:0}% {vat:0.00} = {net + vat:0.00} EUR"));
    }

    foreach (var d in result.Diagnostics)
        Console.WriteLine($"  {d.Span} {d.Code}: {d.Message}");
    Console.WriteLine();
}
