using static Comandus.Tests.TestHelpers;

namespace Comandus.Tests;

public class BindingTests
{
    public sealed class PolicyForm
    {
        public string? PersonalCode { get; set; }

        [Comandus("NR")]
        public string? CarPlate { get; set; }

        [Comandus("amount")]
        public Money Sum { get; set; }

        public long? Count { get; set; }

        public Risk Risk { get; set; }

        public string Note { get; set; } = "unchanged";
    }

    private static SchemaSet PolicySet() => Single(s =>
    {
        s.Key("AK").Digits(11).Named("PersonalCode");
        s.Key("NR").Text().Named("Plate");
        s.Key("SUM").Money().Named("Amount");
        s.Key("CNT").Integer().Named("Count");
        s.Key("RK").Enum<Risk>().Named("Risk");
        s.Key("NOTE").Text().Named("Note");
    });

    [Fact]
    [Trait("Category", "Binding")]
    [Trait("Priority", "High")]
    public void Bind_maps_by_name_and_by_attribute_name_or_key()
    {
        var result = PolicySet().Parse("AK" + CODE + "SUM10000 CNT3 RKkasko NRGGG123");

        var form = result.Bind<PolicyForm>();

        form.PersonalCode.Should().Be(CODE);
        form.CarPlate.Should().Be("GGG123");
        form.Sum.Should().Be(new Money(100m, "EUR"));
        form.Count.Should().Be(3);
        form.Risk.Should().Be(Risk.Kasko);
    }

    [Fact]
    [Trait("Category", "Binding")]
    [Trait("Priority", "High")]
    public void BindTo_leaves_absent_fields_unchanged()
    {
        var form = new PolicyForm { CarPlate = "OLD", Count = 7 };

        var returned = PolicySet().Parse("AK" + CODE).BindTo(form);

        returned.Should().BeSameAs(form);
        form.PersonalCode.Should().Be(CODE);
        form.CarPlate.Should().Be("OLD");
        form.Count.Should().Be(7);
        form.Note.Should().Be("unchanged");
    }

    public sealed class Converted
    {
        public long Code { get; set; }
        public int Small { get; set; }
        public int? Maybe { get; set; }
        public Risk Risk { get; set; }
        public string? Number { get; set; }
        public string? Amount { get; set; }
    }

    [Fact]
    [Trait("Category", "Binding")]
    [Trait("Priority", "High")]
    public void Values_are_converted_to_property_types()
    {
        var set = Single(s =>
        {
            s.Key("C").Digits(11).Named("Code");
            s.Key("S").Digits(2).Named("Small");
            s.Key("M").Integer().Named("Maybe");
            s.Key("R").Lookup(("k", "kasko")).Named("Risk");
            s.Key("N").Integer().Named("Number");
            s.Key("A").Money().Named("Amount");
        });

        var bound = set.Parse("C" + CODE + " S07 M12 Rk N42 A150").Bind<Converted>();

        bound.Code.Should().Be(37106207005L);
        bound.Small.Should().Be(7);
        bound.Maybe.Should().Be(12);
        bound.Risk.Should().Be(Risk.Kasko);
        bound.Number.Should().Be("42");
        bound.Amount.Should().Be("1.50 EUR");
    }

    public sealed class Collections
    {
        public List<long>? AsList { get; set; }
        public long[]? AsArray { get; set; }
        public IReadOnlyList<int>? AsReadOnly { get; set; }
        public long First { get; set; }
    }

    [Fact]
    [Trait("Category", "Binding")]
    [Trait("Priority", "High")]
    public void Many_fields_bind_to_collections_or_first_value()
    {
        var set = Single(s =>
        {
            s.Key("L").Integer().Many().Named("AsList");
            s.Key("A").Integer().Many().Named("AsArray");
            s.Key("R").Integer().Many().Named("AsReadOnly");
            s.Key("F").Integer().Many().Named("First");
        });

        var bound = set.Parse("L1 L2 A3 A4 R5 R6 F8 F9").Bind<Collections>();

        bound.AsList.Should().Equal(1L, 2L);
        bound.AsArray.Should().Equal(3L, 4L);
        bound.AsReadOnly.Should().Equal(5, 6);
        bound.First.Should().Be(8);
    }

    public sealed class Bad
    {
        public int Code { get; set; }
        public int Text { get; set; }
        public decimal Amount { get; set; }
        public Risk Risk { get; set; }
        public decimal Price { get; set; }
    }

    [Theory]
    [Trait("Category", "Binding")]
    [Trait("Priority", "High")]
    [InlineData("C" + CODE)]
    [InlineData("Tabc")]
    [InlineData("A100")]
    [InlineData("Rzzz")]
    [InlineData("R99")]
    [InlineData("RR1,Kasko")]
    [InlineData("P1,5")]
    public void Failed_conversion_throws_invalid_operation(string input)
    {
        var set = Single(s =>
        {
            s.Key("C").Digits(11).Named("Code");
            s.Key("T").Text().Named("Text");
            s.Key("A").Money().Named("Amount");
            s.Key("R").Text().Named("Risk");
            s.Key("P").Text().Named("Price");
        });
        var result = set.Parse(input);
        result.IsComplete.Should().BeTrue();

        var act = () => result.Bind<Bad>();

        act.Should().Throw<InvalidOperationException>().WithMessage("Cannot bind field*");
    }

    [Fact]
    [Trait("Category", "Binding")]
    public void Default_values_are_bound()
    {
        var set = Single(s => { s.Key("CNT").Integer().Named("Count").Default(5); s.Key("AK").Digits(11).Named("PersonalCode"); });

        set.Parse("AK" + CODE).Bind<PolicyForm>().Count.Should().Be(5);
    }

    [Fact]
    [Trait("Category", "Binding")]
    public void Result_without_schema_binds_nothing()
    {
        var set = SchemaSet.Create()
            .Schema("a", s => s.Key("AK").Digits(11).Named("PersonalCode"))
            .Schema("b", s => s.Key("B").Text())
            .Build();

        var form = new PolicyForm { PersonalCode = "keep", CarPlate = "keep", Sum = new Money(1m, "EUR"), Count = 7, Risk = Risk.Kasko, Note = "keep" };

        set.Parse("XYZ").BindTo(form).Should().BeEquivalentTo(
            new PolicyForm { PersonalCode = "keep", CarPlate = "keep", Sum = new Money(1m, "EUR"), Count = 7, Risk = Risk.Kasko, Note = "keep" });
    }
}
