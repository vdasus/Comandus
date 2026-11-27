using static Comandus.Tests.TestHelpers;

namespace Comandus.Tests;

public class ScenarioTests
{
    private const string PLATE = "[A-Z]{3}[0-9]{3}";

    [Fact]
    [Trait("Category", "Scenario")]
    [Trait("Priority", "High")]
    public void Policy_with_amount_and_risk_from_readme()
    {
        Field<string> type = null!;
        Field<string> code = null!;
        Field<Money> sum = null!;
        Field<string> risk = null!;
        Field<string> plate = null!;
        var set = Single(s =>
        {
            type = s.Key("TP").Lookup(("VCA", "VCA"), ("KAS", "KAS"));
            code = s.Pattern("PersonalCode").Digits(11);
            sum = s.Key("SUM").Money(suffixes: new Dictionary<string, string> { ["E"] = "EUR" });
            risk = s.Pattern("Risk").Regex("R[0-9]");
            plate = s.Pattern("Plate").Regex(PLATE);
        });

        var result = set.Parse("TPVCA" + CODE + "SUM10000E#R1GGG123");

        result.IsComplete.Should().BeTrue();
        result.Get(type).Should().Be("VCA");
        result.Get(code).Should().Be(CODE);
        result.Get(sum).Should().Be(new Money(100m, "EUR"));
        result.Get(risk).Should().Be("R1");
        result.Get(plate).Should().Be("GGG123");
    }

    [Fact]
    [Trait("Category", "Scenario")]
    [Trait("Priority", "High")]
    public void Sink_commands_from_readme()
    {
        Field<string> http = null!;
        Field<string> body = null!;
        Field<string> excel = null!;
        Field<string> report = null!;
        var set = Single(s =>
        {
            http = s.Key("HTTP").Text();
            body = s.Key("BD=").Text().EndsAtNextKey();
            excel = s.Key("SNEXC").Text();
            report = s.Key("REP").Text();
        });

        var result = set.Parse(@"HTTPhttps://api.example.com#BD=id1SNEXCc:\temp#REPuser@example.lt");

        result.IsComplete.Should().BeTrue();
        result.Get(http).Should().Be("https://api.example.com");
        result.Get(body).Should().Be("id1");
        result.Get(excel).Should().Be(@"c:\temp");
        result.Get(report).Should().Be("user@example.lt");
    }

    [Fact]
    [Trait("Category", "Scenario")]
    [Trait("Priority", "High")]
    public void Typing_character_by_character_never_reports_invalid()
    {
        var set = Single(s => { s.Key("AK").Digits(11).Required(); s.Key("NR").Text(); });
        const string INPUT = "AK37106207005NRGGG123";

        for (var n = 1; n <= INPUT.Length; n++)
        {
            var result = set.Parse(INPUT.Substring(0, n));
            result.State.Should().NotBe(ParseState.Invalid, "prefix '{0}' is valid so far", INPUT.Substring(0, n));
        }
        set.Parse(INPUT).IsComplete.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "Concurrency")]
    [Trait("Priority", "High")]
    public void One_set_parses_in_parallel()
    {
        Field<string> ak = null!;
        Field<string> nr = null!;
        var set = Single(s => { ak = s.Key("AK").Digits(11).Required(); nr = s.Key("NR").Text(); });
        var failures = 0;

        Parallel.For(0, 2000, i =>
        {
            var code = (37106200000L + i).ToString();
            var plate = "P" + i;
            var result = set.Parse($"AK{code}NR{plate}");
            if (!result.IsComplete || result.Get(ak) != code || result.Get(nr) != plate) Interlocked.Increment(ref failures);
        });

        failures.Should().Be(0);
    }
}
