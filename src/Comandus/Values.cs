using System;
using System.Text;

namespace Comandus;

/// <summary>Reads one value from the input at <see cref="ValueContext.Start"/>.</summary>
public delegate ValueMatch<T> ValueMatcher<T>(ValueContext context);

/// <summary>Outcome of reading one value.</summary>
public readonly struct ValueMatch<T>
{
    private ValueMatch(ParseState state, int length, T value, string? error)
    {
        if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
        State = state;
        Length = length;
        Value = value;
        Error = error;
    }

    public ParseState State { get; }

    /// <summary>Characters consumed from <see cref="ValueContext.Start"/>.</summary>
    public int Length { get; }

    /// <summary>The value; meaningful only when <see cref="State"/> is <see cref="ParseState.Complete"/>.</summary>
    public T Value { get; }

    public string? Error { get; }

    public static ValueMatch<T> Complete(int length, T value)
    {
        if (length <= 0) throw new ArgumentOutOfRangeException(nameof(length), "A complete value consumes at least one character.");
        return new(ParseState.Complete, length, value, null);
    }

    /// <summary>A valid beginning that reaches the end of the input.</summary>
    public static ValueMatch<T> Incomplete(int length) => new(ParseState.Incomplete, length, default!, null);

    public static ValueMatch<T> Invalid(int length, string? error = null) => new(ParseState.Invalid, length, default!, error);
}

/// <summary>What a value matcher sees: the input, the start position and the schema rules.</summary>
public sealed class ValueContext
{
    private readonly Func<int, bool> _isKeyAt;
    private readonly int _trimmedLength;

    internal ValueContext(string input, int start, int trimmedLength, char separator, bool untilNextKey, Func<int, bool> isKeyAt)
    {
        Input = input;
        _trimmedLength = trimmedLength;
        Start = start;
        Separator = separator;
        UntilNextKey = untilNextKey;
        _isKeyAt = isKeyAt;
    }

    public string Input { get; }
    public int Start { get; }
    public char Separator { get; }

    /// <summary>True when the field's text also ends where the next known key starts.</summary>
    public bool UntilNextKey { get; }

    /// <summary>Characters from <see cref="Start"/> to the end of the input.</summary>
    public int Remaining => Input.Length - Start;

    /// <summary>The rest of the input from <see cref="Start"/>.</summary>
    public string Rest => Input.Substring(Start);

    // The rest without trailing whitespace when shorter than maxLength, else null: a check for a short unfinished
    // value (a code still being typed) then costs no copy of a long rest at every position.
    internal string? ShortRest(int maxLength)
    {
        var length = Math.Max(0, _trimmedLength - Start);
        return length < maxLength ? Input.Substring(Start, length) : null;
    }

    /// <summary>True when a key of the current schema starts at <paramref name="position"/>.</summary>
    public bool IsKeyAt(int position) => _isKeyAt(position);

    /// <summary>
    /// Reads text up to the separator or the end of the input (and, with <see cref="UntilNextKey"/>, up to the next key).
    /// A doubled separator is a literal one. Trailing whitespace is dropped.
    /// </summary>
    /// <param name="length">Characters consumed from <see cref="Start"/>, trailing whitespace excluded.</param>
    public string ReadText(out int length) => ReadText(Start, out length);

    /// <summary>Like <see cref="ReadText(out int)"/>, starting at <paramref name="from"/> (e.g. after a code the matcher already read).</summary>
    /// <param name="length">Characters consumed from <see cref="Start"/> (not from <paramref name="from"/>), trailing whitespace excluded.</param>
    public string ReadText(int from, out int length)
    {
        if (from < Start || from > Input.Length) throw new ArgumentOutOfRangeException(nameof(from));
        var text = new StringBuilder();
        var i = from;
        var lastNonSpace = from;
        var textLengthAtLastNonSpace = 0;
        while (i < Input.Length)
        {
            var c = Input[i];
            if (c == Separator)
            {
                if (i + 1 < Input.Length && Input[i + 1] == Separator)
                {
                    text.Append(c);
                    i += 2;
                    lastNonSpace = i;
                    textLengthAtLastNonSpace = text.Length;
                    continue;
                }
                break;
            }
            if (UntilNextKey && i > from && IsKeyAt(i)) break;
            text.Append(c);
            i++;
            if (!char.IsWhiteSpace(c))
            {
                lastNonSpace = i;
                textLengthAtLastNonSpace = text.Length;
            }
        }
        length = lastNonSpace - Start;
        return text.ToString(0, textLengthAtLastNonSpace);
    }
}

internal readonly struct RawMatch(ParseState state, int length, object? value, string? error)
{
    public ParseState State { get; } = state;
    public int Length { get; } = length;
    public object? Value { get; } = value;
    public string? Error { get; } = error;
}
