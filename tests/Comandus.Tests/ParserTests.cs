using System.Text.RegularExpressions;
using AutoFixture;
using static Comandus.Tests.TestHelpers;

namespace Comandus.Tests;

public class ParserTests
{
    private const string PLATE = "[A-Z]{3}[0-9]{3}";

    private static (SchemaSet Set, Field<string> Ak, Field<string> Nr) Policy()
    {
        Field<string> ak = null!;
        Field<string> nr = null!;
        var set = Single(s =>
        {
            ak = s.Key("AK").Digits(11).Named("PersonalCode").Required();
            nr = s.Key("NR").Text();
        });
        return (set, ak, nr);
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Parses_keyed_fields()
    {
        var (set, ak, nr) = Policy();

        var result = set.Parse("AK" + CODE + "NRGGG123");

        result.IsComplete.Should().BeTrue();
        result.Diagnostics.Should().BeEmpty();
        result.Get(ak).Should().Be(CODE);
        result.Get(nr).Should().Be("GGG123");
        result.Commands.Select(c => c.Field).Should().Equal(ak, nr);
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Keys_are_case_insensitive_and_values_keep_case()
    {
        var (set, ak, nr) = Policy();

        var result = set.Parse("ak" + CODE + "nrGgg123");

        result.IsComplete.Should().BeTrue();
        result.Get(ak).Should().Be(CODE);
        result.Get(nr).Should().Be("Ggg123");
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Whitespace_between_tokens_is_ignored()
    {
        var (set, ak, nr) = Policy();

        var result = set.Parse("  AK " + CODE + "  NR GGG123 ");

        result.IsComplete.Should().BeTrue();
        result.Get(ak).Should().Be(CODE);
        result.Get(nr).Should().Be("GGG123");
        result.Commands[0].Span.Should().Be(Span(2, 14));
        result.Commands[0].ValueSpan.Should().Be(Span(5, 11));
        result.Commands[1].ValueSpan.Should().Be(Span(21, 6));
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Longest_key_wins_and_prefix_is_warned()
    {
        Field<string> a = null!;
        Field<string> ak = null!;
        var set = Single(s => { a = s.Key("A").Text(); ak = s.Key("AK").Digits(11); });

        var result = set.Parse("AK" + CODE);

        result.Get(ak).Should().Be(CODE);
        result.Has(a).Should().BeFalse();
        set.Warnings.Should().ContainSingle().Which.Should().Contain("key 'A' is a prefix of key 'AK'");
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Pattern_fields_are_recognized_without_a_key()
    {
        Field<string> ak = null!;
        Field<string> plate = null!;
        var set = Single(s => { ak = s.Key("AK").Digits(11); plate = s.Pattern("Plate").Regex(PLATE); });

        var result = set.Parse("GGG123 AK" + CODE);

        result.IsComplete.Should().BeTrue();
        result.Get(plate).Should().Be("GGG123");
        result.Get(ak).Should().Be(CODE);
        result.Commands[0].Span.Should().Be(Span(0, 6));
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Input_matching_several_patterns_is_ambiguous()
    {
        var set = Single(s => { s.Pattern("Plate").Regex(PLATE); s.Pattern("Code").Regex("[A-Z]{2,3}[0-9]{2,3}"); });

        var result = set.Parse("GGG123");

        result.Commands.Should().BeEmpty();
        result.Diags().Should().Equal((DiagnosticCode.Ambiguous, ParseState.Invalid, Span(0, 6)));
        result.Diagnostics[0].Message.Should().Contain("Plate, Code");
        result.Toks().Should().Equal((TokenKind.Value, Span(0, 6), ParseState.Invalid));
        result.Tokens[0].Field.Should().BeNull();
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Invalid_key_value_falls_back_to_a_pattern()
    {
        Field<string> r = null!;
        Field<string> plate = null!;
        var set = Single(s => { r = s.Key("R").Digits(2); plate = s.Pattern("Plate").Regex(PLATE); });

        var fallback = set.Parse("RRR123");
        fallback.IsComplete.Should().BeTrue();
        fallback.Get(plate).Should().Be("RRR123");
        fallback.Has(r).Should().BeFalse();

        set.Parse("R12").Get(r).Should().Be("12");
    }

    [Fact]
    [Trait("Category", "Parser")]
    public void Key_looking_start_of_an_unfinished_pattern_is_incomplete()
    {
        Field<string> plate = null!;
        var set = Single(s =>
        {
            s.Key("R").Digits(2);
            plate = s.Pattern("Plate").Regex(PLATE, isPrefix: t => Regex.IsMatch(t, "^[A-Z]{0,3}[0-9]{0,2}$"));
        });

        var result = set.Parse("RRR12");

        result.State.Should().Be(ParseState.Incomplete);
        result.Diagnostics.Should().ContainSingle().Which.Field.Should().BeSameAs(plate);
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Unrecognized_input_is_skipped_to_the_next_separator()
    {
        var (set, ak, nr) = Policy();

        var result = set.Parse("AK" + CODE + "XYZ#NRGGG123");

        result.Get(ak).Should().Be(CODE);
        result.Get(nr).Should().Be("GGG123");
        result.Diags().Should().Equal((DiagnosticCode.Unrecognized, ParseState.Invalid, Span(13, 3)));
        result.Diagnostics[0].Text.Should().Be("XYZ");
        result.Tokens.Should().ContainSingle(t => t.Kind == TokenKind.Unrecognized).Which.Span.Should().Be(Span(13, 3));
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Unrecognized_input_is_skipped_to_the_next_key()
    {
        var (set, _, nr) = Policy();

        var result = set.Parse("XYZNRGGG123#AK" + CODE);

        result.Get(nr).Should().Be("GGG123");
        result.Diags().Should().Equal((DiagnosticCode.Unrecognized, ParseState.Invalid, Span(0, 3)));
        result.Diagnostics[0].Message.Should().Be("Unrecognized input 'XYZ'.");
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Start_of_a_key_at_the_end_is_an_incomplete_key()
    {
        var (set, ak, _) = Policy();

        var result = set.Parse("AK" + CODE + "n");

        result.Get(ak).Should().Be(CODE);
        result.Diags().Should().Equal((DiagnosticCode.IncompleteKey, ParseState.Incomplete, Span(13, 1)));
        result.Tokens.Last().Kind.Should().Be(TokenKind.Key);
        result.Tokens.Last().State.Should().Be(ParseState.Incomplete);
        result.Tokens.Last().Field.Should().BeNull();
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Key_without_value_at_end_is_missing_value_not_missing_field()
    {
        var (set, ak, _) = Policy();

        var result = set.Parse("AK ");

        result.Diags().Should().Equal((DiagnosticCode.MissingValue, ParseState.Incomplete, Span(0, 2)));
        result.Diagnostics[0].Field.Should().BeSameAs(ak);
        result.Toks().Should().Equal((TokenKind.Key, Span(0, 2), ParseState.Complete));
    }

    [Fact]
    [Trait("Category", "Parser")]
    public void Key_followed_by_another_key_is_missing_value()
    {
        var (set, ak, nr) = Policy();

        var result = set.Parse("AKNRGGG123");

        result.Diags().Should().Equal((DiagnosticCode.MissingValue, ParseState.Invalid, Span(0, 2)));
        result.Diagnostics[0].Field.Should().BeSameAs(ak);
        result.Get(nr).Should().Be("GGG123");
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Repeated_single_field_is_duplicate_and_first_value_kept()
    {
        var (set, ak, _) = Policy();

        var result = set.Parse("AK" + CODE + "AK" + CODE_2);

        result.Diags().Should().Equal((DiagnosticCode.Duplicate, ParseState.Invalid, Span(13, 13)));
        result.GetAll(ak).Should().Equal(CODE);
        result.Tokens.Last().State.Should().Be(ParseState.Invalid);
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Many_field_collects_every_value_in_order()
    {
        Field<Risk> rk = null!;
        var set = Single(s => rk = s.Key("RK").Enum<Risk>().Many());

        var result = set.Parse("RKR1 RKkasko RKR1");

        result.IsComplete.Should().BeTrue();
        result.GetAll(rk).Should().Equal(Risk.R1, Risk.Kasko, Risk.R1);
        result.Get(rk).Should().Be(Risk.R1);
        result.AvailableFields.Should().Contain(rk);
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Absent_required_field_is_missing()
    {
        var (set, ak, _) = Policy();

        var result = set.Parse("NRGGG123");

        result.State.Should().Be(ParseState.Incomplete);
        result.Diags().Should().Equal((DiagnosticCode.Missing, ParseState.Incomplete, Span(8, 0)));
        result.Diagnostics[0].Field.Should().BeSameAs(ak);
        result.Diagnostics[0].Message.Should().Be("Required field 'PersonalCode (AK)' is missing.");
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Default_satisfies_required_and_is_returned()
    {
        Field<string> cur = null!;
        var set = Single(s => { cur = s.Key("CUR").Text().Default("EUR").Required(); s.Key("NR").Text(); });

        var absent = set.Parse("NRGGG123");
        absent.IsComplete.Should().BeTrue();
        absent.Has(cur).Should().BeFalse();
        absent.Get(cur).Should().Be("EUR");
        absent.TryGet(cur, out var value).Should().BeTrue();
        value.Should().Be("EUR");
        absent.GetAll(cur).Should().Equal("EUR");

        set.Parse("CURUSD").Get(cur).Should().Be("USD");
    }

    [Fact]
    [Trait("Category", "Parser")]
    [Trait("Priority", "High")]
    public void Bad_input_never_throws()
    {
        var (set, _, _) = Policy();

        foreach (var input in new Fixture().CreateMany<Guid>(20).Select(g => g.ToString()))
        {
            var result = set.Parse(input);
            result.Input.Should().Be(input);
            result.State.Should().Be(ParseState.Invalid);
            result.Commands.Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("Category", "Parser")]
    public void Null_input_throws()
    {
        var (set, _, _) = Policy();

        var act = () => set.Parse(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
