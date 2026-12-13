using System.ComponentModel.DataAnnotations;

namespace LumaCore.Api.Contracts.Chat;

/// <summary>
/// Client input for one chat turn. The client supplies message text only; the API must
/// derive the principal and family from the authenticated LumaCore session.
/// </summary>
public sealed class SendChatMessageRequest
{
    /// <summary>The conversation identifier, when continuing an existing conversation.</summary>
    [StringLength(128, MinimumLength = 1)]
    public string? ConversationId { get; init; }

    /// <summary>The user's message text.</summary>
    [Required]
    [StringLength(12_000, MinimumLength = 1)]
    public string Content { get; init; } = string.Empty;
}
