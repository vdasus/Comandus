# Gotchas

## NuGet package ID `Commandus` is taken

**Cause:** `Commandus` (double m) is an existing nuget.org package of another owner (versions 1.0.0 to 2.3.1). **Fix:** the project uses `Comandus` (single m) for the repository, namespace and package ID.

## Lithuanian personal code example with 12 digits

**Cause:** the first draft used `371062070050`; a Lithuanian personal code (asmens kodas) has 11 digits, so `Digits(11)` rejects it. **Fix:** use 11-digit codes with a valid check digit in examples, e.g. `37106207008` (`37106207005` fails the checksum).
