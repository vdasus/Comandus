using System;

namespace Comandus;

/// <summary>A field of a schema: a key with a value, or a keyless value recognized by its pattern.</summary>
public abstract class Field
{
    private protected Field(Schema schema, string? key, string name)
    {
        Schema = schema;
        Key = key;
        Name = name;
    }

    /// <summary>The schema the field belongs to.</summary>
    public Schema Schema { get; }

    /// <summary>The key typed before the value; null for a pattern field.</summary>
    public string? Key { get; }

    /// <summary>Logical name used by binding and diagnostics. Defaults to the key.</summary>
    public string Name { get; private protected set; }

    public bool IsKeyed => Key != null;
    public bool IsRequired { get; private protected set; }
    public bool IsMany { get; private protected set; }
    public bool HasDefault { get; private protected set; }
    public bool UntilNextKey { get; private protected set; }

    /// <summary>The CLR type of the value.</summary>
    public abstract Type ValueType { get; }

    internal abstract bool IsRegex { get; }

    internal abstract object? DefaultObject { get; }

    internal abstract RawMatch Match(ValueContext context);

    /// <summary>Name and key for messages, e.g. <c>PersonalCode (AK)</c>.</summary>
    public string DisplayName => Key != null && !string.Equals(Name, Key, StringComparison.Ordinal) ? $"{Name} ({Key})" : Name;

    public override string ToString() => DisplayName;

    private protected void EnsureNotBuilt()
    {
        if (Schema.IsBuilt) throw new InvalidOperationException($"Field '{DisplayName}' cannot change after the schema set is built.");
    }
}

/// <summary>A field whose value has type <typeparamref name="T"/>. Use it as a handle: <c>result.Get(field)</c>.</summary>
public sealed class Field<T> : Field
{
    private readonly ValueMatcher<T> _matcher;
    private readonly bool _isText;
    private T _default = default!;
    private readonly System.Collections.Generic.List<(Func<T, bool> IsValid, string Error)> _validators = new();

    internal Field(Schema schema, string? key, string name, ValueMatcher<T> matcher, bool isText, bool isRegex)
        : base(schema, key, name)
    {
        _matcher = matcher;
        _isText = isText;
        IsRegex = isRegex;
    }

    public override Type ValueType => typeof(T);

    /// <summary>The value used when the field is absent; meaningful only when <see cref="Field.HasDefault"/> is true.</summary>
    public T DefaultValue => _default;

    internal override bool IsRegex { get; }

    internal override object? DefaultObject => _default;

    /// <summary>Sets the logical name used by binding and diagnostics.</summary>
    public Field<T> Named(string name)
    {
        EnsureNotBuilt();
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Name must not be empty.", nameof(name));
        Name = name;
        return this;
    }

    /// <summary>Without this field the result is not complete (a <see cref="DiagnosticCode.Missing"/> diagnostic).</summary>
    public Field<T> Required()
    {
        EnsureNotBuilt();
        IsRequired = true;
        return this;
    }

    /// <summary>The field may be given more than once.</summary>
    public Field<T> Many()
    {
        EnsureNotBuilt();
        IsMany = true;
        return this;
    }

    /// <summary>The value used when the field is absent.</summary>
    public Field<T> Default(T value)
    {
        EnsureNotBuilt();
        _default = value;
        HasDefault = true;
        return this;
    }

    /// <summary>
    /// Text also ends where the next known key starts, not only at the separator.
    /// Fragile: a value that contains a key is cut there. Text fields only.
    /// </summary>
    public Field<T> EndsAtNextKey()
    {
        EnsureNotBuilt();
        if (!_isText) throw new InvalidOperationException($"Field '{DisplayName}': only text fields can end at the next key.");
        UntilNextKey = true;
        return this;
    }

    /// <summary>Adds a check on the read value, e.g. a checksum. A failed check makes the value invalid with <paramref name="error"/>.</summary>
    public Field<T> Validate(Func<T, bool> isValid, string error)
    {
        EnsureNotBuilt();
        _validators.Add((isValid ?? throw new ArgumentNullException(nameof(isValid)), error ?? throw new ArgumentNullException(nameof(error))));
        return this;
    }

    internal override RawMatch Match(ValueContext context)
    {
        ValueMatch<T> m;
        try
        {
            m = _matcher(context);
            if (m.State == ParseState.Complete)
            {
                foreach (var (isValid, error) in _validators)
                {
                    if (!isValid(m.Value)) return new RawMatch(ParseState.Invalid, m.Length, null, error);
                }
            }
        }
        catch (System.Text.RegularExpressions.RegexMatchTimeoutException)
        {
            return new RawMatch(ParseState.Invalid, 0, null, Matchers.REGEX_TIMEOUT_ERROR);
        }
        catch (Exception e)
        {
            // Parse never throws on bad input, even when a converter or custom matcher does.
            return new RawMatch(ParseState.Invalid, 0, null, e.Message);
        }

        // A custom matcher may report a length past the input; spans must stay inside it.
        var length = Math.Min(m.Length, context.Remaining);
        // default(ValueMatch<T>) reads as Complete with length 0, which would never advance the parser.
        if (m.State == ParseState.Complete && length == 0)
            return new RawMatch(ParseState.Invalid, 0, null, "the matcher consumed no characters");
        return new RawMatch(m.State, length, m.State == ParseState.Complete ? m.Value : null, m.Error);
    }
}
