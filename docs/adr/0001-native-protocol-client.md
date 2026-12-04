# 0001 — Speak herdr-core's own protocol

**Status:** accepted (2026-11-08); built in 0.1.0.

Proven by M0: direct pipe and `hc connect` both pass on hc 0.1.18.

**Context.** herdr-core has no HTTP API. It speaks newline-delimited JSON-RPC 2.0 over a Unix
socket, a Windows named pipe or `hc connect` (stdio), and after `hello {framed:true}` switches to a
multiplexed binary frame format: `[channel u32][kind u8][len u32][payload]`, channel 0 for JSON-RPC,
other channels for terminal streams and event subscriptions with credit-based flow control.

**Decision.** `HerdrNet` implements the transport, framing and JSON-RPC itself: a reader loop that
parses frames, correlates replies by id, and registers a stream's channel the moment its reply is
parsed (the core sends the first stream frame right after the reply). No Refit (there is no REST),
no StreamJsonRpc (it would not own channel 0's framing or the registration ordering).

**Consequences.** ~1,000 lines of protocol code we own and test against a scripted in-memory core
(`FakeCore`). Byte-exact control over credit, CLOSE and mode switching. Protocol changes arrive as
new OpenRPC documents; the generation guards breaking ones.
2026-12-04: that code and its tests (`FakeCore`) live with the `HerdrNet` package, which this repo
takes from nuget.org (its version in `Directory.Packages.props`); none of it is in this repo.

**Alternatives.** StreamJsonRpc over a custom stream splitter (two ownership models for one pipe);
shelling out to `hc` per call (no streams, ~20 ms per process); a generated client from OpenRPC
(no generator handles the framed streams).
