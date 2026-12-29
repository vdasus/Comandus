# Decisions

## 2026-11-27 Parsing only, binding made easy

The library turns a string into a typed command list; it does not bind to UI. Binding is easy through three layers over the result: typed field handles (`result.Get(field)`), `Bind<T>()` / `BindTo(obj)` with `[Comandus("AK")]` overrides, and callbacks (`result.Apply(field, v => ...)`). **Why:** the library stays UI-agnostic; handles are AOT- and refactor-safe, reflection binding is the convenience path.

## 2026-11-27 Schema sets with automatic selection

Schemas are grouped in a schema set, like `CommandSet` in Optionus. The first key of the input selects the schema; the caller can also select one explicitly. **Why:** one system serves several forms (`TP...`, `HTTP...`, `AK...`) from one input box.

## 2026-11-27 Fluent C# API for schemas

Schemas are defined in C# with a fluent API. JSON schemas, attribute schemas and a source generator come after v1. **Why:** smallest useful surface first; configuration without recompiling is not needed yet.

## 2026-11-27 Where a value ends

Typed values end by themselves (digits, money, enum codes). Free `Text` ends at the separator or at end of input; ending at the next known key is opt-in per field. Separator `#` by default, configurable per schema set; `##` is a literal `#`. **Why:** ending text at the next key breaks on values that contain a key (`ASNX` with key `SN`).

## 2026-11-27 Keys first, then pattern fields

At each position keys are tried first, by longest match; then keyless pattern fields (regex plus validator) in declared order. More than one matching pattern is an ambiguity diagnostic, never a guess. Key prefix conflicts are checked at build time: safe ones warn, unresolvable ones throw. **Why:** schema errors reach the author, not the operator.

## 2026-11-27 Case and whitespace

Keys are case-insensitive; values keep the case as typed. Whitespace between tokens is ignored, whitespace inside `Text` is kept. **Why:** operators add spaces for readability.

## 2026-11-27 Built-in value types

`Digits` (fixed length, range, or greedy), `Integer`, `Decimal`, `Money`, `Text`, `Regex`, `Enum` / lookup, custom types through a delegate. `Email`, `Url`, `Path` are not built in. `Money`: digits only are minor units, with `.` or `,` major units; currency suffix optional, default currency and suffix map in the schema. **Why:** covers the known scenarios; the rest is a delegate away.

## 2026-11-27 Cardinality, required fields, defaults

A field is `Single` (a repeat is a diagnostic, not an overwrite) or `Many`; it can be `Required` and have a default value. **Why:** silent overwrites hide operator mistakes.

## 2026-11-27 Tolerant parsing with token states

`Parse` never throws on bad input. It returns a partial result and diagnostics (position, stable code, default English message; messages replaced through a resolver delegate). Each token is `Complete`, `Incomplete` or `Invalid`; `Regex` fields are only `Complete` or `Invalid` unless the author supplies a prefix predicate. After `Unrecognized` input the parser skips to the next separator or known key and continues. **Why:** a live preview must tell "still typing" from "wrong", and one typo must not kill the preview.

## 2026-11-27 Designed for completion, not shipping it in v1

The result keeps tokens with spans and the parser state at the end of input (keys and fields still possible). A public `GetCompletions(input, caret)` comes later on this data. **Why:** completion is certain to come; retrofitting the parser state later costs more.

## 2026-11-27 Immutable, thread-safe schemas

After `Build()` schemas and schema sets are immutable and thread-safe; `Parse` is stateless. **Why:** one instance per application, safe as a DI singleton.

## 2026-11-27 Generic core, domain rules in examples

The core holds no domain rules. Lithuanian personal code, car plates and policy types live in `examples/` and tests. **Why:** the package must fit any repetitive data entry, not one insurer.

## 2026-11-27 Examples as runnable projects

`examples/` holds one runnable console project per scenario plus a Blazor demo that fills a form live; all build in CI. Scenarios are listed in the README. **Why:** the library is only useful if writing and using schemas is easy; the examples prove it and do not go stale.

## 2026-11-27 Package layout, license, versioning

Package ID `Comandus`, `netstandard2.0;net10.0`, no runtime dependencies, layout as in Optionus (symbols, README and icon in the package). MIT license, copyright `vdasus`. Semantic Versioning 2.0.0: first release `0.1.0`, `1.0.0` after the completion API; not for production use before `1.0.0`. Tests: xUnit v3, AutoFixture, FluentAssertions 7.x, NSubstitute. NuGet publish from GitHub Actions on a tag. **Why:** MIT gives no warranty and requires only attribution; FluentAssertions 8+ is not free.

## 2026-11-27 Schema selector is the first declared key

With several schemas, each schema's first declared keyed field is its selector, and the input must start with it. Two schemas with the same selector fail at build time. **Why:** one deterministic rule; "any key of the schema" would make selection ambiguous between schemas that share keys.

## 2026-11-27 Validators on any field

`Field<T>.Validate(isValid, error)` adds a check on the read value (e.g. a personal code checksum); a failed check is an `InvalidValue` with the error as `Diagnostic.Detail`. A pattern field that reads part of the input and rejects it is reported as `InvalidValue` for that field, not as `Unrecognized`. **Why:** a checksum should not need a full custom matcher; the operator needs the reason, not "unrecognized".

## 2026-11-27 Error recovery stops at the next meaningful token

