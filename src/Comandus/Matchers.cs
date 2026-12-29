using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Comandus;

internal static class Matchers
{
    // Longest rest that a regex isPrefix predicate is asked about.
    internal const int MAX_PREFIX_LENGTH = 256;

    // Every number with this many digits fits decimal without rounding.
    private const int MAX_EXACT_DIGITS = 28;

    // Time all regex fields together may take in one parse; also the limit of a single match.
    internal static readonly TimeSpan RegexTimeLimit = TimeSpan.FromSeconds(1);
    internal const string REGEX_TIMEOUT_ERROR = "matching took too long";

    private static bool IsDigit(char c) => c >= '0' && c <= '9';

    private static int CountDigits(string s, int start, int max = int.MaxValue)
    {
        var i = start;
        while (i < s.Length && i - start < max && IsDigit(s[i])) i++;
        return i - start;
    }

    public static ValueMatcher<string> Digits(int min, int max) => ctx =>
    {
        var n = CountDigits(ctx.Input, ctx.Start, max);
        if (n >= min) return ValueMatch<string>.Complete(n, ctx.Input.Substring(ctx.Start, n));
        if (ctx.Start + n >= ctx.Input.Length) return ValueMatch<string>.Incomplete(n);
        return ValueMatch<string>.Invalid(n, min == max ? $"expected {min} digits, got {n}" : $"expected at least {min} digits, got {n}");
    };

