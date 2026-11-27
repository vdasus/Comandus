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
