# BlazorLiveForm

A Blazor WebAssembly page that fills an insurance policy form while the operator types one quick-entry string.

## What it shows

- **Parsing on every keystroke.** The quick-entry box parses its text on each `oninput` event with one
  immutable `SchemaSet` (see `Policy.cs`).
- **Token highlighting.** Under the box, each token from `ParseResult.Tokens` is coloured by state:
  green for complete, amber for incomplete (still being typed), red with a wavy underline for invalid.
  Keys are bold. Hover a token to see its field.
- **Diagnostics.** Every `Diagnostic` is listed with its span, code and message.
- **Hints.** `ParseResult.AvailableFields` lists the keys that can still be typed.
- **Binding.** `result.BindTo(form)` fills the form properties named like the fields; the money field is
  split into amount and currency through a typed handle: `result.Apply(Policy.Sum, ...)`.
- **Manual edits.** Form fields stay editable. A field filled from the string has a green bar; a field the
  operator edits by hand loses the bar. A value from the string is removed from the form when its text is
  deleted from the string; a value typed by hand stays.

The schema:

| Key | Field | Value |
|-----|-------|-------|
| `AK` | PersonalCode | 11 digits, required |
| `NR` | Plate | three letters and three digits, e.g. `GGG123` |
| `TP` | PolicyType | `VCA` civil liability, `KASKO` casco, `KEL` travel; required |
| `SUM` | Sum | money; digits only are cents, `.` or `,` makes them euros; suffix `E` = EUR, `U` = USD |
| `R` | Risk | `1` low, `2` medium, `3` high |

## Run

```bash
dotnet run --project examples/BlazorLiveForm
```

Open the URL printed in the console (by default http://localhost:5298).

## Strings to type

| Input | What happens |
|-------|--------------|
| `AK37106207005NRGGG123` | Personal code and plate filled; `TP` is still required |
| `TPVCA SUM10000E R1 AK37106207005 NRABC123` | All fields filled; amount 100.00 EUR; state `Complete` |
| `TPKASKO SUM100.50U R3` | Casco, 100.50 USD, high risk |
| `AK3710620700X` | Invalid personal code: 10 digits, then a letter |
| `AK37106207005AK37106207005` | Duplicate personal code |
| `NRAB1234 TPXYZ R4` | Invalid plate, unknown policy type, unknown risk |

Type slowly: a value that is not finished yet (`AK371`, `NRGG`, `SUM100.`) shows as incomplete, not invalid.
