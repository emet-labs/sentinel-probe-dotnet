using System;
using System.IO;
using System.Threading.Tasks;
using Sentinel.Probe.Sdk.Emission;
using Sentinel.Probe.Sdk.Otlp;
using Xunit;

namespace Sentinel.Probe.Sdk.Tests;

public sealed class EpochStateFileTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("sentinel-epoch-");

    private string StatePath => Path.Combine(_directory.FullName, "epoch");

    public void Dispose() => _directory.Delete(recursive: true);

    private static CompletenessHeartbeat Heartbeat(SequenceAllocator sequence, bool accept) =>
        new(
            sequence,
            (_, _) => accept ? Task.CompletedTask : Task.FromException(new InvalidOperationException("refused")),
            null,
            TimeProvider.System,
            TimeSpan.Zero);

    // One process lifetime: take the state, emit one Event, shut down.
    private async Task<(ulong Epoch, ulong? Predecessor, bool Saved)> RunAsync(bool accept)
    {
        var predecessor = EpochStateFile.Take(StatePath);
        var sequence = new SequenceAllocator(previousEpoch: predecessor);
        using var heartbeat = Heartbeat(sequence, accept);
        sequence.MarkExported(sequence.Allocate());
        var epoch = sequence.Declaration().Epoch;
        var reports = await heartbeat.ShutdownAsync();
        return (epoch, predecessor, EpochStateFile.Save(StatePath, sequence.Declaration(), reports));
    }

    [Fact]
    public async Task AnAcceptedSealedEpochIsCarriedIntoTheNextRunOnce()
    {
        var first = await RunAsync(accept: true);
        Assert.Null(first.Predecessor);
        Assert.True(first.Saved);

        // Sentinel refuses the next run's close: nothing is left to claim.
        var second = await RunAsync(accept: false);
        Assert.Equal(first.Epoch, second.Predecessor);
        Assert.True(second.Epoch > first.Epoch);
        Assert.False(second.Saved);
        Assert.False(File.Exists(StatePath));

        Assert.Null((await RunAsync(accept: true)).Predecessor);
    }

    [Fact]
    public async Task AnEpochWithAnUnexportedSlotIsNotSaved()
    {
        var sequence = new SequenceAllocator();
        using var heartbeat = Heartbeat(sequence, accept: true);
        sequence.Allocate();
        var reports = await heartbeat.ShutdownAsync();

        Assert.False(EpochStateFile.Save(StatePath, sequence.Declaration(), reports));
        Assert.False(File.Exists(StatePath));
    }

    [Fact]
    public void AnUnreadableFileIsRefusedAndRemoved()
    {
        File.WriteAllText(StatePath, "0\n");

        Assert.Throws<InvalidDataException>(() => EpochStateFile.Take(StatePath));
        Assert.Null(EpochStateFile.Take(StatePath));
    }
}
