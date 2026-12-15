using NSubstitute;
using static Comandus.Tests.TestHelpers;

namespace Comandus.Tests;

public class SchemaSelectionTests
{
    private static SchemaSet ThreeSchemas(out Field<string> ak, out Field<int> tp, out Field<string> http)
    {
        Field<string> a = null!;
        Field<int> t = null!;
        Field<string> h = null!;
        var set = SchemaSet.Create()
            .Schema("ca", s => { a = s.Key("AK").Digits(11); s.Key("NR").Text(); })
            .Schema("tp", s => { t = s.Key("TP").Lookup(("VCA", 1), ("KAS", 2)); s.Pattern("Code").Digits(11); })
            .Schema("http", s => h = s.Key("HTTP").Text())
            .Build();
        (ak, tp, http) = (a, t, h);
        return set;
    }

    [Theory]
    [Trait("Category", "Schema")]
    [Trait("Priority", "High")]
    [InlineData("AK37106207005", "ca")]
    [InlineData("tpVCA37106207005", "tp")]
    [InlineData("  HTTPx", "http")]
    public void First_key_selects_the_schema(string input, string schema)
    {
        var set = ThreeSchemas(out _, out _, out _);

        var result = set.Parse(input);

        result.Schema!.Name.Should().Be(schema);
        result.IsComplete.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "Schema")]
    [Trait("Priority", "High")]
    public void Selected_schema_parses_its_fields()
    {
        var set = ThreeSchemas(out var ak, out var tp, out _);

        var result = set.Parse("TPKAS" + CODE);

        result.Get(tp).Should().Be(2);
        result.Commands.Should().HaveCount(2);
        result.Commands[1].Value.Should().Be(CODE);
        result.Has(ak).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "Schema")]
    [Trait("Priority", "High")]
    public void Empty_input_is_incomplete_unknown_schema()
    {
        var set = ThreeSchemas(out var ak, out var tp, out var http);

        var result = set.Parse("   ");

        result.Schema.Should().BeNull();
        result.Diags().Should().Equal((DiagnosticCode.UnknownSchema, ParseState.Incomplete, Span(3, 0)));
        result.Diagnostics[0].Message.Should().Be("Type a schema key: AK, TP, HTTP.");
        result.AvailableFields.Should().Equal(ak, tp, http);
    }

    [Fact]
    [Trait("Category", "Schema")]
    [Trait("Priority", "High")]
    public void Start_of_a_schema_key_is_incomplete_unknown_schema()
    {
        var set = ThreeSchemas(out _, out _, out _);

        var result = set.Parse("ht");

        result.Schema.Should().BeNull();
        result.Diags().Should().Equal((DiagnosticCode.UnknownSchema, ParseState.Incomplete, Span(0, 2)));
        result.Toks().Should().Equal((TokenKind.Key, Span(0, 2), ParseState.Incomplete));
    }

    [Fact]
    [Trait("Category", "Schema")]
    [Trait("Priority", "High")]
    public void Input_without_a_schema_key_is_invalid_unknown_schema()
    {
        var set = ThreeSchemas(out _, out _, out _);

        var result = set.Parse("XYZ123");

        result.Schema.Should().BeNull();
        result.Commands.Should().BeEmpty();
        result.Diags().Should().Equal((DiagnosticCode.UnknownSchema, ParseState.Invalid, Span(0, 6)));
        result.Toks().Should().Equal((TokenKind.Unrecognized, Span(0, 6), ParseState.Invalid));
        result["AK"].Should().BeNull();
    }

    [Fact]
    [Trait("Category", "Schema")]
    [Trait("Priority", "High")]
    public void Explicit_schema_name_overrides_selection()
    {
        var set = ThreeSchemas(out _, out _, out var http);

        var result = set.Parse("AK" + CODE, "HTTP");

        result.Schema!.Name.Should().Be("http");
        result.Diagnostics.Should().ContainSingle().Which.Code.Should().Be(DiagnosticCode.Unrecognized);

        set.Parse("HTTPx", set.Find("http")!).Get(http).Should().Be("x");
    }

    [Fact]
    [Trait("Category", "Schema")]
    public void Explicit_schema_must_exist_in_the_set()
    {
        var set = ThreeSchemas(out _, out _, out _);
        var other = Single(s => s.Key("Z").Text());

        ((Action)(() => set.Parse("x", "nope"))).Should().Throw<ArgumentException>().WithMessage("*Unknown schema 'nope'*");
        ((Action)(() => set.Parse("x", other.Schemas[0]))).Should().Throw<ArgumentException>().WithMessage("*not part of this set*");
    }

    [Fact]
    [Trait("Category", "Schema")]
    public void Single_schema_is_always_selected()
    {
        var set = Single(s => s.Key("AK").Digits(11));

        var result = set.Parse("XYZ");

        result.Schema!.Name.Should().Be("s");
        result.Diags().Should().Equal((DiagnosticCode.Unrecognized, ParseState.Invalid, Span(0, 3)));
    }

    [Fact]
    [Trait("Category", "Schema")]
    public void Longest_selector_wins_and_prefix_is_warned()
    {
        var set = SchemaSet.Create()
            .Schema("t", s => s.Key("T").Text())
            .Schema("tp", s => s.Key("TP").Text())
            .Build();

        set.Parse("TPx").Schema!.Name.Should().Be("tp");
        set.Parse("Tx").Schema!.Name.Should().Be("t");
        set.Warnings.Should().ContainSingle().Which.Should().Contain("'T' ('t') is a prefix of 'TP' ('tp')");
    }

    [Fact]
    [Trait("Category", "Schema")]
    public void Keyless_schema_in_a_set_is_warned_and_selectable_by_name()
    {
        Field<string> plate = null!;
        var set = SchemaSet.Create()
            .Schema("ca", s => s.Key("AK").Digits(11))
            .Schema("plates", s => plate = s.Pattern("Plate").Regex("[A-Z]{3}[0-9]{3}"))
            .Build();

        set.Warnings.Should().ContainSingle().Which.Should().Contain("Schema 'plates' has no keys");
        set.Parse("GGG123", "plates").Get(plate).Should().Be("GGG123");
    }
}

