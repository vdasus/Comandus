using System.Globalization;
using System.Text.RegularExpressions;
using static Comandus.Tests.TestHelpers;

namespace Comandus.Tests;

/// <summary>Defensive behaviour: misbehaving custom code, lossy conversions, culture and public helpers.</summary>
public class HardeningTests
{
    [Fact(Timeout = 10_000)]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public async Task Custom_matcher_returning_default_does_not_hang()
    {
        Field<string> x = null!;
        var set = Single(s => x = s.Key("X").Custom(_ => default(ValueMatch<string>)));

        var result = await Task.Run(() => set.Parse("Xabc"), TestContext.Current.CancellationToken);

        result.State.Should().Be(ParseState.Invalid);
        result.Has(x).Should().BeFalse();
        result.Diagnostics.Should().Contain(d => d.Field == x && d.Code == DiagnosticCode.InvalidValue);
    }

    [Fact(Timeout = 10_000)]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public async Task Keyless_custom_matcher_returning_default_does_not_hang()
    {
        var set = Single(s => { s.Key("AK").Digits(11); s.Pattern("P").Custom(_ => default(ValueMatch<string>)); });

        var result = await Task.Run(() => set.Parse("AK" + CODE + " zzz"), TestContext.Current.CancellationToken);

        result.Commands.Should().ContainSingle().Which.Key.Should().Be("AK");
        result.State.Should().Be(ParseState.Invalid);
    }

    [Theory]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    [InlineData(ParseState.Complete)]
    [InlineData(ParseState.Invalid)]
    [InlineData(ParseState.Incomplete)]
    public void Custom_matcher_length_past_the_input_stays_inside_it(ParseState state)
    {
        var set = Single(s => s.Key("X").Custom(_ => state switch
        {
            ParseState.Complete => ValueMatch<string>.Complete(100, "v"),
            ParseState.Incomplete => ValueMatch<string>.Incomplete(100),
            _ => ValueMatch<string>.Invalid(100, "bad"),
        }));

        var result = set.Parse("Xab");

        result.Tokens.Should().NotContain(t => t.Span.End > 3);
        result.Diagnostics.Should().NotContain(d => d.Span.End > 3);
        result.Commands.Should().NotContain(c => c.Span.End > 3);
        (result.Tokens.Count + result.Diagnostics.Count).Should().BePositive();
        if (state == ParseState.Complete) result.Commands.Should().ContainSingle().Which.ValueSpan.Should().Be(Span(1, 2));
    }

    [Theory]
    [Trait("Category", "ValueType")]
    [Trait("Priority", "High")]
    [InlineData("SUM100.555")]
    [InlineData("SUM1,000")]
    [InlineData("SUM0.001E")]
    public void Money_with_more_fraction_digits_than_the_currency_has_is_invalid(string input)
    {
        Field<Money> sum = null!;
        var set = Single(s => sum = s.Key("SUM").Money("EUR", new Dictionary<string, string> { ["E"] = "EUR" }));

        var result = set.Parse(input);

        result.Has(sum).Should().BeFalse();
        result.Diagnostics.Should().ContainSingle().Which.Code.Should().Be(DiagnosticCode.InvalidValue);
        result.Diagnostics[0].Message.Should().Contain("fraction digits");
    }

    [Theory]
    [Trait("Category", "ValueType")]
    [InlineData("SUM100.5", 100.5)]
    [InlineData("SUM100,55", 100.55)]
    [InlineData("SUM10055", 100.55)]
    public void Money_within_the_fraction_digits_is_read(string input, double expected)
    {
        Field<Money> sum = null!;
        var set = Single(s => sum = s.Key("SUM").Money());

        set.Parse(input).Get(sum).Should().Be(new Money((decimal)expected, "EUR"));
    }

    [Fact]
    [Trait("Category", "ValueType")]
    public void Money_without_minor_units_rejects_any_fraction()
    {
        Field<Money> sum = null!;
        var set = Single(s => sum = s.Key("SUM").Money("JPY", minorDigits: 0));

        set.Parse("SUM5.1").Has(sum).Should().BeFalse();
        set.Parse("SUM51").Get(sum).Should().Be(new Money(51m, "JPY"));
    }

    [Theory]
    [Trait("Category", "Schema")]
    [InlineData("", "EUR")]
    [InlineData("E", "")]
    [InlineData("E", " ")]
    public void Money_suffix_with_empty_key_or_code_throws(string key, string code)
    {
        var act = () => Single(s => s.Key("SUM").Money("EUR", new Dictionary<string, string> { [key] = code }));

        act.Should().Throw<ArgumentException>().WithParameterName("suffixes");
    }

