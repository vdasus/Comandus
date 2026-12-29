using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Comandus;

internal sealed class Parser(SchemaSet set, string input)
{
    private readonly List<Command> _commands = new();
    private readonly List<Token> _tokens = new();
    private readonly List<Diagnostic> _diagnostics = new();
    private readonly Dictionary<Field, int> _counts = new();
    private readonly HashSet<Field> _pending = new();
    private Schema? _schema;
    private bool[]? _keyStarts;
    private TimeSpan _regexTime;

    // Length without trailing whitespace; computed once so per-position checks need no copy of the rest.
    private readonly int _trimmedLength = TrimmedLength(input);

    private int Length => input.Length;
    private char Separator => set.Separator;

    public ParseResult Run(Schema? schema)
    {
        var i = SkipTrivia(0);
        if (Length > set.MaxInputLength)
        {
            // Recovery runs matchers at every position and each may read to the end of the input, so the length must be bounded.
            AddToken(TokenKind.Unrecognized, new TextSpan(0, Length), ParseState.Invalid, null);
            Report(DiagnosticCode.InputTooLong, ParseState.Invalid, new TextSpan(0, Length), null, $"Input has {Length} characters; at most {set.MaxInputLength} are allowed.");
        }
        else
        {
            _schema = schema ?? SelectSchema(i);
        }
        if (_schema != null)
        {
            while ((i = SkipTrivia(i)) < Length) i = ParseAt(i);
            foreach (var field in _schema.Fields)
            {
                if (field.IsRequired && Count(field) == 0 && !field.HasDefault && !_pending.Contains(field))
                    Report(DiagnosticCode.Missing, ParseState.Incomplete, new TextSpan(Length, 0), field, $"Required field '{field.DisplayName}' is missing.");
            }
        }

        var available = _schema == null
            ? set.Schemas.Where(s => s.Selector != null).Select(s => s.Selector!).ToArray()
            : _schema.Fields.Where(f => f.IsMany || Count(f) == 0).ToArray();
        return new ParseResult(input, _schema, _commands, _tokens, _diagnostics, available);
    }

    private Schema? SelectSchema(int i)
    {
        if (set.Schemas.Count == 1) return set.Schemas[0];

        var best = set.Schemas.Where(s => s.Selector != null)
            .Where(s => i + s.Selector!.Key!.Length <= Length && string.Compare(input, i, s.Selector.Key, 0, s.Selector.Key.Length, StringComparison.OrdinalIgnoreCase) == 0)
            .OrderByDescending(s => s.Selector!.Key!.Length)
            .FirstOrDefault();
        if (best != null) return best;

        var keys = string.Join(", ", set.Schemas.Where(s => s.Selector != null).Select(s => s.Selector!.Key));
        var rest = input.Substring(i).TrimEnd();
        if (rest.Length == 0)
        {
            Report(DiagnosticCode.UnknownSchema, ParseState.Incomplete, new TextSpan(i, 0), null, $"Type a schema key: {keys}.");
        }
        else if (IsWord(rest) && set.Schemas.Any(s => s.Selector != null && s.Selector.Key!.Length > rest.Length && s.Selector.Key.StartsWith(rest, StringComparison.OrdinalIgnoreCase)))
        {
            AddToken(TokenKind.Key, new TextSpan(i, rest.Length), ParseState.Incomplete, null);
            Report(DiagnosticCode.UnknownSchema, ParseState.Incomplete, new TextSpan(i, rest.Length), null, $"Schema key not complete: '{rest}'.");
        }
        else
        {
            AddToken(TokenKind.Unrecognized, TextSpan.FromBounds(i, Length), ParseState.Invalid, null);
            Report(DiagnosticCode.UnknownSchema, ParseState.Invalid, TextSpan.FromBounds(i, Length), null, $"Input does not start with a schema key ({keys}).");
        }
        return null;
    }

    private int ParseAt(int i)
    {
        var schema = _schema!;
        var key = schema.MatchKey(input, i);
        if (key != null)
        {
            var keyEnd = i + key.Key!.Length;
            var valueStart = SkipWhitespace(keyEnd);
            if (valueStart >= Length)
            {
                AddToken(TokenKind.Key, TextSpan.FromBounds(i, keyEnd), ParseState.Complete, key);
                _pending.Add(key);
                Report(DiagnosticCode.MissingValue, ParseState.Incomplete, TextSpan.FromBounds(i, keyEnd), key, $"Field '{key.DisplayName}' needs a value.");
                return Length;
            }

            var match = Match(key, valueStart);
            if (match.State == ParseState.Invalid)
            {
                // A key-looking start may be a pattern value, e.g. plate "RRR123" with key "R".
                var end = TryPatterns(i, fallback: true);
                if (end >= 0) return end;
            }
            AddToken(TokenKind.Key, TextSpan.FromBounds(i, keyEnd), ParseState.Complete, key);
            return Record(key, i, valueStart, match);
        }

        var patternEnd = TryPatterns(i, fallback: false);
        if (patternEnd >= 0) return patternEnd;

        if (KeyPrefixAt(i) is { } rest)
        {
            AddToken(TokenKind.Key, new TextSpan(i, rest.Length), ParseState.Incomplete, null);
            Report(DiagnosticCode.IncompleteKey, ParseState.Incomplete, new TextSpan(i, rest.Length), null, $"Key not complete: '{rest}'.");
            return Length;
        }

        var stop = Recover(i + 1);
        var junk = TextSpan.FromBounds(i, TrimEnd(i, stop));
        AddToken(TokenKind.Unrecognized, junk, ParseState.Invalid, null);
        Report(DiagnosticCode.Unrecognized, ParseState.Invalid, junk, null, $"Unrecognized input '{Slice(junk.Start, junk.End)}'.");
        return stop;
    }

