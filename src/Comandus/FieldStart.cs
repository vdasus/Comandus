using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Comandus;

/// <summary>Chooses the value type of a new field: <c>schema.Key("AK").Digits(11)</c>.</summary>
public readonly struct FieldStart
{
    private readonly SchemaBuilder _builder;
    private readonly string? _key;
    private readonly string _name;

    internal FieldStart(SchemaBuilder builder, string? key, string name)
    {
        _builder = builder;
        _key = key;
        _name = name;
    }

    /// <summary>Any number (at least one) of ASCII digits, as a string (leading zeros kept).</summary>
    public Field<string> Digits() => Add(Matchers.Digits(1, int.MaxValue));

    /// <summary>Exactly <paramref name="length"/> ASCII digits, as a string.</summary>
    public Field<string> Digits(int length)
    {
        if (length <= 0) throw new ArgumentOutOfRangeException(nameof(length));
        return Add(Matchers.Digits(length, length));
    }

    /// <summary>From <paramref name="min"/> to <paramref name="max"/> ASCII digits, as a string.</summary>
    public Field<string> Digits(int min, int max)
    {
        if (min <= 0) throw new ArgumentOutOfRangeException(nameof(min));
        if (max < min) throw new ArgumentOutOfRangeException(nameof(max));
        return Add(Matchers.Digits(min, max));
    }

    /// <summary>A non-negative whole number.</summary>
    public Field<long> Integer() => Add(Matchers.Integer());

    /// <summary>A non-negative number; <c>.</c> or <c>,</c> as the decimal separator.</summary>
    public Field<decimal> Decimal() => Add(Matchers.Decimal());

    /// <summary>
    /// Money. Digits only are minor units (<c>10000</c> = 100.00); with <c>.</c> or <c>,</c> they are major units (<c>100.50</c>).
    /// An optional currency suffix follows (<c>10000E</c>); without one the default currency applies.
    /// </summary>
    /// <param name="defaultCurrency">Currency when no suffix is typed.</param>
    /// <param name="suffixes">Suffix to currency code, case-insensitive, e.g. <c>E</c> to <c>EUR</c>.</param>
    /// <param name="minorDigits">Digits of the minor unit (2 for cents).</param>
    public Field<Money> Money(string defaultCurrency = "EUR", IReadOnlyDictionary<string, string>? suffixes = null, int minorDigits = 2)
    {
        if (string.IsNullOrWhiteSpace(defaultCurrency)) throw new ArgumentException("Default currency must not be empty.", nameof(defaultCurrency));
        if (minorDigits < 0 || minorDigits > 8) throw new ArgumentOutOfRangeException(nameof(minorDigits));
        if (suffixes != null && suffixes.Any(s => string.IsNullOrEmpty(s.Key) || string.IsNullOrWhiteSpace(s.Value)))
            throw new ArgumentException("Currency suffixes and their currency codes must not be empty.", nameof(suffixes));
        return Add(Matchers.Money(defaultCurrency, suffixes ?? new Dictionary<string, string>(), minorDigits));
    }

    /// <summary>Free text up to the separator or the end of the input. <c>##</c> is a literal <c>#</c>.</summary>
    public Field<string> Text() => Add(Matchers.Text(), isText: true);

    /// <summary>Text matching <paramref name="pattern"/> at the current position.</summary>
    /// <param name="isPrefix">Optional: true when the rest of the input could still grow into a match (gives <see cref="ParseState.Incomplete"/>). Called only for a rest shorter than 256 characters, trailing whitespace excluded.</param>
    /// <remarks>All regex fields together get about one second per parse; after that their values are invalid. <c>RegexOptions.NonBacktracking</c> is not supported.</remarks>
    public Field<string> Regex(string pattern, RegexOptions options = RegexOptions.None, Func<string, bool>? isPrefix = null)
        => Add(Matchers.Regex(pattern, options, isPrefix, m => m.Value), isRegex: true);

    /// <summary>Text matching <paramref name="pattern"/>, converted from the match.</summary>
    /// <remarks>All regex fields together get about one second per parse; after that their values are invalid. <c>RegexOptions.NonBacktracking</c> is not supported.</remarks>
    public Field<T> Regex<T>(string pattern, Func<Match, T> convert, RegexOptions options = RegexOptions.None, Func<string, bool>? isPrefix = null)
        => Add(Matchers.Regex(pattern, options, isPrefix, convert ?? throw new ArgumentNullException(nameof(convert))), isRegex: true);

    /// <summary>One of the codes, longest match, case-insensitive; the value is the code's value.</summary>
    public Field<T> Lookup<T>(IEnumerable<KeyValuePair<string, T>> codes)
    {
        if (codes == null) throw new ArgumentNullException(nameof(codes));
        var map = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in codes)
        {
            if (string.IsNullOrEmpty(pair.Key)) throw new ArgumentException("Lookup codes must not be empty.", nameof(codes));
            if (map.ContainsKey(pair.Key)) throw new ArgumentException($"Duplicate lookup code '{pair.Key}'.", nameof(codes));
            map.Add(pair.Key, pair.Value);
        }
        if (map.Count == 0) throw new ArgumentException("At least one lookup code is needed.", nameof(codes));
        return Add(Matchers.Lookup(map));
    }

    /// <summary>One of the codes, longest match, case-insensitive.</summary>
    public Field<T> Lookup<T>(params (string Code, T Value)[] codes)
        => Lookup(codes.Select(c => new KeyValuePair<string, T>(c.Code, c.Value)));

    /// <summary>A member of <typeparamref name="TEnum"/> typed by its name, case-insensitive.</summary>
    public Field<TEnum> Enum<TEnum>() where TEnum : struct, Enum
        => Lookup(System.Enum.GetNames(typeof(TEnum)).Select(n => new KeyValuePair<string, TEnum>(n, (TEnum)System.Enum.Parse(typeof(TEnum), n))));

    /// <summary>A value read by your own matcher.</summary>
    public Field<T> Custom<T>(ValueMatcher<T> matcher)
        => Add(matcher ?? throw new ArgumentNullException(nameof(matcher)));

    private Field<T> Add<T>(ValueMatcher<T> matcher, bool isText = false, bool isRegex = false)
    {
        if (_builder == null) throw new InvalidOperationException("Create fields through SchemaBuilder.Key or SchemaBuilder.Pattern.");
        var field = new Field<T>(_builder.Schema, _key, _name, matcher, isText, isRegex);
        _builder.Add(field);
        return field;
    }
}
