# Gotchas

## NuGet package ID `Commandus` is taken

**Cause:** `Commandus` (double m) is an existing nuget.org package of another owner (versions 1.0.0 to 2.3.1). **Fix:** the project uses `Comandus` (single m) for the repository, namespace and package ID.

## Lithuanian personal code example with 12 digits

**Cause:** the first draft used `371062070050`; a Lithuanian personal code (asmens kodas) has 11 digits, so `Digits(11)` rejects it. **Fix:** use 11-digit codes with a valid check digit in examples, e.g. `37106207008` (`37106207005` fails the checksum).

## Custom matcher returning `default(ValueMatch<T>)` hung the parser

**Cause:** `ParseState.Complete` is enum value 0, so `default(ValueMatch<T>)` reads as Complete with length 0 and the parser never advanced. **Fix:** `Field<T>.Match` turns a zero-length Complete into Invalid; keep that check if `ParseState` or `ValueMatch` change.

## FluentAssertions `OnlyContain` fails on an empty collection

**Cause:** `OnlyContain(predicate)` in FluentAssertions 7 requires at least one item. **Fix:** to assert "no item breaks the rule", use `NotContain(x => !rule(x))`.

## xUnit1069 warning on a test with `Timeout`

**Cause:** xUnit v3 wants timed tests to observe cancellation. **Fix:** pass `TestContext.Current.CancellationToken`, e.g. `await Task.Run(() => set.Parse(input), TestContext.Current.CancellationToken);`.
