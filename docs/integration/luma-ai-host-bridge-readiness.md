# Luma.AI host bridge — implementation readiness

**Status:** integration design and dependency gate; no production conversation endpoint is enabled by this document.

## Purpose

Define the safe next step for connecting the LumaCore API to the existing `LumaCore.LumaAIAdapter` package without treating a login token or a client-supplied identifier as proof of family membership.

## Verified current boundary

### LumaCore API on `main`

- The versioned authentication feature exposes login, logout, whoami, and introspection endpoints.
- The authentication endpoint implementation documents a built-in bootstrap account as its current default authentication provider.
- The API exposes anonymous liveness and readiness probes at `/api/v1/health/live` and `/api/v1/health/ready`.
- The health feature documentation explicitly says component-level diagnostics, including LLM backend status, are not implemented.
- Therefore, a healthy LumaCore API response is not evidence that Luma.AI is connected or ready.

### Luma.AI adapter contract

The adapter repository defines:

- `LumaHostIdentity`: trusted family, principal, session, optional device, and expiry values.
- `ILumaHostMemoryAuthorizationService`: host-owned authorization for each memory operation.
- `LumaHostMemoryAuthorizationProvider`: binds operations to the exact identity used to create the conversation.
- `LumaConversationFactory`: creates a request/conversation-scoped engine and private conversation memory.

The identity must be constructed only after the host authenticates the session and resolves an active family membership. Family/principal/session/device/conversation identifiers must never be trusted from request-body fields.

## Missing production bridge

The current default LumaCore login path is not, by itself, sufficient to construct a valid `LumaHostIdentity`. The integration still requires the persistent family-context resolver and its trusted mapping:

| Adapter field | Required trusted source |
| --- | --- |
| `FamilyId` | Active family resolved by LumaCore |
| `PrincipalId` | Canonical family participant ID |
| `SessionId` | Validated token/session identifier (JWT `jti`) |
| `ExpiresAt` | Validated session expiry |
| `DeviceId` | Trusted device registry, or null until one exists |
| Conversation ID | Server-generated conversation resource after ownership check |

Do not substitute a username or numeric database user ID for the canonical participant ID. Do not synthesize a family ID from a request field. Do not enable an AI conversation endpoint until the resolver and operation-level revalidation are available on the exact integration branch.

## Proposed implementation slices

### Slice A — trusted host context

1. Resolve the authenticated request to the persisted active family membership.
2. Map the trusted family context to `LumaHostIdentity`.
3. Reject expired/revoked sessions and inactive memberships.
4. Keep trusted context server-side; ignore or reject client-provided identity fields.

### Slice B — operation authorization

1. Implement `ILumaHostMemoryAuthorizationService` in the LumaCore host.
2. Revalidate session revocation and active membership for every Read, Append, and Delete.
3. Enforce private-conversation ownership and an explicit policy for any family-shared memory.
4. Fail closed on identity mismatch, stale membership, or unavailable authorization storage.

### Slice C — conversation lifecycle

1. Generate conversation IDs on the server.
2. Authorize ownership before loading an existing conversation.
3. Create the engine and authorization provider per request/conversation; never share them across principals.
4. Add cancellation, bounded request sizes, rate limits, and safe error responses.
5. Keep conversation content, credentials, raw tokens, and invitation secrets out of logs.

### Slice D — integration validation

Add tests for:
- login → trusted family resolution → canonical participant mapping → adapter factory;
- expired and revoked session denial;
- membership deactivation denial after conversation creation;
- cross-family and cross-participant private memory denial;
- forged family, participant, session, device, and conversation identifiers;
- concurrent requests proving request-scoped engine/provider isolation;
- deletion and retention behavior for conversation memory.

## UI status contract

The UI may report the existing LumaCore API liveness/readiness state using its current health endpoints. Until a dedicated AI health contract exists, it must display Luma.AI as **not connected / not reported**, not as healthy merely because LumaCore is healthy.

The Universo Luma session must likewise remain **not available** until a real world-session service and authorization contract exist. A UI placeholder must not create or imply a live world session.

## Release and merge gates

- Reconcile this work with the active family-context/invitation workstream before implementing the bridge.
- Confirm the exact adapter package version is published and independently restorable by LumaCore before adding a package reference.
- Run the LumaCore API tests and adapter integration tests on the exact combined commits.
- Keep AI conversation endpoints disabled until all identity, authorization, isolation, and deletion tests pass.
- Do not merge or publish preview packages solely because this design document is complete.

## Explicit non-goals

This readiness document does not implement AI chat endpoints, publish packages, create family accounts, add a device registry, connect the Universe runtime, or claim production readiness.