    public sealed class Numbers
    {
        public int Whole { get; set; }
        public int Code { get; set; }
        public byte Small { get; set; }
    }

    [Fact]
    [Trait("Category", "Binding")]
    [Trait("Priority", "High")]
    public void Binding_a_fraction_to_an_integer_property_throws()
    {
        var set = Single(s => s.Key("W").Decimal().Named("Whole"));

        var act = () => set.Parse("W2.5").Bind<Numbers>();

        act.Should().Throw<InvalidOperationException>().WithMessage("*'2.5'*Numbers.Whole*");
    }

    [Fact]
    [Trait("Category", "Binding")]
    public void Binding_converts_without_loss()
    {
        var set = Single(s =>
        {
            s.Key("W").Decimal().Named("Whole");
            s.Key("C").Digits(4).Named("Code");
            s.Key("S").Integer().Named("Small");
        });

        var bound = set.Parse("W2.0 C0123 S200").Bind<Numbers>();

        bound.Whole.Should().Be(2);
        bound.Code.Should().Be(123);
        bound.Small.Should().Be(200);
        ((Action)(() => set.Parse("S300").Bind<Numbers>())).Should().Throw<InvalidOperationException>().WithMessage("*Numbers.Small*");
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Throwing_message_resolver_keeps_the_default_message()
    {
        var set = SchemaSet.Create()
            .WithMessages(_ => throw new InvalidOperationException("boom"))
            .Schema("s", s => s.Key("AK").Digits(11).Required())
            .Build();

        var result = set.Parse("AK12");

        result.Diagnostics.Should().ContainSingle().Which.Message.Should().Be("Value of 'AK' is not complete.");
    }

    [Fact]
    [Trait("Category", "Schema")]
    [Trait("Priority", "High")]
    public void Failed_build_leaves_schemas_editable()
    {
        var builder = SchemaSet.Create();
        var first = builder.Schema("a");
        var field = first.Key("AK").Digits(11);
        builder.Schema("b").Key("AK").Text();

        ((Action)(() => builder.Build())).Should().Throw<InvalidOperationException>().WithMessage("*same key 'AK'*");

        ((Action)(() => field.Required())).Should().NotThrow();
        ((Action)(() => first.Key("NR").Text())).Should().NotThrow();
        field.IsRequired.Should().BeTrue();
        ((Action)(() => builder.Build())).Should().Throw<InvalidOperationException>().WithMessage("*same key 'AK'*");
    }

    [Fact]
    [Trait("Category", "Result")]
    public void Command_text_is_culture_invariant()
    {
        Field<decimal> d = null!;
        var set = Single(s => d = s.Key("D").Decimal());
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("lt-LT");

            var result = set.Parse("D1.5");

            result.Commands.Should().ContainSingle().Which.ToString().Should().Be("D = 1.5");
            result.ToString().Should().Be("Complete: D = 1.5");
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    [Theory]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    [InlineData("#")]
    [InlineData("##")]
    [InlineData("AK#")]
    [InlineData("\0")]
    [InlineData("AK\0NR")]
    [InlineData("\t\r\n")]
    [InlineData("NR")]
    [InlineData("AKNRAKNR")]
    [InlineData("AK" + CODE + "AK" + CODE_2)]
    public void Hostile_input_never_throws(string input)
    {
        var (set, _, _) = PolicySet();

        var result = set.Parse(input);

        result.Input.Should().Be(input);
        result.State.Should().NotBe(ParseState.Complete);
        result.Tokens.Should().NotContain(t => t.Span.End > input.Length);
        result.Diagnostics.Should().NotBeEmpty().And.NotContain(d => d.Span.End > input.Length);
    }

    [Fact]
    [Trait("Category", "Parser")]
    public void Long_input_never_throws()
    {
        var (set, ak, _) = PolicySet(maxInputLength: 30_000);
        var input = "AK" + CODE + new string('#', 10_000) + "NR" + new string('x', 10_000);

        var result = set.Parse(input);

        result.Get(ak).Should().Be(CODE);
        result.Input.Should().HaveLength(input.Length);
    }

    [Fact(Timeout = 2_000)]
    [Trait("Category", "Parser")]
    [Trait("Category", "Performance")]
    [Trait("Priority", "High")]
    public async Task Long_junk_input_parses_in_linear_time()
    {
        // Linear scanning takes about 50 ms here; copying the rest at every position took 4 to 20 s.
        var set = Single(300_000, s =>
        {
            s.Key("AK").Digits(11);
            s.Key("TP").Lookup(("CA", 1), ("VCA", 2));
            s.Pattern("Plate").Regex("[A-Z]{3}[0-9]{3}");
        });
        var input = string.Concat(Enumerable.Repeat("zz ", 70_000)) + "T";

        var result = await Task.Run(() => set.Parse(input), TestContext.Current.CancellationToken);

        result.Diagnostics.Should().Contain(d => d.Code == DiagnosticCode.Unrecognized);
        result.Diagnostics.Should().Contain(d => d.Code == DiagnosticCode.IncompleteKey && d.Text == "T");
    }

    [Fact]
    [Trait("Category", "ValueType")]
    public void Regex_options_apply_to_keyed_and_pattern_fields()
    {
        Field<string> nr = null!, plate = null!;
        var set = Single(s =>
        {
            nr = s.Key("NR").Regex("[A-Z]{3}", RegexOptions.IgnoreCase);
            plate = s.Pattern("Plate").Regex("[A-Z]{2}[0-9]{2}", RegexOptions.IgnoreCase);
        });
        var strict = Single(s => s.Key("NR").Regex("[A-Z]{3}"));

        var result = set.Parse("NRabc xy12");

        result.Get(nr).Should().Be("abc");
        result.Get(plate).Should().Be("xy12");
        strict.Parse("NRabc").State.Should().Be(ParseState.Invalid);
    }

    [Fact]
    [Trait("Category", "ValueType")]
    public void Lookup_from_a_dictionary_is_case_insensitive_and_rejects_duplicates()
    {
        Field<int> t = null!;
        var set = Single(s => t = s.Key("T").Lookup(new Dictionary<string, int> { ["ab"] = 1, ["abc"] = 2 }));

        set.Parse("TAB").Get(t).Should().Be(1);
        set.Parse("TaBc").Get(t).Should().Be(2);

        var duplicate = () => Single(s => s.Key("T").Lookup(new[] { new KeyValuePair<string, int>("x", 1), new KeyValuePair<string, int>("X", 2) }));
        duplicate.Should().Throw<ArgumentException>().WithMessage("*Duplicate lookup code 'X'*");
    }

    [Fact]
    [Trait("Category", "Schema")]
    public void MatchKey_finds_the_longest_key_at_a_position()
    {
        Field<string> t = null!, tp = null!;
        var set = Single(s => { t = s.Key("T").Text(); tp = s.Key("TP").Text(); });
        var schema = set.Schemas[0];

        schema.MatchKey("xTPy", 1).Should().BeSameAs(tp);
        schema.MatchKey("xTy", 1).Should().BeSameAs(t);
        schema.MatchKey("xTy", 0).Should().BeNull();
        schema.MatchKey("xT", 2).Should().BeNull();
    }

    [Fact]
    [Trait("Category", "Schema")]
    public void Find_unknown_schema_returns_null_and_parse_by_unknown_name_throws()
    {
        var set = SchemaSet.Create().Schema("a", s => s.Key("A").Text()).Schema("b", s => s.Key("B").Text()).Build();

        set.Find("A").Should().BeSameAs(set.Schemas[0]);
        set.Find("nope").Should().BeNull();
        ((Action)(() => set.Parse("x", "nope"))).Should().Throw<ArgumentException>().WithParameterName("schemaName");
        ((Action)(() => set.Parse("x", (string)null!))).Should().Throw<ArgumentException>();
    }

    [Fact]
    [Trait("Category", "ValueType")]
    public void Complete_match_must_consume_a_character()
    {
        var act = () => ValueMatch<string>.Complete(0, "x");

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("length");
    }

    [Fact]
    [Trait("Category", "ValueType")]
    public void Custom_matcher_sees_keys_and_reads_text()
    {
        bool keyAtValue = true, keyAtNext = false;
        Field<string> x = null!;
        var set = Single(s =>
        {
            x = s.Key("X").Custom(ctx =>
            {
                keyAtValue = ctx.IsKeyAt(ctx.Start);
                keyAtNext = ctx.IsKeyAt(ctx.Input.IndexOf("NR", StringComparison.Ordinal));
                var text = ctx.ReadText(out var length);
                return ValueMatch<string>.Complete(length, text);
            });
            s.Key("NR").Text();
        });

        var result = set.Parse("Xhello  #NRabc");

        result.Get(x).Should().Be("hello");
        keyAtValue.Should().BeFalse();
        keyAtNext.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "ValueType")]
    public void Constructors_reject_null()
    {
        ((Action)(() => _ = new Money(1m, null!))).Should().Throw<ArgumentNullException>().WithParameterName("currency");
        ((Action)(() => _ = new ComandusAttribute(null!))).Should().Throw<ArgumentNullException>().WithParameterName("field");
    }

    [Fact]
    [Trait("Category", "ValueType")]
    public void TextSpan_and_Money_have_value_semantics()
    {
        var span = TextSpan.FromBounds(2, 5);

        span.Should().Be(Span(2, 3));
        span.End.Should().Be(5);
        span.ToString().Should().Be("[2..5)");
        span.GetHashCode().Should().Be(Span(2, 3).GetHashCode());
        span.Equals((object)Span(2, 3)).Should().BeTrue();
        (span != Span(2, 4)).Should().BeTrue();

        var money = new Money(1.5m, "EUR");
        money.Should().Be(new Money(1.50m, "EUR"));
        money.GetHashCode().Should().Be(new Money(1.50m, "EUR").GetHashCode());
        money.Should().NotBe(new Money(1.5m, "USD"));
        money.ToString().Should().Be("1.50 EUR");
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Category", "Security")]
    [Trait("Priority", "High")]
    public void Input_over_the_default_limit_is_rejected_without_running_matchers()
    {
        var calls = 0;
        var set = Single(s => s.Key("REP").Text().Default("none").Validate(_ => { calls++; return false; }, "bad"));
        var input = "x" + string.Concat(Enumerable.Repeat("REP", 4_000));

        var result = set.Parse(input);

        result.Diags().Should().Equal((DiagnosticCode.InputTooLong, ParseState.Invalid, Span(0, input.Length)));
        result.Schema.Should().BeNull();
        result.Commands.Should().BeEmpty();
        calls.Should().Be(0);
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Category", "Security")]
    public void Max_input_length_is_inclusive_and_applies_to_an_explicit_schema()
    {
        Field<string> text = null!;
        var set = Single(5, s => text = s.Key("T").Text());

        set.MaxInputLength.Should().Be(5);
        set.Parse("Tabcd").Get(text).Should().Be("abcd");
        set.Parse("Tabcde", "s").Diagnostics.Should().ContainSingle().Which.Code.Should().Be(DiagnosticCode.InputTooLong);
        var act = () => SchemaSet.Create().WithMaxInputLength(0);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [Trait("Category", "ValueTypes")]
    [Trait("Priority", "High")]
    [InlineData("M9999999999999999999999999999.55")]
    [InlineData("D9999999999999999999999999999.55")]
    [InlineData("D0.12345678901234567890123456789012345")]
    public void Number_that_decimal_would_round_is_invalid(string input)
    {
        var set = Single(s => { s.Key("M").Money(); s.Key("D").Decimal(); });

        var result = set.Parse(input);

        result.Commands.Should().BeEmpty();
        result.Diagnostics.Should().ContainSingle().Which.Code.Should().Be(DiagnosticCode.InvalidValue);
    }

    [Fact]
    [Trait("Category", "ValueTypes")]
    public void Number_with_28_digits_is_read_exactly()
    {
        Field<decimal> number = null!;
        var set = Single(s => number = s.Key("D").Decimal());

        set.Parse("D00099999999999999999999999999.55").Get(number).Should().Be(99999999999999999999999999.55m);
    }

    public sealed class Converted
    {
        public DateTime? Due { get; set; }
        public double Ratio { get; set; }
        public float Share { get; set; }
        public decimal Amount { get; set; }
    }

    [Theory]
    [Trait("Category", "Binding")]
    [Trait("Priority", "High")]
    [InlineData("D03.04.2026")]
    [InlineData("D03/04/2026")]
    [InlineData("D3.4")]
    [InlineData("R1e400")]
    [InlineData("RNaN")]
    [InlineData("S1e40")]
    [InlineData("D2026-04-03Z")]
    [InlineData("D2026-04-03T22:00:00+05:00")]
    [InlineData("R9007199254740993")]
    [InlineData("S16777217")]
    [InlineData("A1.234567890123456789012345678949")]
    [InlineData("A-1.234567890123456789012345678949")]
    public void Text_that_binding_would_change_does_not_bind(string input)
    {
        var result = ConvertedSet().Parse(input);
        result.IsComplete.Should().BeTrue();

        var act = () => result.Bind<Converted>();

        act.Should().Throw<InvalidOperationException>().WithMessage("Cannot bind field*");
    }

    [Fact]
    [Trait("Category", "Binding")]
    public void Text_with_an_iso_date_binds()
    {
        ConvertedSet().Parse("D2026-04-03").Bind<Converted>().Due.Should().Be(new DateTime(2026, 4, 3));
        ConvertedSet().Parse("D2026-04-03 10:30").Bind<Converted>().Due.Should().Be(new DateTime(2026, 4, 3, 10, 30, 0));
    }

    private static SchemaSet ConvertedSet() => Single(s =>
    {
        s.Key("D").Text().Named("Due");
        s.Key("R").Text().Named("Ratio");
        s.Key("S").Text().Named("Share");
        s.Key("A").Text().Named("Amount");
    });

    [Fact]
    [Trait("Category", "Binding")]
    public void Text_that_keeps_its_value_binds_to_a_number()
    {
        var form = ConvertedSet().Parse("R0.1#S16777216#A-1.234567890123456789012345678").Bind<Converted>();

        form.Ratio.Should().Be(0.1);
        form.Share.Should().Be(16777216f);
        form.Amount.Should().Be(-1.234567890123456789012345678m);
    }

    public struct StructForm
    {
        public string? Code { get; set; }
        public string? Note { get; set; }
    }

    [Fact]
    [Trait("Category", "Binding")]
    [Trait("Priority", "High")]
    public void Struct_target_is_filled()
    {
        var result = Single(s => s.Key("AK").Digits(11).Named("Code")).Parse("AK" + CODE);

        result.Bind<StructForm>().Code.Should().Be(CODE);
        result.BindTo(new StructForm { Note = "kept" }).Should().Be(new StructForm { Code = CODE, Note = "kept" });
    }

    [Theory(Timeout = 10_000)]
    [Trait("Category", "Parser")]
    [Trait("Category", "Performance")]
    [Trait("Priority", "High")]
    [InlineData("([a-z]+)+!", 60)]          // one match never ends
    [InlineData("[a-y]+[a-z]+[0-9]", 9_000)] // each match ends, but recovery repeats it at every position
    public async Task Slow_regex_is_stopped_and_reported(string pattern, int length)
    {
        Field<string> code = null!;
        var set = Single(s => { code = s.Key("AK").Digits(11); s.Pattern("Word").Regex(pattern); });

        var result = await Task.Run(() => set.Parse("AK" + CODE + " " + new string('a', length)), TestContext.Current.CancellationToken);

        result.Get(code).Should().Be(CODE);
        result.State.Should().Be(ParseState.Invalid);
    }

    [Fact]
    [Trait("Category", "Parser")]
    public void Slow_regex_in_a_keyed_field_explains_the_error()
    {
        var result = Single(s => s.Key("V").Regex("([a-z]+)+!")).Parse("V" + new string('z', 60));

        result.Diagnostics.Should().ContainSingle().Which.Detail.Should().Be("matching took too long");
    }

    [Fact(Timeout = 5_000)]
    [Trait("Category", "Parser")]
    [Trait("Category", "Performance")]
    public async Task Text_until_the_next_key_does_not_slow_down_with_many_keys()
    {
        // About 0.5 s here; comparing every key at every character took more than 10 s.
        var set = Single(s =>
        {
            s.Key("AK").Digits(11);
            for (var i = 0; i < 100; i++) s.Key("K" + i).Digits(3);
            s.Pattern("Name").Text().EndsAtNextKey().Validate(v => v.Length < 50, "too long");
        });

        var result = await Task.Run(() => set.Parse("AK!" + new string('z', 9_900)), TestContext.Current.CancellationToken);

        result.Commands.Should().ContainSingle().Which.Text.Should().HaveLength(49);
    }

    [Fact]
    [Trait("Category", "Schema")]
    public void Field_flags_follow_the_definition()
    {
        Field<string> plain = null!, many = null!, withDefault = null!, pattern = null!;
        Single(s =>
        {
            plain = s.Key("A").Text();
            many = s.Key("B").Text().Many();
            withDefault = s.Key("C").Text().Default("d").Required();
            pattern = s.Pattern("P").Regex("[0-9]");
        });

        (plain.IsKeyed, plain.IsMany, plain.HasDefault, plain.IsRequired).Should().Be((true, false, false, false));
        (many.IsMany, many.HasDefault).Should().Be((true, false));
        (withDefault.HasDefault, withDefault.IsRequired, withDefault.DefaultValue).Should().Be((true, true, "d"));
        pattern.IsKeyed.Should().BeFalse();
        pattern.ValueType.Should().Be(typeof(string));
    }

    private static (SchemaSet Set, Field<string> Ak, Field<string> Nr) PolicySet(int maxInputLength = 10_000)
    {
        Field<string> ak = null!, nr = null!;
        var set = Single(maxInputLength, s => { ak = s.Key("AK").Digits(11).Required(); nr = s.Key("NR").Text().Required(); });
        return (set, ak, nr);
    }
}
