using System;
using System.Collections.Generic;
using System.Linq;

namespace Comandus;

/// <summary>A set of fields that describes one kind of input, e.g. one form.</summary>
public sealed class Schema
{
    private readonly List<Field> _fields = new();
    private Field[] _keyedByLength = Array.Empty<Field>();
    private Field[] _patterns = Array.Empty<Field>();

    internal Schema(string name) => Name = name;

    public string Name { get; }

    /// <summary>Fields in declaration order.</summary>
    public IReadOnlyList<Field> Fields => _fields;

    /// <summary>Keyless fields in declaration order.</summary>
    public IReadOnlyList<Field> PatternFields => _patterns;

    /// <summary>The first keyed field; its key selects this schema in a set of several schemas. Null when the schema has no keys.</summary>
    public Field? Selector { get; private set; }

    internal bool IsBuilt { get; private set; }

    internal void Add(Field field) => _fields.Add(field);

    internal void Build(char separator, List<string> warnings)
    {
        if (_fields.Count == 0) throw new InvalidOperationException($"Schema '{Name}' has no fields.");

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in _fields)
        {
            if (!names.Add(field.Name)) throw new InvalidOperationException($"Schema '{Name}': duplicate field name '{field.Name}'.");
            if (field.Key == null) continue;
            if (field.Key.IndexOf(separator) >= 0) throw new InvalidOperationException($"Schema '{Name}': key '{field.Key}' contains the separator '{separator}'.");
            if (!keys.Add(field.Key)) throw new InvalidOperationException($"Schema '{Name}': duplicate key '{field.Key}'.");
        }

        // Binding and the indexer look a field up by name or key, so a name equal to another field's key is ambiguous.
        foreach (var field in _fields)
        {
            var other = _fields.FirstOrDefault(f => f != field && string.Equals(f.Key, field.Name, StringComparison.OrdinalIgnoreCase));
            if (other != null) throw new InvalidOperationException($"Schema '{Name}': field name '{field.Name}' is the key of field '{other.DisplayName}'.");
        }

        var keyed = _fields.Where(f => f.Key != null).ToList();
        foreach (var a in keyed)
        foreach (var b in keyed)
        {
            if (a != b && b.Key!.Length > a.Key!.Length && b.Key.StartsWith(a.Key, StringComparison.OrdinalIgnoreCase))
                warnings.Add($"Schema '{Name}': key '{a.Key}' is a prefix of key '{b.Key}'; input starting with '{b.Key}' always reads as '{b.Key}'.");
        }

        _keyedByLength = keyed.OrderByDescending(f => f.Key!.Length).ToArray();
        _patterns = _fields.Where(f => f.Key == null).ToArray();
        Selector = keyed.FirstOrDefault();
    }

    // Separate from Build: a failed check in another schema of the set must leave every schema editable.
    internal void Freeze() => IsBuilt = true;

    /// <summary>The keyed field whose key starts at <paramref name="position"/>, longest match; null when none.</summary>
    public Field? MatchKey(string input, int position)
    {
        foreach (var field in _keyedByLength)
        {
            var key = field.Key!;
            if (position + key.Length <= input.Length && string.Compare(input, position, key, 0, key.Length, StringComparison.OrdinalIgnoreCase) == 0)
                return field;
        }
        return null;
    }

    // Length of the longest key; 0 without keys.
    internal int MaxKeyLength => _keyedByLength.Length == 0 ? 0 : _keyedByLength[0].Key!.Length;

    internal bool IsKeyPrefix(string text) =>
        _keyedByLength.Any(f => f.Key!.Length > text.Length && f.Key.StartsWith(text, StringComparison.OrdinalIgnoreCase));

    public override string ToString() => Name;
}

/// <summary>Defines the fields of one schema.</summary>
public sealed class SchemaBuilder
{
    internal SchemaBuilder(Schema schema) => Schema = schema;

    internal Schema Schema { get; }

