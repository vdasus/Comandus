# ExportSinks

Export commands typed as one string, turned into a list of job objects:
`HTTPhttps://api.example.com#BD=id1SNEXCc:\temp#REPuser@example.lt`.

Shows:

- `Text` values that end at `#` (URL, folder, e-mail); `##` is a literal `#`;
- `EndsAtNextKey()` for the body, which is followed directly by the next key (`BD=id1SNEXC...`);
  a body that contains a key (`SNEXC`, `REP`, `HTTP`, `BD=`) is cut there, so use it only where needed;
- `Many` fields (`SNEXC`, `REP`) read with `GetAll`;
- a repeated single field (`HTTP`) is a `Duplicate` diagnostic, not an overwrite.

## Run

```bash
dotnet run --project examples/ExportSinks
dotnet run --project examples/ExportSinks -- 'HTTPhttps://api.example.com#BD=id1SNEXCc:\temp#REPuser@example.lt'
```

## Sample output

```text
HTTPhttps://api.example.com#BD=id1SNEXCc:\temp#REPuser@example.lt  ->  Complete
  HttpJob { Url = https://api.example.com, Body = id1 }
  ExcelJob { Folder = c:\temp }
  ReportJob { Recipients = user@example.lt }

HTTPhttps://a.example.com#HTTPhttps://b.example.com  ->  Invalid
  [26..51) Duplicate: Field 'HttpUrl (HTTP)' is given more than once.

SNEXCc:\temp#RE  ->  Incomplete
  [13..15) IncompleteKey: Key not complete: 'RE'.
```
