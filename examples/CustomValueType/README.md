# CustomValueType

Value types the library does not ship, written as a `ValueMatcher<T>` and plugged in with `Custom<T>`:

- **Date** (`D20261231` or `D+30` days from today) as `DateOnly`. A date cut short at the end of the input
  is `ValueMatch.Incomplete` (still typing); a wrong date is `ValueMatch.Invalid`.
- **Composite value** (`SN` + kind code + path, e.g. `SNEXc:\temp`) as `SinkTarget(Kind, Path)`. The path is
  read with `ctx.ReadText`, so it ends at `#` and `##` is a literal `#`.
- **`Regex<T>`** (`T0730`, `T23:15`) converted from the match to `TimeOnly`. The pattern only admits valid
  times: an exception thrown by the converter is not caught by the parser.

## Run

```bash
dotnet run --project examples/CustomValueType            # built-in samples
dotnet run --project examples/CustomValueType -- D+7 T0900
```

## Sample

```text
> D20261231 SNEXc:\temp\out#SNCSV/srv/share/a##b.csv#T0730
  Complete
  due:  2026-12-31
  sink: SinkTarget { Kind = Excel, Path = c:\temp\out }
  sink: SinkTarget { Kind = Csv, Path = /srv/share/a#b.csv }
  at:   07:30

> D2026
  Incomplete
  [1..5) IncompleteValue: Value of 'Due (D)' is not complete.

> D20261340
  Invalid
  [1..9) InvalidValue: Invalid value '20261340' for 'Due (D)': no such date.
```
