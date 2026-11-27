using System.Globalization;
using Comandus;

var today = DateOnly.FromDateTime(DateTime.Today);

var builder = SchemaSet.Create();
var s = builder.Schema("invoice");
var client = s.Key("C").Digits(4, 8).Named("Client").Required();
var lines = s.Key("L").Money().Named("Line").Many().Required();
var vatRate = s.Key("VAT").Lookup(("21", 0.21m), ("9", 0.09m), ("5", 0.05m), ("0", 0m)).Named("VatRate").Default(0.21m);
var due = s.Key("D").Custom(DueDate.Matcher(today)).Named("DueDate").Default(today.AddDays(14));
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
        Console.WriteLine($"  client {result.Get(client)}, {result.GetAll(lines).Count} line(s), due {result.Get(due):yyyy-MM-dd}");
        Console.WriteLine($"  net {net:0.00} + VAT {result.Get(vatRate) * 100:0}% {vat:0.00} = {net + vat:0.00} EUR");
    }

    foreach (var d in result.Diagnostics)
        Console.WriteLine($"  {d.Span} {d.Code}: {d.Message}");
    Console.WriteLine();
}

/// <summary>Due date as <c>yyyyMMdd</c> or as days from today, <c>+30</c>.</summary>
internal static class DueDate
{
    private const int DATE_LENGTH = 8;
    private const int MAX_DAYS_LENGTH = 3;

    public static ValueMatcher<DateOnly> Matcher(DateOnly today) => context =>
    {
        var relative = context.Input[context.Start] == '+';
        var start = context.Start + (relative ? 1 : 0);
        var max = relative ? MAX_DAYS_LENGTH : DATE_LENGTH;
        var n = 0;
        while (n < max && start + n < context.Input.Length && char.IsAsciiDigit(context.Input[start + n])) n++;
        var consumed = start - context.Start + n;

        if (relative && n > 0) return ValueMatch<DateOnly>.Complete(consumed, today.AddDays(int.Parse(context.Input.AsSpan(start, n))));
        if (n == max)
        {
            return DateOnly.TryParseExact(context.Input.AsSpan(start, n), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                ? ValueMatch<DateOnly>.Complete(consumed, date)
                : ValueMatch<DateOnly>.Invalid(consumed, "no such date");
        }
        // Too few characters: fine while the operator is still typing at the end of the input.
        return consumed == context.Remaining
            ? ValueMatch<DateOnly>.Incomplete(consumed)
            : ValueMatch<DateOnly>.Invalid(consumed, "expected yyyyMMdd or +days");
    };
}
