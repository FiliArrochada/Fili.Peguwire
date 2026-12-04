# 0002 — One SDK package, hand-written models checked against the schema

**Status:** accepted (2026-11-08); built in 0.1.0.

**Context.** herdr-core publishes an OpenRPC document per release, and its API only grows within a
protocol generation. The SDK must be strongly typed, UI-free and usable by other .NET clients.

**Decision.** One package, `HerdrNet` (net10.0, MIT, depends only on
`Microsoft.Extensions.Logging.Abstractions`). Models are written by hand with a source-generated
JSON context (snake_case). `SchemaContractTests` fail when a wire name the client uses is not in
the vendored schema, or a field the schema requires is not modelled. Open word sets (`state`,
`reason`, event types, error kinds) stay strings with constants. Package version = API version.
No agent entity: the core has none.

**Consequences.** Readable models with docs and sensible defaults; drift caught by tests, not by
users. New methods are a small hand-written step; until then `RawCallAsync` reaches them.
2026-12-04: the package and `SchemaContractTests` live in their own repository; this repo only
references `HerdrNet` from nuget.org (its version in `Directory.Packages.props`).

**Alternatives.** Code generation from OpenRPC (no mature .NET generator; generated names and
nullability would leak into the app); several packages (Abstractions/Core/DI) with no consumer
needing the split yet.
