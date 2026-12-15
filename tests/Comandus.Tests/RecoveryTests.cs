using NSubstitute;
using static Comandus.Tests.TestHelpers;

namespace Comandus.Tests;

public class RecoveryTests
{
    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Invalid_value_span_excludes_trailing_whitespace()
    {
        Field<string> nr = null!;
        var set = Single(s => { s.Key("AK").Digits(11); nr = s.Key("NR").Text(); });

        var result = set.Parse("AK371X NRGGG123");

        result.Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(2, 4)));
        result.Diagnostics[0].Text.Should().Be("371X");
        result.Tokens.Should().Contain(t => t.Kind == TokenKind.Value && t.State == ParseState.Invalid && t.Span == Span(2, 4));
        result.Get(nr).Should().Be("GGG123");
    }

    [Fact]
    [Trait("Category", "Parser")]
    public void Unrecognized_span_excludes_trailing_whitespace()
    {
        Field<string> nr = null!;
        var set = Single(s => { s.Key("AK").Digits(11); nr = s.Key("NR").Text(); });

        var result = set.Parse("AK" + CODE + "XYZ  NRGGG123");

        result.Diags().Should().Equal((DiagnosticCode.Unrecognized, ParseState.Invalid, Span(13, 3)));
        result.Diagnostics[0].Text.Should().Be("XYZ");
        result.Get(nr).Should().Be("GGG123");
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Recovery_does_not_stop_at_a_key_whose_value_is_invalid()
    {
        Field<string> t = null!;
        var set = Single(s => { s.Key("SN").Digits(3); t = s.Key("T").Digits(); });

        var result = set.Parse("SNXYtemp");

        result.Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(2, 6)));
        result.Diagnostics[0].Text.Should().Be("XYtemp");
        result.Has(t).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Recovery_stops_at_a_key_with_a_valid_value()
    {
        Field<string> t = null!;
        var set = Single(s => { s.Key("SN").Digits(3); t = s.Key("T").Digits(); });

        var result = set.Parse("SNXYT12");

        result.Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(2, 2)));
        result.Get(t).Should().Be("12");
    }

    [Fact]
    [Trait("Category", "Parser")]
    public void Recovery_stops_at_a_key_at_the_end_of_input()
    {
        Field<string> t = null!;
        var set = Single(s => { s.Key("SN").Digits(3); t = s.Key("T").Digits(); });

        var result = set.Parse("SNXYT");

        result.Diags().Should().Equal(
            (DiagnosticCode.InvalidValue, ParseState.Invalid, Span(2, 2)),
            (DiagnosticCode.MissingValue, ParseState.Incomplete, Span(4, 1)));
        result.Diagnostics[1].Field.Should().BeSameAs(t);
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Throwing_converter_becomes_invalid_value_with_detail()
    {
        Field<int> y = null!;
        var set = Single(s => { y = s.Key("Y").Regex<int>(@"\d+", _ => throw new FormatException("bad year")); s.Key("NR").Text(); });

        var result = set.Parse("Y2026#NRGGG123");

        result.Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(1, 4)));
        result.Diagnostics[0].Field.Should().BeSameAs(y);
        result.Diagnostics[0].Detail.Should().Be("bad year");
        result.Diagnostics[0].Message.Should().Contain("bad year");
        result.Commands.Should().ContainSingle().Which.Value.Should().Be("GGG123");
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Throwing_custom_matcher_does_not_escape_parse()
    {
        var set = Single(s => s.Key("X").Custom<int>(_ => throw new InvalidOperationException("boom")));

        var result = set.Parse("Xabc");

        result.Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(1, 3)));
        result.Diagnostics[0].Detail.Should().Be("boom");
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Detail_holds_the_matcher_error()
    {
        var set = Single(s => { s.Key("AK").Digits(11); s.Key("NR").Text(); });

        var result = set.Parse("AK371X#NR?");

        result.Diagnostics.Should().ContainSingle().Which.Detail.Should().Be("expected 11 digits, got 3");
        set.Parse("AK" + CODE + "XYZ").Diagnostics.Should().ContainSingle().Which.Detail.Should().BeNull();
    }

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void ReadText_from_counts_length_from_start()
    {
        // Matcher: one-letter code, then free text.
        Field<string> x = null!;
        var set = Single(s =>
        {
            x = s.Key("X").Custom(ctx =>
            {
                var text = ctx.ReadText(ctx.Start + 1, out var length);
                return ValueMatch<string>.Complete(length, ctx.Input[ctx.Start] + ":" + text);
            });
            s.Key("NR").Text();
        });

        var result = set.Parse("XAhello a##b  #NRGGG123");

        result.Get(x).Should().Be("A:hello a#b");
        result.Commands[0].ValueSpan.Should().Be(Span(1, 11));
        result.Commands[1].Value.Should().Be("GGG123");
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void ReadText_from_before_start_is_rejected()
    {
        var set = Single(s => s.Key("X").Custom(ctx => ValueMatch<string>.Complete(1, ctx.ReadText(ctx.Start - 1, out _))));

        var result = set.Parse("Xabc");

        result.Diagnostics.Should().ContainSingle().Which.Code.Should().Be(DiagnosticCode.InvalidValue);
        result.Diagnostics[0].Detail.Should().Contain("from");
    }
}

