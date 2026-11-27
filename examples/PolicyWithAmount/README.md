# PolicyWithAmount

A policy with type, amount and risks: `TPVCA37106207008SUM10000E#R1GGG123`.

Shows:

- `Lookup` for the policy type (`TP` + `CA`, `VCA` or `KS`), mapped to an enum;
- keyless fields recognized by their shape: personal code (11 digits with checksum), risks `R1`, `R7`
  (`Many`) and car plate;
- `Money`: digits only are minor units (`SUM10000` = 100.00), with `.` or `,` major units
  (`SUM100.50`); suffix `E` = EUR, `U` = USD, no suffix = default EUR;
- `#` as a separator, and spaces between tokens.

## Run

```bash
dotnet run --project examples/PolicyWithAmount
dotnet run --project examples/PolicyWithAmount -- TPCA 49001011238 SUM100.50 R1 ABC777
```

## Sample output

```text
TPVCA37106207008SUM10000E#R1GGG123  ->  Complete
  type:   VehicleCivilLiability
  person: 37106207008
  amount: 100.00 EUR
  risks:  R1
  plate:  GGG123

TPCA 49001011238 SUM100.50 R1 R7 ABC777  ->  Complete
  type:   CivilLiability
  person: 49001011238
  amount: 100.50 EUR
  risks:  R1, R7
  plate:  ABC777

TPVCA37106207008SUM100.  ->  Incomplete
  type:   VehicleCivilLiability
  person: 37106207008
  [19..23) IncompleteValue: Value of 'Amount (SUM)' is not complete.
  [23..23) Missing: Required field 'Plate' is missing.
```
