# Persistent account identity and family membership boundary

## Purpose

Define the identity contract required before the LumaCore authentication flow can safely authorize Luma.AI memory and family resources.

This document is an implementation contract, not a claim that persistent authentication or family membership has already shipped.

## Identity types are not interchangeable

| Concept | Source of truth | Purpose | Must not be used as |
|---|---|---|---|
| Account ID | `UserEntity.Id` (`UserId`) | Durable authenticated account identity | Username, family ID, participant ID |
| Participant ID | `ParticipantEntity.PublicId` | Stable identity for conversation participation | Account ID or family ID |
| Family ID | Dedicated family aggregate | Family/tenant boundary | Account ID, username, JWT role |
| Family membership ID | Dedicated membership row | Links one account to one family with status and role | Participant ID |
| Session/token ID | Validated JWT `jti` and server-side session record | Session revocation and device/session lifecycle | Account ID |
| Username | `UserEntity.UsernameNormalized` for lookup | Mutable login name | JWT subject or ownership key |

The existing `UserId` is the durable account key for internal authorization and membership lookup. The participant's public GUID remains a separate identity used by conversation features. A username can be changed without changing either identity.

## JWT contract

After persistent authentication is implemented:

- `sub` must contain the stable account identifier derived from `UserEntity.Id`, never the username or display name.
- `jti` remains a unique identifier for the issued token and is checked against the revocation store.
- `name` is presentation-only and may contain the current username/display name.
- `participant_id` may carry the linked `ParticipantEntity.PublicId` for features that need participant identity. It must not replace `sub`.
- No `family_id` is accepted from client-supplied claims or request bodies as proof of membership.
- Roles in a JWT are coarse application roles only. Family-specific permissions are resolved from current server-side membership data.

The session accessor may expose validated token metadata, but it does not itself establish family membership. A separate trusted resolver must map the stable account subject to active family membership.

## Persistent login requirements

Replace the in-memory bootstrap authentication service with a database-backed implementation that:

1. Looks up the account by normalized username through the persistent user store.
2. Verifies the stored password hash using `IPasswordHasher`.
3. Returns the same generic authentication failure for unknown usernames and invalid passwords.
4. Rehashes a successfully verified password when `NeedsRehash` reports that the stored hash is outdated.
5. Updates `LastLoginAtUtc` only after successful credential verification.
6. Loads assigned roles from persistent `UserRoles` / `Roles` relationships.
7. Issues JWT `sub` from the stable `UserId`, not the username.
8. Does not seed or retain a public default password such as `admin/changeme`.

The initial owner account must be provisioned through an explicit, controlled setup/bootstrap operation. It must not be silently recreated on every application startup, and no hard-coded credential may be shipped.

## Family membership model

The next persistence stage should introduce explicit aggregates/tables equivalent to:

- `Family`: immutable family ID, display name, creation and lifecycle metadata.
- `FamilyMembership`: immutable membership ID, FamilyId, UserId, role, status, created/accepted/revoked timestamps.
- Optional invitation records with one-time, expiring, hashed invitation tokens and explicit acceptance.

Required constraints and behavior:

- A user may belong to one or more families only when an explicit product rule allows it; membership must always be represented by a row.
- Membership status must be checked on every authorization decision, not trusted from stale client state.
- A revoked/removed member immediately loses access to family-scoped resources.
- Account deletion, family deletion, membership removal and participant preservation are distinct lifecycle operations.
- Family ownership transfer must be explicit and audited; it must not be inferred from the first account or username.
- No existing participant or legacy memory record is automatically assigned to a family.

## Luma.AI adapter boundary

The future `LumaCore.LumaAIAdapter` must:

1. Obtain the current session from `ILumaAuthenticatedSessionAccessor`.
2. Reject missing, expired or revoked sessions.
3. Resolve `sub` to a persistent `UserId`.
4. Resolve the active family membership server-side.
5. Build `LumaExecutionContext` only after those checks succeed.
6. Implement `ILumaMemoryAuthorizationProvider` and authorize each Read, Append and Delete against current membership, resource scope and operation permission.
7. Deny by default on lookup failures, ambiguous memberships, revocation-store failures or unavailable policy data.

The adapter must never accept a client-created `LumaExecutionContext`, `FamilyId`, `PrincipalId`, storage key or authorization decision.

## Delivery sequence

1. Validate and integrate the revocation-aware session facade only after its CI can run and pass.
2. Replace bootstrap login with persistent account authentication and stable JWT subject.
3. Add family and membership persistence with migrations and lifecycle tests.
4. Add a trusted family-membership resolver.
5. Implement the Luma.AI adapter and per-operation authorization.
6. Add end-to-end tests for username changes, session revocation, membership revocation, cross-family isolation and legacy-data quarantine.

## Acceptance tests

- Changing a username does not change the JWT account subject or memory ownership.
- A participant GUID is never mistaken for a UserId or FamilyId.
- A valid account with no active family membership cannot access family memory.
- A removed family member loses access without changing their account identity.
- A revoked token cannot create a Luma execution context.
- Client-provided family/member identifiers cannot override server-side membership.
- Legacy memory remains quarantined until an explicit, auditable assignment process exists.
