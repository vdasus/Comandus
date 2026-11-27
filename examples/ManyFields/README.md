# ManyFields

Cardinality on an invoice schema:

- **`Many`**: several invoice lines (`L2x10.50`, a `Regex<T>` field converted to `InvoiceLine`) and several
  report e-mails (`REP...#REP...`), read with `GetAll` and `Apply`.
- **`Required` + `Default`**: the currency is required but defaults to `EUR`, so leaving it out is not a
  diagnostic. The invoice number is required without a default, so leaving it out gives `Missing`.
- **`Single`**: a field given twice gives `Duplicate`; the first value is kept.

## Run

```bash
dotnet run --project examples/ManyFields                        # built-in samples
dotnet run --project examples/ManyFields -- INV7 L5x2 L1x0,99
```

## Sample

```text
> INV1001 L2x10.50 L1x99 REPbuh@example.lt#REPboss@example.lt
  Complete: invoice 1001, currency EUR (default)
  line: 2 x 10.50 = 21.00
  line: 1 x 99.00 = 99.00
  total: 120.00 EUR, 2 line(s)
  send to: buh@example.lt
  send to: boss@example.lt

> L1x5 REPa@example.lt
  Incomplete: invoice 0, currency EUR (default)
  ...
  [20..20) Missing: Required field 'Number (INV)' is missing.

> INV1003 INV1004 CURUSD CUREUR L1x1
  Invalid: invoice 1003, currency USD
  ...
  [8..15) Duplicate: Field 'Number (INV)' is given more than once.
  [23..29) Duplicate: Field 'Currency (CUR)' is given more than once.
```
