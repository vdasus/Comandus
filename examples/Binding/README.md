# Binding

The three ways to get values out of a `ParseResult`, side by side on one policy schema:

1. **Typed handles**: `result.Get(field)`, `TryGet`, `GetAll`, and the untyped indexer `result["AK"]`.
2. **Reflection binding**: `Bind<Policy>()` maps fields to properties by name, `[Comandus("AK")]` overrides
   the name, and values are converted (digits string to `long`, lookup code to an enum, `Many` field to `List<string>`).
3. **Callbacks**: `Apply(field, v => ...)` fills targets that are not POCOs, here a `Dictionary` and a fake
   `TextBox` control.

## Run

```bash
dotnet run --project examples/Binding                                  # built-in samples
dotnet run --project examples/Binding -- TPKAS AK37106207008 NR abc987  # your own input
```

## Sample

```text
> TPKAS AK37106207008 NR abc987 REPa@example.lt#REPb@example.lt
  state: Complete
  Get:      code=37106207008 kind=Casco
  TryGet:   plate=abc987
  GetAll:   emails=[a@example.lt, b@example.lt]
  indexer:  result["AK"]=37106207008 result["plate"]=abc987
  Bind<T>:  HolderCode=37106207008 Plate=abc987 Kind=Casco Emails=2
  Apply:    form={holder=37106207008, cc=a@example.lt; b@example.lt} txtPlate.Text='ABC987'

> AK3710620700 NRGG
  state: Invalid
  ...
  [2..13) InvalidValue: Invalid value '3710620700 ' for 'PersonalCode (AK)': expected 11 digits, got 10.
  [15..17) InvalidValue: Invalid value 'GG' for 'Plate (NR)': does not match the expected format.
```
