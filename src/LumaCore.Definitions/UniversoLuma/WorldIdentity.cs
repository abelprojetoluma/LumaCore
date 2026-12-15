namespace LumaCore.Definitions.UniversoLuma;

/// <summary>
/// Stable identifiers for an Universo Luma instance and an in-world character.
/// The Avatar identity is deliberately distinct from the Luma.AI Núcleo identity.
/// </summary>
public sealed record WorldIdentity
{
    public string WorldId { get; }
    public string AvatarId { get; }

    public WorldIdentity(string worldId, string avatarId)
    {
        WorldId = Validate(worldId, nameof(worldId));
        AvatarId = Validate(avatarId, nameof(avatarId));
    }

    private static string Validate(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 128 || value != value.Trim())
            throw new ArgumentException("Identifier must be non-empty, trimmed, and at most 128 characters.", name);
        return value;
    }
}