    public string Name => Schema.Name;

    /// <summary>A field typed as key plus value, e.g. <c>Key("AK").Digits(11)</c>. Keys are case-insensitive.</summary>
    public FieldStart Key(string key)
    {
        if (string.IsNullOrEmpty(key)) throw new ArgumentException("Key must not be empty.", nameof(key));
        if (key.Any(char.IsWhiteSpace)) throw new ArgumentException("Key must not contain whitespace.", nameof(key));
        return new FieldStart(this, key, key);
    }

    /// <summary>A keyless field recognized by its value, e.g. <c>Pattern("Plate").Regex("[A-Z]{3}[0-9]{3}")</c>.</summary>
    public FieldStart Pattern(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Name must not be empty.", nameof(name));
        return new FieldStart(this, null, name);
    }

    internal void Add(Field field)
    {
        if (Schema.IsBuilt) throw new InvalidOperationException($"Schema '{Name}' cannot change after the schema set is built.");
        Schema.Add(field);
    }
}

/// <summary>Collects schemas and parse options, then builds an immutable <see cref="SchemaSet"/>.</summary>
public sealed class SchemaSetBuilder
{
    private readonly List<SchemaBuilder> _schemas = new();
    private char _separator = '#';
    private int _maxInputLength = 10_000;
    private Func<Diagnostic, string?>? _messages;
    private bool _built;

    /// <summary>Adds a schema and returns its builder.</summary>
    public SchemaBuilder Schema(string name)
    {
        EnsureNotBuilt();
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Name must not be empty.", nameof(name));
        if (_schemas.Any(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"Duplicate schema name '{name}'.", nameof(name));
        var builder = new SchemaBuilder(new Schema(name));
        _schemas.Add(builder);
        return builder;
    }

    /// <summary>Adds a schema and defines it in <paramref name="define"/>.</summary>
    public SchemaSetBuilder Schema(string name, Action<SchemaBuilder> define)
    {
        if (define == null) throw new ArgumentNullException(nameof(define));
        define(Schema(name));
        return this;
    }

    /// <summary>Character that ends free text. Default <c>#</c>.</summary>
    public SchemaSetBuilder WithSeparator(char separator)
    {
        EnsureNotBuilt();
        if (char.IsWhiteSpace(separator) || char.IsLetterOrDigit(separator)) throw new ArgumentException("Separator must be a symbol.", nameof(separator));
        _separator = separator;
        return this;
    }

    /// <summary>
    /// Longest input that is parsed, in characters. Default 10 000. A longer input gives only an
    /// <see cref="DiagnosticCode.InputTooLong"/> diagnostic. Parsing time can grow with the square of the length,
    /// so raise the limit only for input from a trusted source.
    /// </summary>
    public SchemaSetBuilder WithMaxInputLength(int maxLength)
    {
        EnsureNotBuilt();
        if (maxLength <= 0) throw new ArgumentOutOfRangeException(nameof(maxLength));
        _maxInputLength = maxLength;
        return this;
    }

    /// <summary>
    /// Replaces diagnostic messages, e.g. to translate them. Return null to keep the default English message.
    /// An exception from <paramref name="resolver"/> is ignored and the default message is kept.
    /// </summary>
    public SchemaSetBuilder WithMessages(Func<Diagnostic, string?> resolver)
    {
        EnsureNotBuilt();
        _messages = resolver ?? throw new ArgumentNullException(nameof(resolver));
        return this;
    }

    /// <summary>Checks the schemas and returns an immutable, thread-safe schema set.</summary>
    /// <exception cref="InvalidOperationException">A schema is invalid (no fields, duplicate keys or names, a name equal to another field's key, conflicting selectors).</exception>
    public SchemaSet Build()
    {
        EnsureNotBuilt();
        if (_schemas.Count == 0) throw new InvalidOperationException("Add at least one schema.");
        var warnings = new List<string>();
        foreach (var s in _schemas) s.Schema.Build(_separator, warnings);

        var schemas = _schemas.Select(s => s.Schema).ToArray();
        if (schemas.Length > 1)
        {
            foreach (var s in schemas.Where(s => s.Selector == null))
                warnings.Add($"Schema '{s.Name}' has no keys; it can only be selected explicitly.");
            var selectors = schemas.Where(s => s.Selector != null).ToArray();
            foreach (var a in selectors)
            foreach (var b in selectors)
            {
                if (a == b) continue;
                if (string.Equals(a.Selector!.Key, b.Selector!.Key, StringComparison.OrdinalIgnoreCase))
                {
                    if (Array.IndexOf(schemas, a) < Array.IndexOf(schemas, b))
                        throw new InvalidOperationException($"Schemas '{a.Name}' and '{b.Name}' start with the same key '{a.Selector.Key}'.");
                }
                else if (b.Selector.Key!.StartsWith(a.Selector.Key!, StringComparison.OrdinalIgnoreCase))
                {
                    warnings.Add($"Schema key '{a.Selector.Key}' ('{a.Name}') is a prefix of '{b.Selector.Key}' ('{b.Name}'); input starting with '{b.Selector.Key}' selects '{b.Name}'.");
                }
            }
        }

        foreach (var s in schemas) s.Freeze();
        _built = true;
        return new SchemaSet(schemas, _separator, _maxInputLength, _messages, warnings);
    }

    private void EnsureNotBuilt()
    {
        if (_built) throw new InvalidOperationException("The schema set is already built.");
    }
}

/// <summary>Immutable, thread-safe set of schemas. Parse input with <see cref="Parse(string)"/>.</summary>
public sealed class SchemaSet
{
    private readonly Schema[] _schemas;

