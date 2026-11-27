using System.Globalization;
using Comandus;

/// <summary>Date grammar shared by the examples: <c>yyyyMMdd</c> (absolute) or <c>+days</c> (from today).</summary>
public static class Dates
{
    private const int DATE_LENGTH = 8;
    private const int MAX_DAYS_LENGTH = 4;

    /// <summary>Reads <c>20261231</c> or <c>+30</c>; a relative date counts from <paramref name="today"/>.</summary>
    public static ValueMatcher<DateOnly> DateOrDays(DateOnly today) => ctx =>
    {
        var rest = ctx.Rest;
        if (rest.StartsWith('+'))
        {
            var days = rest.Skip(1).TakeWhile(char.IsAsciiDigit).Count();
            if (days == 0) return rest.Length == 1 ? ValueMatch<DateOnly>.Incomplete(1) : ValueMatch<DateOnly>.Invalid(1, "expected days after '+'");
            if (days > MAX_DAYS_LENGTH) return ValueMatch<DateOnly>.Invalid(1 + days, "too many days");
            return ValueMatch<DateOnly>.Complete(1 + days, today.AddDays(int.Parse(rest.AsSpan(1, days), NumberStyles.None, CultureInfo.InvariantCulture)));
        }

        var n = rest.TakeWhile(char.IsAsciiDigit).Take(DATE_LENGTH).Count();
        if (n < DATE_LENGTH)
            // Running out of input mid-date means "still typing", anything else is a wrong date.
            return n == rest.Length ? ValueMatch<DateOnly>.Incomplete(n) : ValueMatch<DateOnly>.Invalid(n, "expected yyyyMMdd or +days");
        return DateOnly.TryParseExact(rest.AsSpan(0, DATE_LENGTH), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? ValueMatch<DateOnly>.Complete(DATE_LENGTH, date)
            : ValueMatch<DateOnly>.Invalid(DATE_LENGTH, "no such date");
    };
}
