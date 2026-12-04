# Changelog

## Unreleased

### Added

- `EpochStateFile.Take` and `EpochStateFile.Save` keep the sealed Sequence Epoch in a file across
  a clean restart, so it needs no `rearm-activation` (EME-532).

### Changed

- `OtlpLogReceiver` allows any number of decision waits per request id (#535): one
  DecideResponse resolves them all, and an expiry or a cancellation releases only its own. A
  second concurrent wait no longer throws.
- Every answer is stored and kept for later asks, even one that resolved a wait, and the latest
  answer for an id wins: a re-delivered DecideResponse is accepted (200) instead of refused
  (#536).
- A DecideResponse with an unspecified action, once its request id matched, still answers 400,
  and now also fails every pending wait for that id at once, and later asks, until a valid
  answer replaces it (#536).
- A remaining Transport Budget under 1 ms counts as elapsed: no timer is armed (#536).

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
