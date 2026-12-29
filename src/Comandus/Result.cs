using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Comandus;

/// <summary>Stable diagnostic codes; translate messages by code.</summary>
public enum DiagnosticCode
{
    /// <summary>The input does not start with a schema key (several schemas only).</summary>
    UnknownSchema,

    /// <summary>Input that matches no key and no pattern field.</summary>
    Unrecognized,

    /// <summary>A key without a value.</summary>
    MissingValue,

    /// <summary>A value of the wrong form.</summary>
    InvalidValue,

    /// <summary>A value that is valid so far but not finished.</summary>
    IncompleteValue,

    /// <summary>The beginning of a key at the end of the input.</summary>
    IncompleteKey,

    /// <summary>Input that matches several pattern fields.</summary>
    Ambiguous,

    /// <summary>A single-value field given more than once.</summary>
    Duplicate,

    /// <summary>A required field is absent.</summary>
    Missing,

    /// <summary>The input is longer than <see cref="SchemaSet.MaxInputLength"/>; nothing was parsed.</summary>
    InputTooLong,
}

/// <summary>A problem found in the input.</summary>
public sealed class Diagnostic
{
    internal Diagnostic(DiagnosticCode code, ParseState state, TextSpan span, Field? field, string text, string message, string? detail)
    {
        Detail = detail;
        Code = code;
        State = state;
        Span = span;
        Field = field;
        Text = text;
        Message = message;
    }

    public DiagnosticCode Code { get; }

    /// <summary><see cref="ParseState.Incomplete"/> (more typing may fix it) or <see cref="ParseState.Invalid"/>.</summary>
    public ParseState State { get; }

    public TextSpan Span { get; }

    /// <summary>The field concerned, when known.</summary>
    public Field? Field { get; }

    /// <summary>The input text of <see cref="Span"/>.</summary>
    public string Text { get; }

    public string Message { get; internal set; }

    /// <summary>The value matcher's own explanation, e.g. "expected 11 digits, got 3"; null when none. Use it in translated messages.</summary>
    public string? Detail { get; }

    public override string ToString() => $"{Span} {Code}: {Message}";
}

public enum TokenKind
{
    Key,
    Value,
    Unrecognized,
}

/// <summary>A recognized piece of the input, for highlighting and completion.</summary>
public sealed class Token
{
    internal Token(TokenKind kind, TextSpan span, ParseState state, Field? field, string text)
    {
        Kind = kind;
        Span = span;
        State = state;
        Field = field;
        Text = text;
    }

    public TokenKind Kind { get; }
    public TextSpan Span { get; }
    public ParseState State { get; }

    /// <summary>The field of a key or value token; null when unknown.</summary>
    public Field? Field { get; }

    public string Text { get; }

    public override string ToString() => $"{Kind} {Span} {State} '{Text}'";
}

/// <summary>One recognized field with its value.</summary>
public sealed class Command
{
    internal Command(Field field, object? value, TextSpan span, TextSpan valueSpan, string text)
    {
        Field = field;
        Value = value;
        Span = span;
        ValueSpan = valueSpan;
        Text = text;
    }

    public Field Field { get; }
    public string Name => Field.Name;
    public string? Key => Field.Key;

    /// <summary>The typed value, of type <see cref="Field.ValueType"/>.</summary>
    public object? Value { get; }

    /// <summary>Key and value.</summary>
    public TextSpan Span { get; }

    public TextSpan ValueSpan { get; }

    /// <summary>The value as typed.</summary>
    public string Text { get; }

    public override string ToString() => $"{Name} = {Convert.ToString(Value, CultureInfo.InvariantCulture)}";
}

/// <summary>Outcome of parsing: commands, tokens and diagnostics. Partial results are kept.</summary>
public sealed class ParseResult
{
    internal ParseResult(string input, Schema? schema, IReadOnlyList<Command> commands, IReadOnlyList<Token> tokens,
        IReadOnlyList<Diagnostic> diagnostics, IReadOnlyList<Field> availableFields)
    {
        Input = input;
        Schema = schema;
        Commands = commands;
        Tokens = tokens;
        Diagnostics = diagnostics;
        AvailableFields = availableFields;
        State = diagnostics.Count == 0 ? ParseState.Complete : (ParseState)diagnostics.Max(d => (int)d.State);
    }

