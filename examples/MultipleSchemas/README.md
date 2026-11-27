# MultipleSchemas

One `SchemaSet` serves three forms from one input box: `policy` (`AK...`), `invoice` (`INV...`) and
`sink` (`HTTP...`).

Shows:

- automatic selection: the first key of each schema (its selector) picks the schema;
- `Parse(input, "invoice")` for input that does not start with a selector key;
- `result.Schema` to see which schema was picked;
- `AvailableFields`: the fields still to type, or the schema selectors when nothing is typed yet;
- `result.Commands` printed without typed handles.

## Run

```bash
dotnet run --project examples/MultipleSchemas
dotnet run --project examples/MultipleSchemas -- INV1001L120.00L35.50
```

## Sample output

```text
'INV1001L120.00L35.50'  ->  schema invoice, Complete
  Number = 1001
  Line = 120.00 EUR
  Line = 35.50 EUR

'L120.00L35.50'  ->  schema invoice, Complete
  Line = 120.00 EUR
  Line = 35.50 EUR

'AK37106207008'  ->  schema policy, Incomplete
  PersonalCode = 37106207008
  [13..13) Missing: Required field 'Plate (NR)' is missing.
  can type: Plate (NR)

'NRGGG123AK37106207008'  ->  schema (none), Invalid
  [0..21) UnknownSchema: Input does not start with a schema key (AK, INV, HTTP).
  can type: PersonalCode (AK), Number (INV), Url (HTTP)

''  ->  schema (none), Incomplete
  [0..0) UnknownSchema: Type a schema key: AK, INV, HTTP.
  can type: PersonalCode (AK), Number (INV), Url (HTTP)
```
