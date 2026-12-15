namespace UniversoLuma.Runtime;

/// <summary>Persistence boundary for world snapshots.</summary>
public interface IWorldSnapshotStore
{
    ValueTask<WorldSnapshot?> LoadAsync(string worldId, CancellationToken cancellationToken = default);
    ValueTask SaveAsync(WorldSnapshot snapshot, CancellationToken cancellationToken = default);
}
