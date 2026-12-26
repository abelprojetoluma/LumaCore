# Chat API contract

The shared contract types in this folder define the transport shape only. They do not
implement authentication, authorization, conversation persistence, or model execution.

## Security boundary

- The API authenticates the request using the existing LumaCore authentication pipeline.
- The API derives the family and principal identifiers from the trusted authenticated session.
- A client-provided `ConversationId` is only a locator. It never proves ownership or grants access.
- Before reading or writing memory, the server must resolve the conversation against the
  authenticated family/principal and create a trusted Luma.AI execution context and memory scope.
- Provider credentials remain in server-side configuration and are never included in these DTOs.

## Turn flow

1. Client posts `SendChatMessageRequest`.
2. API validates the payload and authenticates the caller.
3. API creates a conversation when `ConversationId` is absent, or verifies access when present.
4. API invokes Luma.AI through the authorized memory facade and configured `ILumaModel`.
5. API returns `SendChatMessageResponse` only after the turn is persisted successfully.

The API endpoint and persistence implementation are intentionally separate follow-up work;
adding DTOs alone does not make chat operational.