public class SchemaBuildTests
{
    [Fact]
    [Trait("Category", "Schema")]
    [Trait("Priority", "High")]
    public void Duplicate_key_throws()
    {
        var act = () => Single(s => { s.Key("AK").Digits(11); s.Key("ak").Text().Named("Other"); });

        act.Should().Throw<InvalidOperationException>().WithMessage("*duplicate key 'ak'*");
    }

    [Fact]
    [Trait("Category", "Schema")]
    [Trait("Priority", "High")]
    public void Duplicate_field_name_throws()
    {
        var act = () => Single(s => { s.Key("AK").Digits(11).Named("Code"); s.Key("NR").Text().Named("code"); });

        act.Should().Throw<InvalidOperationException>().WithMessage("*duplicate field name 'code'*");
    }

    [Fact]
    [Trait("Category", "Schema")]
    [Trait("Priority", "High")]
    public void Field_name_equal_to_the_key_of_another_field_throws()
    {
        var act = () => Single(s => { s.Key("SUM").Integer().Named("Amount"); s.Key("AMOUNT").Integer().Named("Other"); });

        act.Should().Throw<InvalidOperationException>().WithMessage("*field name 'Amount' is the key of field 'Other (AMOUNT)'*");
    }

    [Fact]
    [Trait("Category", "Schema")]
    public void Duplicate_schema_name_throws()
    {
        var builder = SchemaSet.Create();
        builder.Schema("ca");

        var act = () => builder.Schema("CA");

        act.Should().Throw<ArgumentException>().WithMessage("*Duplicate schema name*");
    }

    [Fact]
    [Trait("Category", "Schema")]
    [Trait("Priority", "High")]
    public void Same_selector_in_two_schemas_throws()
    {
        var act = () => SchemaSet.Create()
            .Schema("a", s => s.Key("AK").Digits(11))
            .Schema("b", s => s.Key("ak").Text())
            .Build();

        act.Should().Throw<InvalidOperationException>().WithMessage("*'a' and 'b' start with the same key*");
    }

    [Fact]
    [Trait("Category", "Schema")]
    [Trait("Priority", "High")]
    public void Key_with_separator_throws_for_the_configured_separator_only()
    {
        ((Action)(() => Single(s => s.Key("A#").Text()))).Should().Throw<InvalidOperationException>().WithMessage("*contains the separator '#'*");
        ((Action)(() => SchemaSet.Create().WithSeparator(';').Schema("s", s => s.Key("A;").Text()).Build()))
            .Should().Throw<InvalidOperationException>().WithMessage("*contains the separator ';'*");

        SchemaSet.Create().WithSeparator(';').Schema("s", s => s.Key("A#").Text()).Build().Schemas.Should().HaveCount(1);
    }

    [Fact]
    [Trait("Category", "Schema")]
    [Trait("Priority", "High")]
    public void Schema_without_fields_and_empty_set_throw()
    {
        ((Action)(() => SchemaSet.Create().Schema("empty", _ => { }).Build())).Should().Throw<InvalidOperationException>().WithMessage("*'empty' has no fields*");
        ((Action)(() => SchemaSet.Create().Build())).Should().Throw<InvalidOperationException>().WithMessage("Add at least one schema.");
    }

