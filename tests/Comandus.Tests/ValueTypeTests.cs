using System.Text.RegularExpressions;
using AutoFixture;
using NSubstitute;
using static Comandus.Tests.TestHelpers;

namespace Comandus.Tests;

public class DigitsTests
{
    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void Fixed_length_reads_exact_digits()
    {
        Field<string> ak = null!;
        var set = Single(s => ak = s.Key("AK").Digits(11));

        var result = set.Parse("AK" + CODE);

        result.IsComplete.Should().BeTrue();
        result.Get(ak).Should().Be(CODE);
        result.Commands.Should().ContainSingle().Which.ValueSpan.Should().Be(Span(2, 11));
    }

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void Fixed_length_too_short_at_end_is_incomplete()
    {
        Field<string> ak = null!;
        var set = Single(s => ak = s.Key("AK").Digits(11));

        var result = set.Parse("AK3710620700");

        result.State.Should().Be(ParseState.Incomplete);
        result.Diags().Should().Equal((DiagnosticCode.IncompleteValue, ParseState.Incomplete, Span(2, 10)));
        result.Diagnostics[0].Field.Should().BeSameAs(ak);
        result.Has(ak).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void Fixed_length_too_short_before_other_text_is_invalid()
    {
        var set = Single(s => s.Key("AK").Digits(11));

        var result = set.Parse("AK371X");

        result.State.Should().Be(ParseState.Invalid);
        result.Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(2, 4)));
        result.Diagnostics[0].Text.Should().Be("371X");
        result.Diagnostics[0].Message.Should().Contain("expected 11 digits, got 3");
        result.Diagnostics[0].Detail.Should().Be("expected 11 digits, got 3");
        result.Commands.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Fixed_length_leaves_extra_digits_unrecognized()
    {
        Field<string> ak = null!;
        var set = Single(s => ak = s.Key("AK").Digits(11));

        var result = set.Parse("AK" + CODE + "1");

        result.Get(ak).Should().Be(CODE);
        result.Diags().Should().Equal((DiagnosticCode.Unrecognized, ParseState.Invalid, Span(13, 1)));
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData("K123", "123")]
    [InlineData("K1234", "1234")]
    [InlineData("K12345", "12345")]
    public void Range_reads_from_min_to_max_digits(string input, string expected)
    {
        Field<string> k = null!;
        var set = Single(s => k = s.Key("K").Digits(3, 5));

        var result = set.Parse(input);

        result.IsComplete.Should().BeTrue();
        result.Get(k).Should().Be(expected);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Range_stops_at_max_digits()
    {
        Field<string> k = null!;
        var set = Single(s => k = s.Key("K").Digits(3, 5));

        var result = set.Parse("K123456");

        result.Get(k).Should().Be("12345");
        result.Diags().Should().Equal((DiagnosticCode.Unrecognized, ParseState.Invalid, Span(6, 1)));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Range_below_min_is_incomplete_at_end_and_invalid_otherwise()
    {
        var set = Single(s => { s.Key("K").Digits(3, 5); s.Key("NR").Text(); });

        set.Parse("K12").Diags().Should().Equal((DiagnosticCode.IncompleteValue, ParseState.Incomplete, Span(1, 2)));

        var invalid = set.Parse("K12NRX");
        invalid.Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(1, 2)));
        invalid.Diagnostics[0].Message.Should().Contain("expected at least 3 digits, got 2");
        invalid.Commands.Should().ContainSingle().Which.Value.Should().Be("X");
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Greedy_reads_all_digits_and_keeps_leading_zeros()
    {
        Field<string> k = null!;
        var set = Single(s => k = s.Key("K").Digits());

        set.Parse("K000123").Get(k).Should().Be("000123");
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData(0)]
    [InlineData(-1)]
    public void Non_positive_length_throws(int length)
    {
        var act = () => Single(s => s.Key("K").Digits(length));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Range_with_max_below_min_throws()
    {
        var act = () => Single(s => s.Key("K").Digits(5, 3));

        act.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("max");
    }
}

public class NumberTests
{
    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void Integer_reads_any_non_negative_number()
    {
        var value = new Fixture().Create<uint>();
        Field<long> n = null!;
        var set = Single(s => n = s.Key("N").Integer());

        set.Parse("N" + value).Get(n).Should().Be(value);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Integer_ignores_leading_zeros()
    {
        Field<long> n = null!;
        var set = Single(s => n = s.Key("N").Integer());

        set.Parse("N007").Get(n).Should().Be(7L);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Integer_too_large_is_invalid()
    {
        var set = Single(s => s.Key("N").Integer());

        var result = set.Parse("N99999999999999999999");

        result.Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(1, 20)));
        result.Diagnostics[0].Message.Should().Contain("number is too large");
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Integer_without_digits_is_invalid()
    {
        var set = Single(s => s.Key("N").Integer());

        var result = set.Parse("NX");

        result.Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(1, 1)));
        result.Diagnostics[0].Message.Should().Contain("expected a number");
    }

    [Theory]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    [InlineData("D12.5", 12.5)]
    [InlineData("D12,5", 12.5)]
    [InlineData("D7", 7)]
    [InlineData("D0.05", 0.05)]
    public void Decimal_accepts_dot_or_comma(string input, double expected)
    {
        Field<decimal> d = null!;
        var set = Single(s => d = s.Key("D").Decimal());

        var result = set.Parse(input);

        result.IsComplete.Should().BeTrue();
        result.Get(d).Should().Be((decimal)expected);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Decimal_with_trailing_separator_is_incomplete()
    {
        var set = Single(s => s.Key("D").Decimal());

        set.Parse("D12.").Diags().Should().Equal((DiagnosticCode.IncompleteValue, ParseState.Incomplete, Span(1, 3)));
    }
}

public class MoneyTests
{
    private static readonly Dictionary<string, string> SUFFIXES = new() { ["E"] = "EUR", ["USD"] = "USD" };

    private static (SchemaSet Set, Field<Money> Sum) Build(string defaultCurrency = "GBP", int minorDigits = 2)
    {
        Field<Money> sum = null!;
        var set = Single(s => sum = s.Key("SUM").Money(defaultCurrency, SUFFIXES, minorDigits));
        return (set, sum);
    }

    [Theory]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    [InlineData("SUM10000", 100, "GBP")]
    [InlineData("SUM10050", 100.50, "GBP")]
    [InlineData("SUM10000E", 100, "EUR")]
    [InlineData("SUM10000e", 100, "EUR")]
    [InlineData("SUM100.50USD", 100.50, "USD")]
    [InlineData("SUM100,5", 100.5, "GBP")]
    [InlineData("SUM7", 0.07, "GBP")]
    public void Digits_are_minor_units_and_fraction_means_major_units(string input, double amount, string currency)
    {
        var (set, sum) = Build();

        var result = set.Parse(input);

        result.IsComplete.Should().BeTrue();
        result.Get(sum).Should().Be(new Money((decimal)amount, currency));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Default_currency_is_eur_when_not_given()
    {
        Field<Money> sum = null!;
        var set = Single(s => sum = s.Key("SUM").Money());

        set.Parse("SUM10000").Get(sum).Should().Be(new Money(100m, "EUR"));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Minor_digits_zero_reads_whole_units()
    {
        var (set, sum) = Build(minorDigits: 0);

        set.Parse("SUM100").Get(sum).Amount.Should().Be(100m);
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData("SUM10000US")]
    [InlineData("SUM100.")]
    public void Unfinished_suffix_or_fraction_is_incomplete(string input)
    {
        var (set, _) = Build();

        set.Parse(input).Diags().Should().Equal((DiagnosticCode.IncompleteValue, ParseState.Incomplete, Span(3, input.Length - 3)));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Without_digits_is_invalid()
    {
        var (set, _) = Build();

        var result = set.Parse("SUMX");

        result.Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(3, 1)));
        result.Diagnostics[0].Message.Should().Contain("expected an amount");
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Money_formats_and_compares_by_amount_and_currency()
    {
        new Money(100m, "EUR").ToString().Should().Be("100.00 EUR");
        new Money(100.5m, "EUR").Should().Be(new Money(100.50m, "EUR"));
        (new Money(1m, "EUR") != new Money(1m, "USD")).Should().BeTrue();
    }
}

public class TextTests
{
    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void Text_runs_to_end_of_input()
    {
        Field<string> nr = null!;
        var set = Single(s => nr = s.Key("NR").Text());

        set.Parse("NRGGG123").Get(nr).Should().Be("GGG123");
    }

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void Text_ends_at_separator_and_double_separator_is_literal()
    {
        Field<string> nr = null!;
        Field<string> ak = null!;
        var set = Single(s => { nr = s.Key("NR").Text(); ak = s.Key("AK").Digits(11); });

        var result = set.Parse("NRab##cd#AK" + CODE);

        result.IsComplete.Should().BeTrue();
        result.Get(nr).Should().Be("ab#cd");
        result.Get(ak).Should().Be(CODE);
        result.Commands[0].Text.Should().Be("ab##cd");
        result.Commands[0].ValueSpan.Should().Be(Span(2, 6));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Text_keeps_inner_spaces_and_drops_trailing_ones()
    {
        Field<string> nr = null!;
        var set = Single(s => { nr = s.Key("NR").Text(); s.Key("AK").Digits(11); });

        var result = set.Parse("NRGGG 123   #AK" + CODE);

        result.Get(nr).Should().Be("GGG 123");
        result.Commands[0].ValueSpan.Should().Be(Span(2, 7));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Literal_separator_after_space_is_kept()
    {
        Field<string> nr = null!;
        var set = Single(s => nr = s.Key("NR").Text());

        set.Parse("NRa ##  ").Get(nr).Should().Be("a #");
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Empty_text_before_separator_is_missing_value()
    {
        Field<string> ak = null!;
        var set = Single(s => { s.Key("NR").Text(); ak = s.Key("AK").Digits(11); });

        var result = set.Parse("NR#AK" + CODE);

        result.Diags().Should().Equal((DiagnosticCode.MissingValue, ParseState.Invalid, Span(0, 2)));
        result.Get(ak).Should().Be(CODE);
    }

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void Text_without_EndsAtNextKey_swallows_keys()
    {
        Field<string> sn = null!;
        var set = Single(s => { sn = s.Key("SN").Text(); s.Key("AK").Digits(11); });

        set.Parse("SNfooAK" + CODE).Get(sn).Should().Be("fooAK" + CODE);
    }

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void EndsAtNextKey_stops_text_at_a_key()
    {
        Field<string> sn = null!;
        Field<string> ak = null!;
        var set = Single(s => { sn = s.Key("SN").Text().EndsAtNextKey(); ak = s.Key("AK").Digits(11); });

        var result = set.Parse("SNfoo AK" + CODE);

        result.IsComplete.Should().BeTrue();
        result.Get(sn).Should().Be("foo");
        result.Get(ak).Should().Be(CODE);
        sn.UntilNextKey.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void EndsAtNextKey_on_non_text_field_throws()
    {
        var act = () => Single(s => s.Key("AK").Digits(11).EndsAtNextKey());

        act.Should().Throw<InvalidOperationException>().WithMessage("*only text fields*");
    }
}

public class RegexTests
{
    private const string PLATE = "[A-Z]{3}[0-9]{3}";

    [Fact]
    [Trait("Category", "Unit")]
    public void Keyed_regex_reads_match()
    {
        Field<string> rk = null!;
        var set = Single(s => rk = s.Key("RK").Regex("R[0-9]"));

        set.Parse("RKR1").Get(rk).Should().Be("R1");
        set.Parse("RKX1").Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(2, 2)));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Regex_with_converter_returns_typed_value()
    {
        Field<int> year = null!;
        var set = Single(s => year = s.Key("Y").Regex(@"(\d{4})", m => int.Parse(m.Groups[1].Value)));

        set.Parse("Y2026").Get(year).Should().Be(2026);
    }

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void Partial_regex_without_prefix_predicate_is_invalid()
    {
        var set = Single(s => { s.Key("AK").Digits(11); s.Pattern("Plate").Regex(PLATE); });

        var result = set.Parse("GGG12");

        result.Diags().Should().Equal((DiagnosticCode.Unrecognized, ParseState.Invalid, Span(0, 5)));
    }

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void Partial_regex_with_prefix_predicate_is_incomplete()
    {
        Field<string> plate = null!;
        var set = Single(s =>
        {
            s.Key("AK").Digits(11);
            plate = s.Pattern("Plate").Regex(PLATE, isPrefix: t => Regex.IsMatch(t, "^[A-Z]{0,3}[0-9]{0,2}$"));
        });

        var result = set.Parse("GGG12");

        result.Diags().Should().Equal((DiagnosticCode.IncompleteValue, ParseState.Incomplete, Span(0, 5)));
        result.Diagnostics[0].Field.Should().BeSameAs(plate);
        set.Parse("GGG123").Get(plate).Should().Be("GGG123");
    }
}

public class LookupTests
{
    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void Lookup_prefers_longest_code_case_insensitive()
    {
        Field<int> tp = null!;
        var set = Single(s => tp = s.Key("TP").Lookup(("V", 1), ("VCA", 2)));

        set.Parse("TPvca").Get(tp).Should().Be(2);
        set.Parse("TPV").Get(tp).Should().Be(1);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Prefix_of_a_code_at_end_is_incomplete()
    {
        var set = Single(s => s.Key("TP").Lookup(("VCA", 1), ("KAS", 2)));

        set.Parse("TPVC").Diags().Should().Equal((DiagnosticCode.IncompleteValue, ParseState.Incomplete, Span(2, 2)));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Prefix_of_longer_code_is_incomplete_even_when_shorter_code_matches()
    {
        var set = Single(s => s.Key("TP").Lookup(("V", 1), ("VCA", 2)));

        set.Parse("TPVC").State.Should().Be(ParseState.Incomplete);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Unknown_code_is_invalid_and_lists_codes()
    {
        var set = Single(s => s.Key("TP").Lookup(("VCA", 1), ("KAS", 2)));

        var result = set.Parse("TPX");

        result.Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(2, 1)));
        result.Diagnostics[0].Message.Should().Contain("VCA, KAS");
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Lookup_rejects_duplicate_and_empty_codes()
    {
        ((Action)(() => Single(s => s.Key("TP").Lookup(("A", 1), ("a", 2))))).Should().Throw<ArgumentException>().WithMessage("*Duplicate lookup code*");
        ((Action)(() => Single(s => s.Key("TP").Lookup(("", 1))))).Should().Throw<ArgumentException>();
        ((Action)(() => Single(s => s.Key("TP").Lookup<int>()))).Should().Throw<ArgumentException>();
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData("RKR1", Risk.R1)]
    [InlineData("RKkasko", Risk.Kasko)]
    [InlineData("RKr2", Risk.R2)]
    public void Enum_reads_member_name_case_insensitive(string input, Risk expected)
    {
        Field<Risk> rk = null!;
        var set = Single(s => rk = s.Key("RK").Enum<Risk>());

        set.Parse(input).Get(rk).Should().Be(expected);
    }

    public enum Aliased
    {
        One = 1,
        Uno = 1,
        Two = 2,
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Enum_with_aliased_members_accepts_every_name()
    {
        Field<Aliased> f = null!;
        var set = Single(s => f = s.Key("X").Enum<Aliased>());

        set.Parse("XUno").Get(f).Should().Be(Aliased.One);
        set.Parse("XOne").Get(f).Should().Be(Aliased.One);
    }
}

public class CustomMatcherTests
{
    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void Custom_matcher_gets_context_and_its_value_is_used()
    {
        var matcher = Substitute.For<ValueMatcher<int>>();
        matcher(Arg.Any<ValueContext>()).Returns(ValueMatch<int>.Complete(2, 42));
        Field<int> x = null!;
        var set = SchemaSet.Create().WithSeparator(';').Schema("s", s => x = s.Key("X").Custom(matcher)).Build();

        var result = set.Parse("X  ab");

        result.Get(x).Should().Be(42);
        result.Commands[0].ValueSpan.Should().Be(Span(3, 2));
        matcher.Received(1).Invoke(Arg.Is<ValueContext>(c => c.Start == 3 && c.Input == "X  ab" && c.Separator == ';' && c.Rest == "ab" && c.Remaining == 2));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Custom_incomplete_before_more_input_becomes_invalid()
    {
        Field<bool> yn = null!;
        ValueMatcher<bool> matcher = ctx => ctx.Rest.StartsWith("Y") ? ValueMatch<bool>.Complete(1, true)
            : ctx.Rest.StartsWith("?") ? ValueMatch<bool>.Incomplete(1)
            : ValueMatch<bool>.Invalid(0, "Y only");
        var set = Single(s => { yn = s.Key("Q").Custom(matcher); s.Key("NR").Text(); });

        set.Parse("QY").Get(yn).Should().BeTrue();
        set.Parse("Q?").Diags().Should().Equal((DiagnosticCode.IncompleteValue, ParseState.Incomplete, Span(1, 1)));
        set.Parse("Q?NRA").Diags().Should().Equal((DiagnosticCode.InvalidValue, ParseState.Invalid, Span(1, 1)));
    }
}
