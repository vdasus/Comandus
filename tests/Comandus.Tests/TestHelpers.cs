namespace Comandus.Tests;

public enum Risk
{
    R1,
    R2,
    Kasko,
}

internal static class TestHelpers
{
    public const string CODE = "37106207005";
    public const string CODE_2 = "37106207006";

    /// <summary>A set with one schema named "s".</summary>
    public static SchemaSet Single(Action<SchemaBuilder> define) => SchemaSet.Create().Schema("s", define).Build();

    /// <summary>Like <see cref="Single(Action{SchemaBuilder})"/>, for inputs longer than the default limit.</summary>
    public static SchemaSet Single(int maxInputLength, Action<SchemaBuilder> define) =>
        SchemaSet.Create().WithMaxInputLength(maxInputLength).Schema("s", define).Build();

    /// <summary>Diagnostics as (code, state, span) for exact comparison.</summary>
    public static IEnumerable<(DiagnosticCode Code, ParseState State, TextSpan Span)> Diags(this ParseResult result) =>
        result.Diagnostics.Select(d => (d.Code, d.State, d.Span));

    /// <summary>Tokens as (kind, span, state) for exact comparison.</summary>
    public static IEnumerable<(TokenKind Kind, TextSpan Span, ParseState State)> Toks(this ParseResult result) =>
        result.Tokens.Select(t => (t.Kind, t.Span, t.State));

    public static TextSpan Span(int start, int length) => new(start, length);
}
