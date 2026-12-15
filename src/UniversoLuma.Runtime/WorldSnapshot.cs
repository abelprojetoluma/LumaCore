namespace UniversoLuma.Runtime;

/// <summary>Durable minimal state of one world runtime.</summary>
public sealed record WorldSnapshot(
    string WorldId,
    long LastSequence,
    IReadOnlyList<string> ProcessedEventIds,
    DateTimeOffset UpdatedAt);