    [Theory]
    [Trait("Category", "Schema")]
    [InlineData("")]
    [InlineData("A K")]
    public void Empty_key_or_key_with_whitespace_throws(string key)
    {
        var act = () => Single(s => s.Key(key).Text());

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    [Trait("Category", "Schema")]
    [Trait("Priority", "High")]
    public void Nothing_can_change_after_build()
    {
        var builder = SchemaSet.Create();
        var schema = builder.Schema("s");
        var field = schema.Key("AK").Digits(11);
        builder.Build();

        ((Action)(() => field.Required())).Should().Throw<InvalidOperationException>().WithMessage("*cannot change after the schema set is built*");
        ((Action)(() => field.Many())).Should().Throw<InvalidOperationException>().WithMessage("*cannot change after the schema set is built*");
        ((Action)(() => field.Default("1"))).Should().Throw<InvalidOperationException>().WithMessage("*cannot change after the schema set is built*");
        ((Action)(() => field.Named("X"))).Should().Throw<InvalidOperationException>().WithMessage("*cannot change after the schema set is built*");
        ((Action)(() => schema.Key("NR").Text())).Should().Throw<InvalidOperationException>().WithMessage("*cannot change after the schema set is built*");
        ((Action)(() => builder.Schema("other"))).Should().Throw<InvalidOperationException>().WithMessage("The schema set is already built.");
        ((Action)(() => builder.WithSeparator(';'))).Should().Throw<InvalidOperationException>().WithMessage("The schema set is already built.");
        ((Action)(() => builder.Build())).Should().Throw<InvalidOperationException>().WithMessage("The schema set is already built.");
        field.IsRequired.Should().BeFalse();
    }

    [Theory]
    [Trait("Category", "Schema")]
    [InlineData('A')]
    [InlineData('1')]
    [InlineData(' ')]
    public void Separator_must_be_a_symbol(char separator)
    {
        var act = () => SchemaSet.Create().WithSeparator(separator);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    [Trait("Category", "Schema")]
    public void Valid_schema_has_no_warnings_and_exposes_its_structure()
    {
        Field<string> ak = null!;
        Field<string> plate = null!;
        var set = Single(s => { plate = s.Pattern("Plate").Regex("[A-Z]{3}[0-9]{3}"); ak = s.Key("AK").Digits(11); });

        set.Warnings.Should().BeEmpty();
        set.Separator.Should().Be('#');
        var schema = set.Find("S")!;
        schema.Fields.Should().Equal(plate, ak);
        schema.PatternFields.Should().Equal(plate);
        schema.Selector.Should().BeSameAs(ak);
        ak.Schema.Should().BeSameAs(schema);
        ak.ValueType.Should().Be(typeof(string));
    }
}

public class SeparatorAndMessageTests
{
    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void Custom_separator_ends_text_and_hash_becomes_literal()
    {
        Field<string> nr = null!;
        Field<string> ak = null!;
        var set = SchemaSet.Create().WithSeparator(';')
            .Schema("s", s => { nr = s.Key("NR").Text(); ak = s.Key("AK").Digits(11); })
            .Build();

        var result = set.Parse("NRa#b;;c;AK" + CODE);

        result.IsComplete.Should().BeTrue();
        result.Get(nr).Should().Be("a#b;c");
        result.Get(ak).Should().Be(CODE);
        set.Separator.Should().Be(';');
    }

    [Fact]
    [Trait("Category", "Unit")]
    [Trait("Priority", "High")]
    public void Message_resolver_replaces_messages_and_null_keeps_default()
    {
        var resolver = Substitute.For<Func<Diagnostic, string?>>();
        resolver(Arg.Any<Diagnostic>()).Returns((string?)null);
        resolver(Arg.Is<Diagnostic>(d => d.Code == DiagnosticCode.Missing)).Returns(ci => $"Trūksta: {ci.Arg<Diagnostic>().Field!.Name}");
        var set = SchemaSet.Create().WithMessages(resolver)
            .Schema("s", s => { s.Key("AK").Digits(11).Required(); s.Key("NR").Text(); })
            .Build();

        var result = set.Parse("XYZ#NRGGG123");

        result.Diagnostics.Select(d => d.Code).Should().Equal(DiagnosticCode.Unrecognized, DiagnosticCode.Missing);
        result.Diagnostics[0].Message.Should().Be("Unrecognized input 'XYZ'.");
        result.Diagnostics[1].Message.Should().Be("Trūksta: AK");
        resolver.Received(2).Invoke(Arg.Any<Diagnostic>());
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Null_resolver_throws()
    {
        var act = () => SchemaSet.Create().WithMessages(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
