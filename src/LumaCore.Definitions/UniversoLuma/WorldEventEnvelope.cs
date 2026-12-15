using System.Text.Json;

namespace LumaCore.Definitions.UniversoLuma;

/// <summary>
/// Versioned event metadata for the authoritative world event stream.
/// Event handlers must be idempotent by EventId and Sequence.
/// </summary>
public sealed record WorldEventEnvelope
{
    public const int CurrentSchemaVersion = 1;
    public const int MaximumPayloadCharacters = 64_000;

    public int SchemaVersion { get; }
    public string EventId { get; }
    public string WorldId { get; }
    public string EventType { get; }
    public long Sequence { get; }
    public DateTimeOffset OccurredAt { get; }
    public string PayloadJson { get; }

    public WorldEventEnvelope(
        string eventId,
        string worldId,
        string eventType,
        long sequence,
        DateTimeOffset occurredAt,
        string payloadJson,
        int schemaVersion = CurrentSchemaVersion)
    {
        if (schemaVersion != CurrentSchemaVersion)
            throw new ArgumentOutOfRangeException(nameof(schemaVersion), "Unsupported world event schema version.");
        EventId = Validate(eventId, nameof(eventId));
        WorldId = Validate(worldId, nameof(worldId));
        EventType = Validate(eventType, nameof(eventType));
        if (sequence < 0) throw new ArgumentOutOfRangeException(nameof(sequence));
        if (string.IsNullOrWhiteSpace(payloadJson) || payloadJson.Length > MaximumPayloadCharacters)
            throw new ArgumentException("Payload must be non-empty and at most 64000 characters.", nameof(payloadJson));
        using (JsonDocument.Parse(payloadJson)) { }

        SchemaVersion = schemaVersion;
        Sequence = sequence;
        OccurredAt = occurredAt;
        PayloadJson = payloadJson;
    }

    private static string Validate(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 128 || value != value.Trim())
            throw new ArgumentException("Value must be non-empty, trimmed, and at most 128 characters.", name);
        return value;
    }
}
