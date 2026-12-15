using LumaCore.Definitions.UniversoLuma;
using UniversoLuma.Runtime;
using Xunit;
using Xunit;

namespace UniversoLuma.Runtime.Tests;

public sealed class WorldRuntimeTests
{
    [Fact]
    public async Task RuntimeStartsAndPersistsInitialSnapshot()
    {
        var store = new MemorySnapshotStore();
        var runtime = new WorldRuntime(store);

        await runtime.StartAsync("world-alpha");

        Assert.True(runtime.IsStarted);
        Assert.Equal("world-alpha", runtime.WorldId);
        Assert.NotNull(store.Snapshot);
        Assert.Equal(0, store.Snapshot.LastSequence);
    }

    [Fact]
    public async Task RuntimeProcessesEventsIdempotentlyAndRestoresSnapshot()
    {
        var store = new MemorySnapshotStore();
        var runtime = new WorldRuntime(store);
        await runtime.StartAsync("world-alpha");
        var item = CreateEvent("event-1", 1);

        Assert.True(await runtime.ProcessEventAsync(item));
        Assert.False(await runtime.ProcessEventAsync(item));

        var restored = new WorldRuntime(store);
        await restored.StartAsync("world-alpha");
        Assert.Equal(1, restored.LastSequence);
        Assert.False(await restored.ProcessEventAsync(item));
    }

    [Fact]
    public async Task PausedRuntimeRejectsEventsUntilResumed()
    {
        var runtime = new WorldRuntime(new MemorySnapshotStore());
        await runtime.StartAsync("world-alpha");
        runtime.Pause();

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await runtime.ProcessEventAsync(CreateEvent("event-1", 1)));

        runtime.Resume();
        Assert.True(await runtime.ProcessEventAsync(CreateEvent("event-1", 1)));
    }

    [Fact]
    public async Task RuntimeRejectsOutOfOrderEvents()
    {
        var runtime = new WorldRuntime(new MemorySnapshotStore());
        await runtime.StartAsync("world-alpha");

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await runtime.ProcessEventAsync(CreateEvent("event-2", 2)));
    }


    [Fact]
    public async Task FailedPersistenceDoesNotAdvanceInMemorySequence()
    {
        var store = new MemorySnapshotStore();
        var runtime = new WorldRuntime(store);
        await runtime.StartAsync("world-alpha");
        store.FailWrites = true;

        await Assert.ThrowsAsync<IOException>(async () =>
            await runtime.ProcessEventAsync(CreateEvent("event-1", 1)));

        Assert.Equal(0, runtime.LastSequence);
        store.FailWrites = false;
        Assert.True(await runtime.ProcessEventAsync(CreateEvent("event-1", 1)));
        Assert.Equal(1, runtime.LastSequence);
    }

    private static WorldEventEnvelope CreateEvent(string id, long sequence) =>
        new(id, "world-alpha", "world.tick", sequence, DateTimeOffset.UtcNow, "{}");

    private sealed class MemorySnapshotStore : IWorldSnapshotStore
    {
        public WorldSnapshot? Snapshot { get; private set; }\n        public bool FailWrites { get; set; }

        public ValueTask<WorldSnapshot?> LoadAsync(string worldId, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Snapshot?.WorldId == worldId ? Snapshot : null);

        public ValueTask SaveAsync(WorldSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            if (FailWrites) throw new IOException("Simulated snapshot persistence failure.");
            Snapshot = snapshot;
            return ValueTask.CompletedTask;
        }
    }
}