    internal SchemaSet(Schema[] schemas, char separator, int maxInputLength, Func<Diagnostic, string?>? messages, List<string> warnings)
    {
        _schemas = schemas;
        Separator = separator;
        MaxInputLength = maxInputLength;
        Messages = messages;
        Warnings = warnings.ToArray();
    }

    /// <summary>Starts a new set.</summary>
    public static SchemaSetBuilder Create() => new();

    public IReadOnlyList<Schema> Schemas => _schemas;
    public char Separator { get; }

    /// <summary>Longest input that is parsed, in characters; see <see cref="SchemaSetBuilder.WithMaxInputLength"/>.</summary>
    public int MaxInputLength { get; }

    /// <summary>Non-fatal findings from <see cref="SchemaSetBuilder.Build"/>, e.g. a key that is a prefix of another.</summary>
    public IReadOnlyList<string> Warnings { get; }

    internal Func<Diagnostic, string?>? Messages { get; }

    /// <summary>The schema with this name (case-insensitive), or null.</summary>
    public Schema? Find(string name) => _schemas.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Parses the input. With several schemas, the first key of the input selects the schema. Never throws on bad input.</summary>
    public ParseResult Parse(string input) => new Parser(this, input ?? throw new ArgumentNullException(nameof(input))).Run(null);

    /// <summary>Parses the input with the named schema.</summary>
    /// <exception cref="ArgumentException">No schema has this name.</exception>
    public ParseResult Parse(string input, string schemaName)
    {
        var schema = Find(schemaName) ?? throw new ArgumentException($"Unknown schema '{schemaName}'.", nameof(schemaName));
        return Parse(input, schema);
    }

    /// <summary>Parses the input with the given schema of this set.</summary>
    public ParseResult Parse(string input, Schema schema)
    {
        if (schema == null) throw new ArgumentNullException(nameof(schema));
        if (Array.IndexOf(_schemas, schema) < 0) throw new ArgumentException($"Schema '{schema.Name}' is not part of this set.", nameof(schema));
        return new Parser(this, input ?? throw new ArgumentNullException(nameof(input))).Run(schema);
    }
}
