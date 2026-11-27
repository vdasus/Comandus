using System;
using System.Globalization;

namespace Comandus;

/// <summary>State of a token, a diagnostic or a whole parse result. Ordered by severity.</summary>
public enum ParseState
{
    /// <summary>Recognized and valid.</summary>
    Complete = 0,

    /// <summary>Valid so far; the operator is still typing.</summary>
    Incomplete = 1,

    /// <summary>Wrong: more typing cannot fix it.</summary>
    Invalid = 2,
}

/// <summary>A range of characters in the input.</summary>
public readonly struct TextSpan : IEquatable<TextSpan>
{
    public TextSpan(int start, int length)
    {
        if (start < 0) throw new ArgumentOutOfRangeException(nameof(start));
        if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
        Start = start;
        Length = length;
    }

    public int Start { get; }
    public int Length { get; }
    public int End => Start + Length;

    public static TextSpan FromBounds(int start, int end) => new(start, end - start);

    public bool Equals(TextSpan other) => Start == other.Start && Length == other.Length;
    public override bool Equals(object? obj) => obj is TextSpan other && Equals(other);
    public override int GetHashCode() => (Start * 397) ^ Length;
    public static bool operator ==(TextSpan left, TextSpan right) => left.Equals(right);
    public static bool operator !=(TextSpan left, TextSpan right) => !left.Equals(right);
    public override string ToString() => $"[{Start}..{End})";
}

/// <summary>An amount of money in a currency.</summary>
public readonly struct Money : IEquatable<Money>
{
    public Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency ?? throw new ArgumentNullException(nameof(currency));
    }

    public decimal Amount { get; }
    public string Currency { get; }

    public bool Equals(Money other) => Amount == other.Amount && string.Equals(Currency, other.Currency, StringComparison.Ordinal);
    public override bool Equals(object? obj) => obj is Money other && Equals(other);
    public override int GetHashCode() => (Amount.GetHashCode() * 397) ^ (Currency?.GetHashCode() ?? 0);
    public static bool operator ==(Money left, Money right) => left.Equals(right);
    public static bool operator !=(Money left, Money right) => !left.Equals(right);
    public override string ToString() => $"{Amount.ToString("0.00##########", CultureInfo.InvariantCulture)} {Currency}";
}

/// <summary>Maps a bindable property to a field by the field's name or key.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ComandusAttribute : Attribute
{
    public ComandusAttribute(string field) => Field = field ?? throw new ArgumentNullException(nameof(field));

    /// <summary>Field name or key, case-insensitive.</summary>
    public string Field { get; }
}
