using static Comandus.Tests.TestHelpers;

namespace Comandus.Tests;

public class ResultTests
{
    private static (SchemaSet Set, Field<string> Ak, Field<string> Nr, Field<long> Cnt, Field<Risk> Rk) Build()
    {
        Field<string> ak = null!;
        Field<string> nr = null!;
        Field<long> cnt = null!;
        Field<Risk> rk = null!;
        var set = Single(s =>
        {
            ak = s.Key("AK").Digits(11).Named("PersonalCode");
            nr = s.Key("NR").Text();
            cnt = s.Key("CNT").Integer().Default(1);
            rk = s.Key("RK").Enum<Risk>().Many();
        });
        return (set, ak, nr, cnt, rk);
    }

    [Fact]
    [Trait("Category", "Result")]
    [Trait("Priority", "High")]
    public void Tokens_cover_keys_and_values_with_spans()
    {
        var (set, ak, nr, _, _) = Build();

        var result = set.Parse("AK" + CODE + "NRGGG123");

        result.Toks().Should().Equal(
            (TokenKind.Key, Span(0, 2), ParseState.Complete),
            (TokenKind.Value, Span(2, 11), ParseState.Complete),
            (TokenKind.Key, Span(13, 2), ParseState.Complete),
            (TokenKind.Value, Span(15, 6), ParseState.Complete));
        result.Tokens.Select(t => t.Field).Should().Equal(ak, ak, nr, nr);
        result.Tokens.Select(t => t.Text).Should().Equal("AK", CODE, "NR", "GGG123");
        result.Commands[1].Span.Should().Be(Span(13, 8));
        result.Commands[1].Name.Should().Be("NR");
        result.Commands[0].Name.Should().Be("PersonalCode");
        result.Commands[0].Key.Should().Be("AK");
    }

    [Fact]
    [Trait("Category", "Result")]
    [Trait("Priority", "High")]
    public void Available_fields_exclude_given_single_fields()
    {
        var (set, ak, nr, cnt, rk) = Build();

        set.Parse("").AvailableFields.Should().Equal(ak, nr, cnt, rk);
        set.Parse("AK" + CODE + "RKR1").AvailableFields.Should().Equal(nr, cnt, rk);
    }

    [Fact]
    [Trait("Category", "Result")]
    [Trait("Priority", "High")]
    public void Get_and_TryGet_distinguish_typed_default_and_absent()
    {
        var (set, ak, nr, cnt, _) = Build();

        var result = set.Parse("AK" + CODE + "CNT5");

        result.Get(ak).Should().Be(CODE);
        result.Get(cnt).Should().Be(5);
        result.TryGet(nr, out var plate).Should().BeFalse();
        plate.Should().BeNull();
        result.Get(nr).Should().BeNull();

        set.Parse("AK" + CODE).Get(cnt).Should().Be(1);
    }

    [Fact]
    [Trait("Category", "Result")]
    public void Default_of_a_field_from_another_schema_is_not_returned()
    {
        Field<long> foreign = null!;
        var set = SchemaSet.Create()
            .Schema("a", s => s.Key("A").Text())
            .Schema("b", s => foreign = s.Key("B").Integer().Default(9))
            .Build();

        var result = set.Parse("Ax");

        result.TryGet(foreign, out _).Should().BeFalse();
        result.GetAll(foreign).Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "Result")]
    [Trait("Priority", "High")]
    public void Indexer_finds_values_by_name_or_key_case_insensitive()
    {
        var (set, _, _, _, _) = Build();

        var result = set.Parse("AK" + CODE + "RKR2RKR1");

        result["personalcode"].Should().Be(CODE);
        result["ak"].Should().Be(CODE);
        result["RK"].Should().Be(Risk.R2);
        result["CNT"].Should().Be(1L);
        result["NR"].Should().BeNull();
        result["nothing"].Should().BeNull();
    }

    [Fact]
    [Trait("Category", "Result")]
    [Trait("Priority", "High")]
    public void Apply_calls_back_for_every_value_and_chains()
    {
        var (set, ak, nr, cnt, rk) = Build();
        var result = set.Parse("AK" + CODE + "RKR2RKkasko");
        var risks = new List<Risk>();
        var codes = new List<string>();
        var counts = new List<long>();
        var plates = new List<string>();

        var returned = result.Apply(rk, risks.Add).Apply(ak, codes.Add).Apply(cnt, counts.Add).Apply(nr, plates.Add);

        returned.Should().BeSameAs(result);
        risks.Should().Equal(Risk.R2, Risk.Kasko);
        codes.Should().Equal(CODE);
        counts.Should().Equal(1L);
        plates.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "Result")]
    public void State_is_the_worst_diagnostic_state()
    {
        var (set, _, _, _, _) = Build();

        set.Parse("AK" + CODE).State.Should().Be(ParseState.Complete);
        set.Parse("AK371").State.Should().Be(ParseState.Incomplete);
        set.Parse("XYZ AK371").State.Should().Be(ParseState.Invalid);
    }
}