    // fallback: the input also starts with a key whose value is invalid; only a complete or unfinished pattern value wins over it.
    private int TryPatterns(int i, bool fallback)
    {
        var matches = _schema!.PatternFields
            .Where(f => f.IsMany || Count(f) == 0)
            .Select(f => (Field: f, Match: Match(f, i)))
            .ToList();

        var complete = matches.Where(m => m.Match.State == ParseState.Complete).ToList();
        if (complete.Count == 1) return Record(complete[0].Field, i, i, complete[0].Match);
        if (complete.Count > 1)
        {
            var end = i + complete.Max(m => m.Match.Length);
            var names = string.Join(", ", complete.Select(m => m.Field.DisplayName));
            AddToken(TokenKind.Value, TextSpan.FromBounds(i, end), ParseState.Invalid, null);
            Report(DiagnosticCode.Ambiguous, ParseState.Invalid, TextSpan.FromBounds(i, end), null, $"Input '{Slice(i, end)}' matches several fields: {names}.");
            return end;
        }
        var incomplete = matches.Where(m => m.Match.State == ParseState.Incomplete && SkipWhitespace(i + m.Match.Length) >= Length).ToList();
        if (incomplete.Count == 1) return Record(incomplete[0].Field, i, i, incomplete[0].Match);
        if (incomplete.Count > 1)
        {
            var names = string.Join(", ", incomplete.Select(m => m.Field.DisplayName));
            AddToken(TokenKind.Value, TextSpan.FromBounds(i, Length), ParseState.Incomplete, null);
            Report(DiagnosticCode.IncompleteValue, ParseState.Incomplete, TextSpan.FromBounds(i, Length), null, $"Value not complete; it may be: {names}.");
            return Length;
        }

        if (fallback) return -1;

        // A pattern field that read part of the input and rejected it explains the error better than "unrecognized".
        var invalid = matches.Where(m => m.Match.State == ParseState.Invalid && m.Match.Length > 0).OrderByDescending(m => m.Match.Length).ToList();
        if (invalid.Count == 1 || (invalid.Count > 1 && invalid[0].Match.Length > invalid[1].Match.Length))
            return Record(invalid[0].Field, i, i, invalid[0].Match);
        return -1;
    }

    private int Record(Field field, int tokenStart, int valueStart, RawMatch match)
    {
        var valueEnd = valueStart + match.Length;
        var state = match.State;
        if (state == ParseState.Incomplete && SkipWhitespace(valueEnd) < Length) state = ParseState.Invalid;

        switch (state)
        {
            case ParseState.Complete:
                var span = new TextSpan(valueStart, match.Length);
                if (!field.IsMany && Count(field) > 0)
                {
                    AddToken(TokenKind.Value, span, ParseState.Invalid, field);
                    Report(DiagnosticCode.Duplicate, ParseState.Invalid, TextSpan.FromBounds(tokenStart, valueEnd), field, $"Field '{field.DisplayName}' is given more than once.");
                }
                else
                {
                    AddToken(TokenKind.Value, span, ParseState.Complete, field);
                    _commands.Add(new Command(field, match.Value, TextSpan.FromBounds(tokenStart, valueEnd), span, Slice(valueStart, valueEnd)));
                    _counts[field] = Count(field) + 1;
                }
                return valueEnd;

            case ParseState.Incomplete:
                AddToken(TokenKind.Value, new TextSpan(valueStart, match.Length), ParseState.Incomplete, field);
                _pending.Add(field);
                Report(DiagnosticCode.IncompleteValue, ParseState.Incomplete, new TextSpan(valueStart, match.Length), field, $"Value of '{field.DisplayName}' is not complete.");
                return Math.Max(valueEnd, Length);

            default:
                _pending.Add(field);
                var stop = Math.Max(Recover(valueEnd), valueEnd);
                var bad = TextSpan.FromBounds(valueStart, TrimEnd(valueStart, stop));
                if (bad.Length > 0) AddToken(TokenKind.Value, bad, ParseState.Invalid, field);
                if (bad.Length == 0)
                    Report(DiagnosticCode.MissingValue, ParseState.Invalid, TextSpan.FromBounds(tokenStart, valueStart), field, $"Field '{field.DisplayName}' needs a value.");
                else
                    Report(DiagnosticCode.InvalidValue, ParseState.Invalid, bad, field, $"Invalid value '{Slice(bad.Start, bad.End)}' for '{field.DisplayName}'" + (match.Error != null ? $": {match.Error}." : "."), match.Error);
                return Math.Max(stop, tokenStart + 1);
        }
    }

