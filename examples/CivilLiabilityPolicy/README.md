# CivilLiabilityPolicy

Fills a Lithuanian civil liability (CA) policy form from one string: `AK` + personal code, `NR` + car plate.

Shows:

- a `Custom` matcher that reads 11 digits and checks the Lithuanian personal code checksum
  (`../Shared/Lithuania.cs`);
- a `Regex` field for the plate `[A-Z]{3}[0-9]{3}` with a prefix predicate, so a half-typed plate is
  `Incomplete`, not `Invalid`;
- typed handles: `result.Get(personalCode)` fills the form without casts;
- diagnostics for a wrong checksum, values still being typed, and a missing required field.

## Run

```bash
dotnet run --project examples/CivilLiabilityPolicy                         # built-in samples
dotnet run --project examples/CivilLiabilityPolicy -- AK37106207008NRGGG123  # your input
```

## Sample output

```text
AK37106207008NRGGG123  ->  Complete
  PolicyForm { PersonalCode = 37106207008, Plate = GGG123 }

AK37106207005NRGGG123  ->  Invalid
  [2..13) InvalidValue: Invalid value '37106207005' for 'PersonalCode (AK)': personal code checksum does not match.

AK37106207008NRGG  ->  Incomplete
  [15..17) IncompleteValue: Value of 'Plate (NR)' is not complete.

NRGGG123  ->  Incomplete
  [8..8) Missing: Required field 'PersonalCode (AK)' is missing.
```

`37106207005` from the main README fails the checksum; `37106207008` is the valid code with the same
first ten digits.
