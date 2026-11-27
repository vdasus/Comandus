# Invoice

Invoice entry: `C10234L120.00L35.50VAT21D20261231`.

Shows:

- `C` client code as `Digits(4, 8)`: digits end by themselves, so the next key needs no separator;
- `L` invoice lines as `Money().Many()`, summed with `GetAll`;
- `VAT` rate as a `Lookup` from code to rate, with a default of 21 %;
- `D` due date as a `Custom` matcher: `D20261231` (yyyyMMdd) or `D+30` (days from today), with a
  default of today + 14 days; a half-typed date is `Incomplete`, `D20261331` is `Invalid`.

## Run

```bash
dotnet run --project examples/Invoice
dotnet run --project examples/Invoice -- C10234 L12000 L3550 VAT9 D+30
```

## Sample output

```text
C10234L120.00L35.50VAT21D20261231  ->  Complete
  client 10234, 2 line(s), due 2026-12-31
  net 155.50 + VAT 21% 32.66 = 188.16 EUR

C10234L120.00VAT7D20261331  ->  Invalid
  [16..17) InvalidValue: Invalid value '7' for 'VatRate (VAT)': unknown code; expected one of 21, 9, 5, 0.
  [18..26) InvalidValue: Invalid value '20261331' for 'DueDate (D)': no such date.

C10234L120.00D2026  ->  Incomplete
  [14..18) IncompleteValue: Value of 'DueDate (D)' is not complete.
```

Dates relative to today (`D+30`) and the default due date depend on the day you run it.