public class ValidateAndPatternRecoveryTests
{
    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Failed_validation_is_invalid_value_with_detail()
    {
        Field<string> ak = null!;
        var set = Single(s => ak = s.Key("AK").Digits(11).Validate(c => c.EndsWith("5"), "bad checksum"));

        set.Parse("AK" + CODE).Get(ak).Should().Be(CODE);

        var result = set.Parse("AK" + CODE_2);
        result.Has(ak).Should().BeFalse();
        result.Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(2, 11)));
        result.Diagnostics[0].Detail.Should().Be("bad checksum");
        result.Diagnostics[0].Field.Should().BeSameAs(ak);
    }

    [Fact]
    [Trait("Category", "Parser")]
    public void Validate_after_build_throws()
    {
        var builder = SchemaSet.Create();
        var field = builder.Schema("s").Key("AK").Digits(11);
        builder.Build();

        var act = () => field.Validate(_ => true, "x");

        act.Should().Throw<InvalidOperationException>().WithMessage("*cannot change after the schema set is built*");
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Pattern_value_rejected_by_validation_is_invalid_value_for_that_field()
    {
        Field<string> code = null!;
        var set = Single(s => { s.Key("NR").Text(); code = s.Pattern("Code").Digits(11).Validate(c => c.EndsWith("5"), "bad checksum"); });

        var result = set.Parse(CODE_2 + "#NRGGG123");

        result.Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(0, 11)));
        result.Diagnostics[0].Field.Should().BeSameAs(code);
        result.Diagnostics[0].Detail.Should().Be("bad checksum");
        result.Commands.Should().ContainSingle().Which.Value.Should().Be("GGG123");
    }

    [Fact]
    [Trait("Category", "Parser")]
    public void Equally_long_invalid_patterns_stay_unrecognized()
    {
        var set = Single(s =>
        {
            s.Pattern("A").Digits(11).Validate(_ => false, "a");
            s.Pattern("B").Digits(11).Validate(_ => false, "b");
        });

        set.Parse(CODE).Diags().Should().Equal((DiagnosticCode.Unrecognized, ParseState.Invalid, Span(0, 11)));
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Recovery_stops_at_a_complete_pattern_value()
    {
        Field<string> code = null!;
        var set = Single(s => { s.Key("TP").Lookup(("VCA", 1)); code = s.Pattern("Code").Digits(11); });

        var result = set.Parse("TPXX37106207008");

        result.Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(2, 2)));
        result.Get(code).Should().Be("37106207008");
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Recovery_stops_at_a_key_being_typed_after_whitespace()
    {
        var set = Single(s => { s.Key("NR").Digits(); s.Key("TP").Lookup(("VCA", 1)); });

        var result = set.Parse("NRAB1234 T");

        result.Diags().Should().Equal(
            (DiagnosticCode.InvalidValue, ParseState.Invalid, Span(2, 6)),
            (DiagnosticCode.IncompleteKey, ParseState.Incomplete, Span(9, 1)));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Regex_prefix_predicate_gets_rest_without_trailing_whitespace()
    {
        var isPrefix = Substitute.For<Func<string, bool>>();
        isPrefix(Arg.Any<string>()).Returns(true);
        var set = Single(s => { s.Key("AK").Digits(11); s.Pattern("Plate").Regex("[A-Z]{3}[0-9]{3}", isPrefix: isPrefix); });

        var result = set.Parse("GGG12  ");

        result.Diags().Should().Equal((DiagnosticCode.IncompleteValue, ParseState.Incomplete, Span(0, 5)));
        isPrefix.Received().Invoke("GGG12");
        isPrefix.DidNotReceive().Invoke("GGG12  ");
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Regex_prefix_predicate_never_gets_a_long_rest()
    {
        var lengths = new List<int>();
        var set = Single(20_000, s => { s.Key("AK").Digits(11); s.Pattern("Plate").Regex("[A-Z]{3}[0-9]{3}", isPrefix: t => { lengths.Add(t.Length); return t.Length < 6; }); });

        var result = set.Parse("AK" + CODE + " " + new string('!', 10_000) + "#GGG12");

        result.Diags().Last().Code.Should().Be(DiagnosticCode.IncompleteValue);
        lengths.Should().NotBeEmpty().And.NotContain(n => n >= Matchers.MAX_PREFIX_LENGTH);
    }
}