    // Skips forward to the next separator, a key followed by a valid value, or a pattern value, so one typo does not spoil the rest.
    // A key alone is not enough: one-letter keys also match inside the bad text.
    private int Recover(int from)
    {
        var i = from;
        while (i < Length && input[i] != Separator && !IsKeyWithValueAt(i) && !IsPatternAt(i) && !IsKeyBeingTypedAt(i)) i++;
        return Math.Min(i, Length);
    }

    private bool IsKeyWithValueAt(int i)
    {
        var key = _schema!.MatchKey(input, i);
        if (key == null) return false;
        var valueStart = SkipWhitespace(i + key.Key!.Length);
        return valueStart >= Length || Match(key, valueStart).State != ParseState.Invalid;
    }

    // The start of a key at the very end of the input, after whitespace: "NRAB1234 T" while typing "TP".
    private bool IsKeyBeingTypedAt(int i)
    {
        if (i == 0 || !char.IsWhiteSpace(input[i - 1])) return false;
        return KeyPrefixAt(i) != null;
    }

    // The trimmed rest from i when it is the unfinished start of a key, else null.
    // Bounded by the longest key, so scanning junk stays linear instead of copying the rest at every position.
    private string? KeyPrefixAt(int i)
    {
        var length = _trimmedLength - i;
        if (length <= 0 || length >= _schema!.MaxKeyLength) return null;
        var rest = input.Substring(i, length);
        return IsWord(rest) && _schema.IsKeyPrefix(rest) ? rest : null;
    }

    internal static int TrimmedLength(string text)
    {
        var end = text.Length;
        while (end > 0 && char.IsWhiteSpace(text[end - 1])) end--;
        return end;
    }

    private bool IsPatternAt(int i) =>
        _schema!.PatternFields.Any(f => (f.IsMany || Count(f) == 0) && Match(f, i).State == ParseState.Complete);

    private int TrimEnd(int start, int end)
    {
        while (end > start && char.IsWhiteSpace(input[end - 1])) end--;
        return end;
    }

    // Recovery asks regex fields at every position, so their time is limited for the whole parse, not only per match.
    private RawMatch Match(Field field, int start)
    {
        var context = new ValueContext(input, start, _trimmedLength, Separator, field.UntilNextKey, IsKeyAt);
        if (!field.IsRegex) return field.Match(context);
        if (_regexTime >= Matchers.RegexTimeLimit) return new RawMatch(ParseState.Invalid, 0, null, Matchers.REGEX_TIMEOUT_ERROR);
        var watch = Stopwatch.StartNew();
        var match = field.Match(context);
        _regexTime += watch.Elapsed;
        return match;
    }

    // Computed once: recovery reads the same text from every position, and comparing all keys each time is slow.
    private bool IsKeyAt(int position)
    {
        if (position >= Length) return false;
        if (_keyStarts == null)
        {
            _keyStarts = new bool[Length];
            for (var i = 0; i < Length; i++) _keyStarts[i] = _schema!.MatchKey(input, i) != null;
        }
        return _keyStarts[position];
    }

    private int SkipTrivia(int i)
    {
        while (i < Length && (char.IsWhiteSpace(input[i]) || input[i] == Separator)) i++;
        return i;
    }

    private int SkipWhitespace(int i)
    {
        while (i < Length && char.IsWhiteSpace(input[i])) i++;
        return i;
    }

    private bool IsWord(string text) => text.Length > 0 && text.All(c => !char.IsWhiteSpace(c) && c != Separator);

    private int Count(Field field) => _counts.TryGetValue(field, out var n) ? n : 0;

    private string Slice(int start, int end) => input.Substring(start, Math.Max(0, Math.Min(end, Length) - start));

    private void AddToken(TokenKind kind, TextSpan span, ParseState state, Field? field) =>
        _tokens.Add(new Token(kind, span, state, field, Slice(span.Start, span.End)));

    private void Report(DiagnosticCode code, ParseState state, TextSpan span, Field? field, string message, string? detail = null)
    {
        var diagnostic = new Diagnostic(code, state, span, field, Slice(span.Start, span.End), message, detail);
        try
        {
            if (set.Messages?.Invoke(diagnostic) is { } custom) diagnostic.Message = custom;
        }
        catch (Exception)
        {
            // Parse never throws on bad input; a failing message resolver keeps the default message.
        }
        _diagnostics.Add(diagnostic);
    }
}