    public static ValueMatcher<long> Integer() => ctx =>
    {
        var n = CountDigits(ctx.Input, ctx.Start);
        if (n == 0) return ValueMatch<long>.Invalid(0, "expected a number");
        return long.TryParse(ctx.Input.Substring(ctx.Start, n), NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            ? ValueMatch<long>.Complete(n, value)
            : ValueMatch<long>.Invalid(n, "number is too large");
    };

    // Reads digits[(.|,)digits]. Returns consumed length, or -1 for "incomplete" (separator at the end of input).
    private static int ReadNumber(string s, int start, out string digits, out bool hasFraction)
    {
        var whole = CountDigits(s, start);
        hasFraction = false;
        digits = s.Substring(start, whole);
        if (whole == 0) return 0;
        var i = start + whole;
        if (i < s.Length && (s[i] == '.' || s[i] == ','))
        {
            var fraction = CountDigits(s, i + 1);
            if (fraction == 0) return i + 1 >= s.Length ? -1 : whole;
            hasFraction = true;
            digits = s.Substring(start, whole) + "." + s.Substring(i + 1, fraction);
            return whole + 1 + fraction;
        }
        return whole;
    }

    // decimal.TryParse rounds a number with a fraction that has more digits than decimal holds.
    internal static bool FitsDecimal(string digits) => digits.IndexOf('.') < 0 || digits.TrimStart('0').Length - 1 <= MAX_EXACT_DIGITS;

    private static bool TryReadDecimal(string digits, out decimal value)
    {
        value = 0;
        return FitsDecimal(digits) && decimal.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
    }

    public static ValueMatcher<decimal> Decimal() => ctx =>
    {
        var n = ReadNumber(ctx.Input, ctx.Start, out var digits, out _);
        if (n < 0) return ValueMatch<decimal>.Incomplete(ctx.Remaining);
        if (n == 0) return ValueMatch<decimal>.Invalid(0, "expected a number");
        return TryReadDecimal(digits, out var value)
            ? ValueMatch<decimal>.Complete(n, value)
            : ValueMatch<decimal>.Invalid(n, "number has too many digits");
    };

    public static ValueMatcher<Money> Money(string defaultCurrency, IReadOnlyDictionary<string, string> suffixes, int minorDigits)
    {
        var ordered = suffixes.OrderByDescending(s => s.Key.Length).ToArray();
        var divisor = (decimal)Math.Pow(10, minorDigits);
        return ctx =>
        {
            var s = ctx.Input;
            var n = ReadNumber(s, ctx.Start, out var digits, out var hasFraction);
            if (n < 0) return ValueMatch<Money>.Incomplete(ctx.Remaining);
            if (n == 0) return ValueMatch<Money>.Invalid(0, "expected an amount");
            // Also rejects "1,000" read as a thousands group: ',' is a decimal separator here.
            if (hasFraction && digits.Length - digits.IndexOf('.') - 1 > minorDigits)
                return ValueMatch<Money>.Invalid(n, minorDigits == 0 ? "amount has no fraction part" : $"amount has more than {minorDigits} fraction digits");
            if (!TryReadDecimal(digits, out var amount))
                return ValueMatch<Money>.Invalid(n, "amount is too large");
            if (!hasFraction) amount /= divisor;

            var at = ctx.Start + n;
            foreach (var suffix in ordered)
            {
                if (at + suffix.Key.Length <= s.Length && string.Compare(s, at, suffix.Key, 0, suffix.Key.Length, StringComparison.OrdinalIgnoreCase) == 0)
                    return ValueMatch<Money>.Complete(n + suffix.Key.Length, new Money(amount, suffix.Value));
            }
            var restLength = s.Length - at;
            if (restLength > 0 && ordered.Any(x => x.Key.Length > restLength && string.Compare(s, at, x.Key, 0, restLength, StringComparison.OrdinalIgnoreCase) == 0))
                return ValueMatch<Money>.Incomplete(ctx.Remaining);
            return ValueMatch<Money>.Complete(n, new Money(amount, defaultCurrency));
        };
    }

    public static ValueMatcher<string> Text() => ctx =>
    {
        var text = ctx.ReadText(out var length);
        return length > 0 ? ValueMatch<string>.Complete(length, text) : ValueMatch<string>.Invalid(0, "expected text");
    };

    public static ValueMatcher<T> Regex<T>(string pattern, System.Text.RegularExpressions.RegexOptions options, Func<string, bool>? isPrefix, Func<System.Text.RegularExpressions.Match, T> convert)
    {
        if (string.IsNullOrEmpty(pattern)) throw new ArgumentException("Pattern must not be empty.", nameof(pattern));
        var regex = new System.Text.RegularExpressions.Regex(@"\G(?:" + pattern + ")", options | System.Text.RegularExpressions.RegexOptions.CultureInvariant, RegexTimeLimit);
        return ctx =>
        {
            var m = regex.Match(ctx.Input, ctx.Start);
            if (m.Success && m.Length > 0) return ValueMatch<T>.Complete(m.Length, convert(m));
            if (isPrefix == null) return ValueMatch<T>.Invalid(0, "does not match the expected format");
            // Only a short rest can be a value still being typed; a long one would cost a copy of the rest at every position.
            var rest = ctx.ShortRest(MAX_PREFIX_LENGTH);
            if (rest is { Length: > 0 } && isPrefix(rest)) return ValueMatch<T>.Incomplete(rest.Length);
            return ValueMatch<T>.Invalid(0, "does not match the expected format");
        };
    }

    public static ValueMatcher<T> Lookup<T>(Dictionary<string, T> codes)
    {
        var ordered = codes.OrderByDescending(c => c.Key.Length).ToArray();
        return ctx =>
        {
            var s = ctx.Input;
            // Only a rest shorter than the longest code can still grow into one.
            var rest = ctx.ShortRest(ordered[0].Key.Length);
            // "VC" at the end with codes V and VCA: the operator is still typing VCA.
            var growing = rest is { Length: > 0 } && ordered.Any(c => c.Key.Length > rest.Length && c.Key.StartsWith(rest, StringComparison.OrdinalIgnoreCase));
            foreach (var code in ordered)
            {
                if (ctx.Start + code.Key.Length <= s.Length && string.Compare(s, ctx.Start, code.Key, 0, code.Key.Length, StringComparison.OrdinalIgnoreCase) == 0)
                    return growing && code.Key.Length < rest!.Length ? ValueMatch<T>.Incomplete(rest.Length) : ValueMatch<T>.Complete(code.Key.Length, code.Value);
            }
            if (growing) return ValueMatch<T>.Incomplete(rest!.Length);
            return ValueMatch<T>.Invalid(0, "unknown code; expected one of " + string.Join(", ", codes.Keys));
        };
    }
}
