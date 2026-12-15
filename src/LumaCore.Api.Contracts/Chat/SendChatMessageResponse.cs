namespace LumaCore.Api.Contracts.Chat;

/// <summary>
/// Result of one completed chat turn. ConversationId is a locator, not an authorization
/// credential; every later request must re-check ownership and permissions.
/// </summary>
public sealed record SendChatMessageResponse(
    string ConversationId,
    string Reply,
    DateTimeOffset CreatedAt);
