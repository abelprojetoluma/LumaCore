using LumaCore.Definitions.UniversoLuma;

namespace UniversoLuma.Runtime;

/// <summary>
/// Minimal deterministic world host. AI is deliberately not a dependency of this runtime.
/// </summary>
public sealed class WorldRuntime(IWorldSnapshotStore snapshotStore)
{
    private readonly IWorldSnapshotStore _snapshotStore = snapshotStore ?? throw new ArgumentNullException(nameof(snapshotStore));
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly HashSet<string> _processedEventIds = new(StringComparer.Ordinal);
    private string? _worldId;

    public bool IsStarted { get; private set; }
    public bool IsPaused { get; private set; }
    public long LastSequence { get; private set; }
    public string? WorldId => _worldId;

    public async ValueTask StartAsync(string worldId, CancellationToken cancellationToken = default)
    {
        ValidateWorldId(worldId);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (IsStarted) throw new InvalidOperationException("World runtime is already started.");
            var snapshot = await _snapshotStore.LoadAsync(worldId, cancellationToken);
            if (snapshot is null)
                await _snapshotStore.SaveAsync(
                    new WorldSnapshot(worldId, 0, Array.Empty<string>(), DateTimeOffset.UtcNow),
                    cancellationToken);

            _worldId = worldId;
            LastSequence = snapshot?.LastSequence ?? 0;
            _processedEventIds.Clear();
            if (snapshot is not null)
                foreach (var eventId in snapshot.ProcessedEventIds) _processedEventIds.Add(eventId);
            IsPaused = false;
            IsStarted = true;
        }
        finally { _gate.Release(); }
    }

    public void Pause()
    {
        EnsureStarted();
        IsPaused = true;
    }

    public void Resume()
    {
        EnsureStarted();
        IsPaused = false;
    }

    public async ValueTask<bool> ProcessEventAsync(WorldEventEnvelope worldEvent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(worldEvent);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            EnsureStarted();
            if (IsPaused) throw new InvalidOperationException("World runtime is paused.");
            if (!string.Equals(worldEvent.WorldId, _worldId, StringComparison.Ordinal))
                throw new InvalidOperationException("Event belongs to a different world.");
            if (_processedEventIds.Contains(worldEvent.EventId)) return false;
            if (worldEvent.Sequence != LastSequence + 1)
                throw new InvalidOperationException($"Expected event sequence {LastSequence + 1}, received {worldEvent.Sequence}.");

            var nextEventIds = _processedEventIds.Append(worldEvent.EventId).ToArray();
            await _snapshotStore.SaveAsync(
                new WorldSnapshot(_worldId!, worldEvent.Sequence, nextEventIds, DateTimeOffset.UtcNow),
                cancellationToken);

            _processedEventIds.Add(worldEvent.EventId);
            LastSequence = worldEvent.Sequence;
            return true;
        }
        finally { _gate.Release(); }
    }

    private void EnsureStarted()
    {
        if (!IsStarted) throw new InvalidOperationException("World runtime has not been started.");
    }

    private static void ValidateWorldId(string worldId)
    {
        if (string.IsNullOrWhiteSpace(worldId) || worldId.Length > 128 || worldId != worldId.Trim())
            throw new ArgumentException("World identifier is invalid.", nameof(worldId));
    }
}