After an invalid value or unrecognized input the parser skips to the next separator, a key whose value reads valid, a complete pattern value, or a key being typed at the end of the input. Error spans exclude trailing whitespace. A matcher or converter that throws becomes `InvalidValue`. **Why:** a bare one-letter key also matches inside bad text; a live UI must not highlight the key the operator is typing as part of an error; `Parse` never throws on bad input.

## 2026-11-27 ReSharper suggestions: primary constructors only

Of the ReSharper modernizations, only primary constructors are kept (`Parser`, `RawMatch`, `Money`, `ComandusAttribute`). Collection expressions, ternary-throw guards and empty `<exception>` doc stubs were reverted. `Comandus.sln.DotSettings` is committed for the shared dictionary. **Why:** the owner's choice; guard clauses read more clearly than ternary throws, and empty exception tags documented exceptions that are never thrown.

## 2026-11-27 Money rejects more fraction digits than the currency has

`Money` with a decimal separator accepts at most `minorDigits` fraction digits; `100.555` or `1,000` (for 2 minor digits) is `InvalidValue`. `,` stays a decimal separator, never a thousands separator. **Why:** silently keeping sub-cent amounts or reading `1,000` as one euro corrupts amounts without a visible error.

## 2026-11-27 Binding is lossless; defaults and first value stay

`BindTo` throws `InvalidOperationException` when a numeric conversion changes the value (`2.5` to `int`, `300` to `byte`); text to number (`Digits` `"0123"` to `int`) stays allowed. An absent field with a default binds the default; a field typed several times binds the first value to a single-value property. **Why:** silent rounding loses data; defaults and first-value binding are intended and tested behaviour, so the doc was corrected instead of the code.

## 2026-11-27 Parse stays linear and never throws on misbehaving callbacks

The parser clamps a custom matcher's length to the input, treats a zero-length `Complete` (including `default(ValueMatch<T>)`) as `InvalidValue`, ignores exceptions from the `WithMessages` resolver, and bounds "key still being typed" checks by the longest key instead of copying the rest of the input at every position. `SchemaSetBuilder.Build` freezes schemas only after all checks pass. **Why:** a buggy callback hung the parser or threw out of `Parse`; 80 000 characters of junk took 3.3 s (now about 20 ms), which matters when a server parses untrusted input.

## 2026-12-03 Text binds to an enum by member name only; no comma in text to fractional numbers

`BindTo` binds a text value to an enum property only when it equals a member name (case-insensitive); a number (`99`) or a list (`R1,Kasko`) throws `InvalidOperationException`. Text with `,` bound to `decimal`, `double` or `float` throws too. **Why:** `Enum.Parse` produced undefined members or bitwise combinations, and `Convert.ChangeType` read `1,5` as 15, while the parser reads `,` as a decimal separator; both were silent data corruption.

## 2026-12-03 Regex prefix predicate sees at most 255 characters

A regex field's `isPrefix` predicate is called only when the rest of the input, trailing whitespace excluded, is shorter than 256 characters (`Matchers.MAX_PREFIX_LENGTH`). **Why:** passing the whole rest at every position during recovery made parsing quadratic (40 000 characters took 200 ms instead of 5 ms); a value still being typed is never that long.

## 2026-12-03 Release workflow: unprivileged build job, separate publish job

`release.yml` builds, tests and packs in a job with `contents: read` and `persist-credentials: false`, and hands the packages over as an artifact to a `publish` job that alone has `id-token: write` and `contents: write` and runs no build. **Why:** build and test run third-party package code; in one job that code could mint the NuGet OIDC token or use the write token.

## 2026-12-15 Input length is capped, 10 000 characters by default

`SchemaSet.MaxInputLength` (`WithMaxInputLength`) bounds the input; a longer one is not parsed and gives a single `InputTooLong` diagnostic. This corrects "Parse stays linear" (2026-11-27): that holds for short values only. **Why:** recovery runs matchers at every position, and unbounded ones (validated `Text`, keyless `Integer` or `Money`, a regex with `+`) read to the end each time; 80 000 characters took 3 to 8 s. A cap also bounds the author's own regexes and matchers; nobody types 10 000 characters.

## 2026-12-15 Text with more than one reading does not bind; numbers are never rounded

`BindTo` binds text to `DateTime` only when it starts with `yyyy-MM-dd`, and to `double` or `float` only when the number is finite. `Decimal` and `Money` with a fraction accept at most 28 significant digits. A field name equal to the key of another field fails at build time. **Why:** `03.04.2026` was bound as 4 March, large amounts were rounded, and such a name bound the wrong field, all without an error.

## 2026-12-29 Regex fields share a time limit of one second per parse

All `Regex` fields together may take about one second in one `Parse` (`Matchers.RegexTimeLimit`), which is also the timeout of a single match; after that they give `InvalidValue`. This corrects "Input length is capped" (2026-12-15): the length cap alone does not bound an author's regex. **Why:** backtracking can grow exponentially with the length, and recovery repeats a slow match at every position. `RegexOptions.NonBacktracking` is no way out: it does not support the `\G` anchor the matcher uses.

## 2026-12-29 Text that binding would change does not bind

`BindTo` throws for text bound to `decimal` with a fraction and more than 28 significant digits, for a whole number that `double` or `float` cannot hold exactly, and for a `DateTime` with a time zone (`Z`, `+05:00`). Fractions bound to `double` or `float` stay allowed. A struct target is filled and returned. **Why:** numbers were rounded and dates moved to the machine's time zone without an error; fractions such as `0.1` are never exact in binary.
