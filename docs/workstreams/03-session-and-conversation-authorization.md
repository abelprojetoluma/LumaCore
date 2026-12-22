# Workstream 3/5 — Session and conversation authorization

## Purpose

Resolve an authenticated request into a server-trusted LumaCore identity, then authorize
that identity against the requested conversation before any Luma.AI model or memory
operation can begin.

This document is a contract for the runtime implementation. It does not enable chat,
change JWT claims, or grant authority to identifiers supplied by a client.

## Trust boundary

The client may submit credentials and a conversation public identifier. The client must
never establish its own `UserId`, `ParticipantId`, `FamilyId`, membership role, session
validity, or conversation membership.

Only the API host may construct the trusted identity consumed by
`LumaCore.LumaAIAdapter`, and only after all checks below succeed.

## Required request pipeline

1. Validate the JWT signature, issuer, audience, not-before, and expiry using the
   configured authentication middleware.
2. Require a non-empty JWT `sub` containing the immutable internal `UserId`, not a
   username or display name.
3. Require a non-empty JWT `jti`; check `RevokedJwts` through
   `ITokenRevocationService.IsRevokedAsync`. Reject revoked tokens.
4. Resolve the subject to an existing `UserEntity` in the database. Resolve its linked
   `ParticipantId` from that row; never accept a participant ID from the request.
5. Resolve an `FamilyMembershipEntity` for that `UserId` whose status is
   `FamilyMembershipStatus.Active`. The family ID and role come from this database row.
   Missing, suspended, invited, or removed membership is denied.
6. Resolve the requested conversation and require a matching
   `ConversationParticipantEntity` for the resolved `ParticipantId`.
   The conversation public ID is only a locator; it is not authorization.
7. Only after steps 1–6 succeed, construct the host-trusted identity and create the
   request-scoped Luma.AI engine and conversation memory scope.
8. If any check fails, return an authorization failure before invoking the model,
   reading conversation memory, or creating a new conversation scope.

## Data and API contracts

- `UserId` is the stable JWT subject.
- `jti` identifies the access-token session and is checked against token revocation.
- `ParticipantId` is derived from the persisted user record.
- `FamilyId`, membership role, and membership status are derived from the persisted
  family membership row.
- Conversation access is derived from the persisted
  `ConversationParticipantEntity` relationship.
- The adapter receives only host-validated identity and a server-resolved conversation
  identifier. It does not authenticate users or authorize conversation access.

## Denial and consistency rules

- Fail closed if the user, active family membership, or conversation membership is
  missing.
- A membership suspension or removal must affect the next authorization decision;
  do not trust a long-lived family-role claim as the source of truth.
- Token revocation must be checked independently of family membership.
- Do not leak whether a conversation exists when the caller is not authorized to access it.
- Keep database operations scoped to the request and pass cancellation tokens through.
- Do not invoke model or memory dependencies until authorization has completed.

## Required automated tests

### Identity and session

- Missing or malformed `sub` is denied.
- A username in `sub` does not resolve as a user identity.
- Unknown `UserId` is denied.
- Missing `jti`, expired token, and revoked `jti` are denied.
- Valid token resolves `UserId` to the persisted `ParticipantId`.

### Family membership

- Active membership resolves the server-owned `FamilyId` and role.
- Invited, suspended, removed, and missing memberships are denied.
- A client-supplied `FamilyId` or `ParticipantId` cannot override database values.
- A membership change is observed on the next authorization check.

### Conversation boundary

- A participant listed in the conversation is authorized.
- A participant not listed is denied, even when the conversation public ID is valid.
- A forged conversation ID, family ID, or participant ID cannot grant access.
- Denial happens before model and memory dependencies are called.

### Provider coverage

Run schema migration and the relevant authorization persistence tests against SQLite,
PostgreSQL, and SQL Server. Keep provider-specific migration/snapshot behavior explicit.

## Completion gate

Workstream 3 is not complete until the resolver, API integration, and tests above pass.
The chat endpoint must remain unavailable until this gate and the persistent credential
store/password-hashing workstream are complete.
