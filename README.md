# Comandus

Turn a short typed string into a typed set of commands.

Comandus is a cross-platform .NET library for fast data entry. An operator who issues the same kind of
document many times a day (an insurance policy, an invoice, an export job) types one compact string
instead of filling a form field by field. Comandus parses the string against rules you define and returns
a typed list of commands; your application uses them to fill the form or run the job.

![Comandus filling a policy form from one typed string: valid input, an invalid value, the finished policy](https://raw.githubusercontent.com/vdasus/Comandus/main/docs/demo.gif)

*The [BlazorLiveForm](examples/BlazorLiveForm) example: valid input fills the form, an invalid value is
flagged, the corrected string completes the policy.*

> [!WARNING]
> **Under development. Not ready for production use until the `1.0.0` release.**
> The API may change in any `0.x` release without notice.

## Examples

| Input | Result |
|-------|--------|
| `AK37106207008NRGGG123` | personal code `37106207008`; car plate `GGG123` |
| `TPVCA37106207008SUM10000E#R1GGG123` | policy type `VCA`; personal code `37106207008`; amount 100.00 EUR; risk `R1`; car plate `GGG123` |
| `HTTPhttps://api.example.com#BD=id1SNEXCc:\temp#REPuser@example.lt` | HTTP sink `https://api.example.com`; body `id1`; Excel sink to `c:\temp`; report to `user@example.lt` |

Spaces between tokens are allowed: `AK 37106207008 NR GGG123` gives the same result.

## Build from source

```bash
dotnet build Comandus.slnx
dotnet test --solution Comandus.slnx
```

## Install

```bash
dotnet add package Comandus
```

Targets `netstandard2.0` and `net10.0`. No runtime dependencies.

## Usage

```csharp
using Comandus;

var builder = SchemaSet.Create();
var policy = builder.Schema("ca-policy");
var personalCode = policy.Key("AK").Digits(11).Named("PersonalCode").Required();
var plate        = policy.Key("NR").Text().Named("Plate");
SchemaSet schemas = builder.Build();   // immutable, thread-safe: keep one instance

var result = schemas.Parse("AK37106207008NRGGG123");

if (result.IsComplete)
{
    form.PersonalCode = result.Get(personalCode);   // typed: no strings, no casts
    form.Plate        = result.Get(plate);
}

foreach (var d in result.Diagnostics)
    Console.WriteLine($"{d.Span} {d.State} {d.Code}: {d.Message}");
```

Binding in one line, by field name or `[Comandus("AK")]`:

```csharp
var form = result.Bind<PolicyForm>();          // or result.BindTo(existingForm)
result.Apply(plate, v => plateTextBox.Text = v); // for UI models that are not POCOs
```

While the operator types, `AK3710` gives `Incomplete` (not `Invalid`), so a UI can show a live preview;
`result.Tokens` carries spans and states for highlighting, `result.AvailableFields` the keys still possible.

## Concepts

- **Schema set.** Several schemas in one set. Each schema's first declared key is its selector: the input
  must start with it. The caller can also select a schema explicitly. A built schema set is immutable and thread-safe.
- **Keys.** Case-insensitive prefixes such as `AK`, `SUM`, `HTTP`, matched by longest match. Prefix
  conflicts are reported when the schema is built, not when an operator types.
- **Keyless fields.** Recognized by pattern (any value type, plus `Validate(...)` checks), for example a car plate without a key.
  An input that fits more than one pattern is an ambiguity diagnostic, never a guess.
- **Value types.** `Digits` (fixed length, range or greedy), `Integer`, `Decimal`, `Money`, `Text`,
  `Regex`, `Enum` / lookup, and custom types through a delegate.
- **Money.** Digits only are minor units (`SUM10000` = 100.00); with `.` or `,` they are major units
  (`SUM100.50`). The currency suffix is optional (`E` = EUR, configurable).
- **Separator.** Free text ends at `#` or at the end of input; `##` is a literal `#`. The separator is
  configurable.
- **Input length.** At most 10 000 characters by default (`WithMaxInputLength`); a longer input is not parsed and
  gives an `InputTooLong` diagnostic. `Regex` fields together get about one second per parse; after that their values
  are invalid.
- **Cardinality.** A field is `Single` or `Many`; it can be `Required` and have a default value.
- **Tolerant parsing.** Bad input never throws. The result holds the commands parsed so far and
  diagnostics with positions and stable codes. Each token is `Complete`, `Incomplete` (still being typed)
  or `Invalid`, so a UI can show a live preview while the operator types.
- **Binding.** Typed field handles (`result.Get(field)`), `result.Bind<T>()` / `BindTo(obj)` with
  `[Comandus("AK")]` overrides, and callbacks (`result.Apply(field, v => ...)`). Text binds to a `DateTime`
  only when it is written as `yyyy-MM-dd`, without a time zone.

## Roadmap

- `0.1.0`: parser, value types, diagnostics, binding, examples.
- Next: completion API (`GetCompletions(input, caret)`), schemas from JSON, schemas from attributes and a
  source generator, serializing a result back to a canonical string.
- `1.0.0`: after the completion API, when the public API is stable.

## Examples in the repository

Each example runs without arguments on built-in sample inputs (valid, incomplete and invalid), or parses
its arguments: `dotnet run --project examples/<Name> -- <input>`.

| Example | Shows |
|---------|-------|
| [CivilLiabilityPolicy](examples/CivilLiabilityPolicy) | Lithuanian civil liability policy: personal code with checksum, car plate |
| [PolicyWithAmount](examples/PolicyWithAmount) | Policy type lookup, keyless personal code, plate and risks, money with currency suffixes |
| [ExportSinks](examples/ExportSinks) | HTTP sink, body ending at the next key, Excel sink, report e-mails, turned into jobs |
| [Invoice](examples/Invoice) | Invoice lines (`Many`), VAT lookup, due date as a custom value type |
| [MultipleSchemas](examples/MultipleSchemas) | Several schemas in one set, selection by the first key, explicit selection |
| [Binding](examples/Binding) | Typed handles, `Bind<T>` / `BindTo` with `[Comandus]`, `Apply` callbacks, indexer |
| [CustomValueType](examples/CustomValueType) | `Custom<T>` matchers (dates, composite values), `Regex<T>` |
| [ManyFields](examples/ManyFields) | `Many`, `Required`, `Default`, `Duplicate` diagnostics |
| [Repl](examples/Repl) | Interactive loop: tokens, diagnostics with carets, hints, Lithuanian messages (`--demo` to run samples) |
| [BlazorLiveForm](examples/BlazorLiveForm) | Blazor WebAssembly page that fills a policy form live while the string is typed |

## Versioning

[Semantic Versioning 2.0.0](https://semver.org/). While the version is `0.x`, a minor release may break the
API; from `1.0.0`, breaking changes come only with a new major version.

## License

[MIT](LICENSE) © vdasus. Use it freely; keep the copyright notice. The software comes without warranty.
