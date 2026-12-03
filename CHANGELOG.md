# Changelog

## Unreleased

## 0.2.0 - 2026-12-03

Pre-MVP milestone 1.

### Breaking

- The Connect transport is removed (#462). Sentinel serves no `SentinelDecisionService.Decide`
  RPC; the enforcement gate reads each DecideResponse from `OtlpLogReceiver` (ADR-0040).
  - `Client/SentinelTransport.cs` and `Connect/ConnectError.cs` are deleted, and with them
    `SentinelTransport`, `SentinelTransportOptions`, `ISentinelDecisionServiceClient`,
    `DecideResult`, `ConnectException` and `ConnectCode`. The gate no longer renders a
    `connect-<code>: …` audit reason.
  - `ProbeClient` no longer requires a decider. Its constructors are `ProbeClient(Config)`
    (detect-only), `ProbeClient(Config, OtlpLogReceiver)` (decisions from
    `Gate.FromLogReceiver`) and `ProbeClient(Config, DecideFunc?)` (any source, e.g. a test
    stub). Without a source, `DecideFunc()` yields an `InvalidOperationException` outcome
    ("DecideResponse receiver is not configured"), so the gate applies its fail mode.
  - `ProbeClient.Decider()` and the static `ProbeClient.DecideFunc(ISentinelDecisionServiceClient)`
    are removed.
  - `Config.SentinelBaseURL` is documented as the OTLP base URL the host passes to its exporter;
    `ProbeClient` never dials it.
