using System.Text.Json;

namespace UniversoLuma.Runtime;

/// <summary>Stores each world snapshot as an atomic JSON file.</summary>
public sealed class JsonFileWorldSnapshotStore(string directoryPath) : IWorldSnapshotStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly string _directoryPath = string.IsNullOrWhiteSpace(directoryPath)
        ? throw new ArgumentException("A snapshot directory is required.", nameof(directoryPath))
        : Path.GetFullPath(directoryPath);

    public async ValueTask<WorldSnapshot?> LoadAsync(string worldId, CancellationToken cancellationToken = default)
    {
        var path = GetPath(worldId);
        if (!File.Exists(path)) return null;
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<WorldSnapshot>(stream, JsonOptions, cancellationToken);
    }

    public async ValueTask SaveAsync(WorldSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Directory.CreateDirectory(_directoryPath);
        var path = GetPath(snapshot.WorldId);
        var temporaryPath = path + ".tmp";
        await using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true))
        {
            await JsonSerializer.SerializeAsync(stream, snapshot, JsonOptions, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }

        File.Move(temporaryPath, path, overwrite: true);
    }

    private string GetPath(string worldId)
    {
        if (string.IsNullOrWhiteSpace(worldId) || worldId.Length > 128 || worldId != worldId.Trim())
            throw new ArgumentException("World identifier is invalid.", nameof(worldId));
        var safeName = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(worldId)));
        return Path.Combine(_directoryPath, safeName + ".json");
    }
}