    public string Input { get; }

    /// <summary>The schema used; null when none could be selected or the input is too long.</summary>
    public Schema? Schema { get; }

    /// <summary>Recognized fields with values, in input order.</summary>
    public IReadOnlyList<Command> Commands { get; }

    /// <summary>Keys, values and unrecognized pieces with their spans and states.</summary>
    public IReadOnlyList<Token> Tokens { get; }

    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    /// <summary>Fields that may still be typed (or the schema selectors when no schema is selected). Groundwork for completion.</summary>
    public IReadOnlyList<Field> AvailableFields { get; }

    /// <summary>Worst state of all diagnostics; <see cref="ParseState.Complete"/> when there are none.</summary>
    public ParseState State { get; }

    public bool IsComplete => State == ParseState.Complete;

    /// <summary>True when the field was typed.</summary>
    public bool Has(Field field) => Commands.Any(c => c.Field == field);

    /// <summary>The typed value, else the field's default, else <c>default(T)</c>. For a Many field, the first value.</summary>
    public T Get<T>(Field<T> field) => TryGet(field, out var value) ? value : default!;

    /// <summary>The typed value or the field's default. False when neither exists.</summary>
    public bool TryGet<T>(Field<T> field, out T value)
    {
        if (field == null) throw new ArgumentNullException(nameof(field));
        foreach (var c in Commands)
        {
            if (c.Field == field)
            {
                value = (T)c.Value!;
                return true;
            }
        }
        if (field.HasDefault && field.Schema == Schema)
        {
            value = field.DefaultValue;
            return true;
        }
        value = default!;
        return false;
    }

    /// <summary>All typed values of the field in input order; the default when none was typed.</summary>
    public IReadOnlyList<T> GetAll<T>(Field<T> field) => Values(field).Cast<T>().ToList();

    /// <summary>The value of the field with this name or key (case-insensitive), or null.</summary>
    public object? this[string nameOrKey]
    {
        get
        {
            var field = Schema?.Fields.FirstOrDefault(f => Matches(f, nameOrKey));
            return field == null ? null : Values(field).FirstOrDefault();
        }
    }

    /// <summary>Calls <paramref name="action"/> with each value of the field (typed or default). Chainable.</summary>
    public ParseResult Apply<T>(Field<T> field, Action<T> action)
    {
        if (action == null) throw new ArgumentNullException(nameof(action));
        foreach (var value in Values(field)) action((T)value!);
        return this;
    }

    /// <summary>Creates a <typeparamref name="T"/> and fills its properties from the fields; see <see cref="BindTo{T}"/>.</summary>
    public T Bind<T>() where T : new() => BindTo(new T());

    /// <summary>
    /// Fills properties of <paramref name="target"/>: a property marked <c>[Comandus("AK")]</c> by field name or key,
    /// otherwise a property named like the field. An absent field binds its default when it has one
    /// (<see cref="Field{T}.Default"/>); otherwise its property stays unchanged. A field typed more than once binds
    /// all values to an array or list property, and the first value to a single-value property.
    /// </summary>
    /// <exception cref="InvalidOperationException">A value cannot be converted to the property type without loss (e.g. 2.5 to an int), or is text with more than one reading (a date not written as yyyy-MM-dd, or with a time zone).</exception>
    public T BindTo<T>(T target)
    {
        if (target == null) throw new ArgumentNullException(nameof(target));
        object boxed = target; // a struct is boxed once here, so the filled copy is the one returned
        Binder.Bind(this, boxed);
        return (T)boxed;
    }

    internal IReadOnlyList<object?> Values(Field field)
    {
        if (field == null) throw new ArgumentNullException(nameof(field));
        var values = Commands.Where(c => c.Field == field).Select(c => c.Value).ToList();
        if (values.Count == 0 && field.HasDefault && field.Schema == Schema) values.Add(field.DefaultObject);
        return values;
    }

    internal static bool Matches(Field field, string nameOrKey) =>
        string.Equals(field.Name, nameOrKey, StringComparison.OrdinalIgnoreCase)
        || (field.Key != null && string.Equals(field.Key, nameOrKey, StringComparison.OrdinalIgnoreCase));

    public override string ToString() => $"{State}: " + string.Join("; ", Commands);
}
