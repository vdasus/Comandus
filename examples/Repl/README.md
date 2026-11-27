# Repl

An interactive loop for trying a policy schema: for each line it prints the commands, every token with its
state, each diagnostic with a caret line under its span, and the fields that may still be typed
(`AvailableFields`). Diagnostic messages are in Lithuanian, replaced through `WithMessages` by
`DiagnosticCode`. The plate field passes a prefix predicate to `Regex`, so a half-typed plate is
`Incomplete`, not `Invalid`.

## Run

```bash
dotnet run --project examples/Repl            # interactive; an empty line exits
dotnet run --project examples/Repl -- --demo  # built-in inputs, then exit
```

With redirected standard input the program also runs the built-in inputs and exits.

## Sample

```text
> AK3710620
  būsena: Incomplete
  žetonai: AK:Complete 3710620:Incomplete
  AK3710620
    ^^^^^^^ IncompleteValue: Lauko 'AsmensKodas (AK)' reikšmė dar neužbaigta.
  galima: AK, NR, TP, SUM, REP

> AK37106207008 ??? NRGGG123
  būsena: Invalid
  AsmensKodas  = 37106207008
  Numeris      = GGG123
  žetonai: AK:Complete 37106207008:Complete ??? :Invalid NR:Complete GGG123:Complete
  AK37106207008 ??? NRGGG123
                ^^^^ Unrecognized: Neatpažinta įvestis '??? '.
  galima: TP, SUM, REP
```
