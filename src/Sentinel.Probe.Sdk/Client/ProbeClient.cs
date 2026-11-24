using System;
using System.Threading.Tasks;
using Emet.Sentinel.Model.V1;
using Emet.Sentinel.Probe.V1;
using Sentinel.Probe.Sdk.Enforcement;
using Sentinel.Probe.Sdk.Otlp;
using Sentinel.Probe.Sdk.Proto;

namespace Sentinel.Probe.Sdk.Client;

// ProbeClient — the .NET analog of sdk/go/client/client.go (mirrors probe-client.ts).
//
// Owns the Probe's filter state and builds decision requests against it. Safe for concurrent use:
// all mutable state lives behind FilterStore's volatile reference.
public sealed class ProbeClient
{
    /// <summary>Describes the Probe's identity and the Sentinel it talks to.</summary>
    public sealed class Config
    {
        /// <summary>The Probe's source_handle, stamped into DecideRequest.source_handle.</summary>
        public string SourceHandle { get; set; } = "";

        /// <summary>
        /// The OTLP base URL the host passes to its exporter; ProbeClient never dials it. The field
        /// exists for parity with the reference's sentinelBaseUrl and so a host keeps its endpoint
        /// configuration in one struct.
        /// </summary>
        public string SentinelBaseURL { get; set; } = "";

        /// <summary>Optionally seeds the store before the first push, e.g. from a local cache.</summary>
        public EventFilter? InitialFilter { get; set; }
    }

    private readonly Config _config;
    private readonly FilterStore _store;
    private readonly DecideFunc? _decide;

    /// <summary>
    /// Builds a detect-only ProbeClient: it holds Filters, and <see cref="DecideFunc()"/> returns
    /// an error for every request, so the gate applies its fail mode and never permits.
    /// </summary>
    public ProbeClient(Config config)
        : this(config, (DecideFunc?)null)
    {
    }

    /// <summary>
    /// Builds a ProbeClient whose <see cref="DecideFunc()"/> waits on the OTLP log receiver for
    /// each DecideResponse (<see cref="Enforcement.Gate.FromLogReceiver"/>). Nothing dials the
    /// Decide RPC.
    /// </summary>
    public ProbeClient(Config config, OtlpLogReceiver receiver)
        : this(config, Gate.FromLogReceiver(receiver))
    {
    }

    /// <summary>
    /// Builds a ProbeClient over any decision source shaped as the gate's Decide dependency, for
    /// example a stub in tests.
    /// </summary>
    public ProbeClient(Config config, DecideFunc? decide)
    {
        _config = config;
        _store = new FilterStore(config.InitialFilter);
        _decide = decide;
    }

    /// <summary>Returns the EventFilter for this source, or null before the first refresh.</summary>
    public EventFilter? CurrentFilter() => _store.Get();

    /// <summary>
    /// Returns the held filter epoch, the value a Probe stamps into
    /// ProducerEvent.acknowledged_filter_epoch. null means no epoch is held; it does not mean 0.
    /// </summary>
    public ulong? AcknowledgedEpoch() => _store.Epoch();

    /// <summary>
    /// Swaps in a new EventFilter, reporting whether the store was actually updated. Where the new
    /// filter comes from is out of SDK scope: in v1 Sentinel pushes filters (ADR-0006) and no push
    /// RPC exists in decision.proto, so the host calls SetFilter when a push arrives.
    /// </summary>
    public bool SetFilter(EventFilter? filter) => _store.Set(filter);

    /// <summary>Reports whether an announced epoch warrants fetching a new filter.</summary>
    public bool RefreshOnEpoch(ulong? newEpoch) => _store.ShouldRefresh(newEpoch);

    /// <summary>
    /// Builds a DecideRequest against the held filter epoch. The event must already have been
    /// projected by ApplyFilter; this method does not project, exactly as the reference does not.
    /// remainingBudgetNs is null when the caller set no latency budget.
    /// </summary>
    public DecideRequest BuildDecideRequest(
        ProducerEvent @event,
        string requestId,
        string idempotencyKey,
        ulong? remainingBudgetNs)
    {
        var request = new DecideRequest
        {
            RequestId = requestId,
            IdempotencyKey = idempotencyKey,
            SourceHandle = _config.SourceHandle,
            ProducerEvent = @event,
        };
        // Both fields are proto3 `optional`: null leaves them absent rather than 0.
        request.SetFilterEpoch(_store.Epoch());
        request.SetRemainingTransportBudgetNanoseconds(remainingBudgetNs);
        return request;
    }

    /// <summary>The configured source handle, stamped into every DecideRequest.</summary>
    public string SourceHandle() => _config.SourceHandle;

    /// <summary>
    /// The decision source in the shape the enforcement gate's Decide dependency expects. Without
    /// one, every request yields an <see cref="InvalidOperationException"/> outcome and the gate
    /// applies its fail mode.
    /// </summary>
    public DecideFunc DecideFunc() => _decide ?? NotConfigured;

    private static Task<DecideOutcome> NotConfigured(DecideRequest request, System.Threading.CancellationToken cancellationToken) =>
        Task.FromResult(new DecideOutcome(null, new InvalidOperationException("DecideResponse receiver is not configured")));
}
