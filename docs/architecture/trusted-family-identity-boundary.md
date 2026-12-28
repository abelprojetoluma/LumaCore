# Trusted identity and family-membership boundary

## Status

Architecture contract only. This document does not implement persistent accounts, family membership, device trust, or a production session bridge.

## Why this boundary is required

The repository already contains persistent user data structures: `UserEntity` has an internal `UserId`, and its linked `ParticipantEntity` has a stable public GUID. The data layer also exposes user lookup and creation operations, including a password-hash field. However, the currently registered login implementation is still `InMemoryUserAuthenticationService`; `AuthenticatedUser` carries only username and roles, the login endpoint places the username in JWT `sub`, and the self-service user endpoint resolves the database account by the mutable name claim. No server-side family-membership resolver was found.

The Universe session application service must therefore not treat a username as a durable user key, and must not accept a client-supplied family identifier as proof of membership.

## Required trust chain

1. **Credential validation** — LumaCore validates credentials using a production-ready persistent identity store.
2. **Stable principal** — the authenticated account resolves to an immutable internal user ID. Usernames remain display/login attributes and may change.
3. **Token validation** — the API validates signature, issuer, audience, lifetime, and revocation before constructing the trusted principal.
4. **Family membership resolution** — a server-side service resolves the user's active family memberships from persistent records.
5. **Authorization decision** — the server verifies that the principal may enter the requested family/world. A family ID supplied by the client is only a requested resource selector, never an authorization claim.
6. **Trusted handoff** — only the validated principal and authorized family context may be passed to Luma.AI through a server-to-server boundary.
7. **Lifecycle revalidation** — reconnect, resume, and other sensitive session operations re-check current authorization so revoked membership cannot continue to authorize new activity.

## Proposed contracts (names are illustrative)

- `AuthenticatedUserId`: immutable user identifier returned by credential validation.
- `IFamilyMembershipResolver`: resolves active memberships for an authenticated user from trusted storage.
- `IFamilyAccessAuthorizationService`: authorizes a user against a requested family/world.
- `TrustedUniverseHostIdentity`: server-created handoff object; never deserialized directly from an untrusted client request.

The concrete names and placement must be reconciled with existing contracts before implementation.

## Fail-closed rules

Reject session creation when any of the following is true:

- the token is invalid, expired, or revoked;
- the authenticated principal has no stable user identifier;
- no active family membership can be resolved;
- the requested family/world is not covered by an active authorized membership;
- the identity or authorization evidence is incomplete or ambiguous.

Never derive family membership from username, device name, request body, or client-side application state.

## Bootstrap authentication restriction

The current in-memory bootstrap authentication implementation is suitable only as a local development scaffold. Production startup must fail closed unless a persistent credential provider is configured. Bootstrap credentials must not be enabled in deployments exposed to untrusted networks.

## Acceptance tests before enabling the bridge

- A valid account resolves to a stable user ID independent of its username.
- Active membership authorizes only the family/world covered by server-side records.
- Missing, suspended, or revoked membership denies entry.
- Changing a family ID in the request cannot change the server-resolved membership.
- Expired and revoked JWTs cannot create or resume sessions.
- A production configuration cannot silently fall back to the in-memory bootstrap account.
- Luma.AI receives only server-constructed trusted identity context.

## Explicit non-goal

This contract does not create family accounts, invent family IDs, or enable production access yet. The bridge remains unavailable until the existing persistent user store is wired into login, JWT subjects resolve to a stable account identifier, and family-membership resolution is implemented and tested.
