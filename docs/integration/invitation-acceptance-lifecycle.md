# Invitation acceptance and account setup lifecycle

Status: implementation contract for the current invitation lifecycle workstream. The first code slice is now present in PR #19: persistent token digests, host-authorized issue/resend, one-time acceptance, atomic membership activation/password update, and SQLite tests. Delivery, public endpoints, rate limiting, production authorization registration, and PostgreSQL/SQL Server validation remain incomplete.

## Goals

Complete the controlled provisioning flow without turning account creation into a public, self-service registration endpoint. A family invitation must be authorized by the host, bound to one persisted invited membership, accepted once, and converted into an active account only after the invitee establishes their own credential.

## Trust boundaries

- The authenticated family host remains the authority for inviting a member. The caller's family authority and role are read from persisted membership state on every issue/resend/revoke operation.
- FamilyAccountProvisioningService creates the account in Invited state; it does not activate the account or disclose a credential.
- The invitation token is a bearer secret. It is shown only to the intended delivery adapter/recipient and is never written to logs, telemetry, database plaintext, exception messages, or analytics.
- The database, not token claims or client-supplied family/user IDs, is authoritative for invitation state, target user, family, expiry, and membership state.
- No permissive/default authorizer and no anonymous account-creation endpoint may be introduced.

## Persistent invitation record

Add a dedicated invitation entity/table with at least:

- Internal primary key.
- Foreign keys to the exact UserEntity and FamilyMembershipEntity (or the composite family/user membership key).
- A unique token digest (SHA-256 of a cryptographically random 256-bit token, encoded canonically before hashing); never store the raw token.
- CreatedAtUtc, ExpiresAtUtc, nullable ConsumedAtUtc, nullable RevokedAtUtc.
- Issuer identity for audit (persisted user ID), and optional delivery metadata that contains no bearer token.
- Concurrency protection so two simultaneous accept attempts cannot both succeed.

The unique digest index must be enforced by every supported provider. Avoid provider-specific filtered-index assumptions unless the existing model already has a tested cross-provider convention.

## Issue and resend

1. Require an authenticated caller.
2. Resolve and validate the caller's current persisted family membership and the explicit authority to invite (Owner/Adult only if the host policy grants that capability).
3. Resolve the target invited membership server-side. Never accept a client-provided membership status or role.
4. Generate at least 32 random bytes using the platform cryptographic RNG. Encode the token for transport, hash it, and persist only the digest.
5. Set a bounded configurable expiry (initial policy recommendation: 24 hours; production configuration must enforce a positive maximum).
6. Reissuing an invitation revokes all prior unconsumed invitations for that same membership in the same transaction before saving the new digest.
7. Hand the raw token to a delivery abstraction only after the database transaction commits. Delivery failures must not roll back or expose account credentials; the host may retry delivery without minting a second live token.
8. Never log the token, full invitation URL, or token digest.

## Acceptance and credential establishment

1. Accept only the opaque token. Do not trust caller-supplied user ID, family ID, role, or membership status.
2. Hash the supplied token using the same canonical encoding and find its invitation record.
3. In one database transaction, lock or conditionally update the invitation so exactly one concurrent request can consume it.
4. Reject generically when the token is unknown, expired, revoked, already consumed, or its membership is no longer Invited. Responses must not disclose whether a username, email, family, or account exists.
5. Enforce expiry using the server's injected TimeProvider, not client time.
6. Validate and hash the new password with the existing IPasswordHasher; never persist plaintext or a reversible credential.
7. Set ConsumedAtUtc, set the membership to Active, set JoinedAtUtc, and persist the password hash atomically. A failure must leave all three unchanged.
8. After success, invalidate every other outstanding invitation for that membership. Replays must fail.
9. Do not issue a family authorization context or active login session as a side effect unless a separate, explicit authentication flow validates the newly established credential.

## Revoke and lifecycle edge cases

- A host with current persisted authority can revoke an invitation.
- Suspending/removing a membership or deleting/closing the relevant family must make its outstanding invitation unusable, even if its token has not expired.
- Resending invalidates the previous token.
- Expired, consumed, and revoked records may be retained for audit and purged later under a documented retention policy; cleanup must never make a token valid again.
- Token comparison and lookup must not leak whether the token was close to a valid value.
- Rate-limit issue, resend, and acceptance attempts at the host boundary. Keep responses generic and avoid account enumeration.

## Required tests before the feature is considered complete

### Persistence and token handling
- Raw token is never persisted; only the digest is stored.
- Token generation uses cryptographic randomness and has sufficient entropy.
- Expiry uses TimeProvider; boundary behavior is deterministic.
- Digest uniqueness is enforced by the database.

### Authorization and isolation
- Unauthenticated callers cannot issue, resend, or revoke.
- A caller authorized for family A cannot issue/revoke an invitation in family B.
- A standard Member cannot invite unless an explicit host policy grants that capability.
- Client-supplied family/user/membership identifiers cannot redirect an invitation.

### Acceptance and concurrency
- Valid token activates exactly the matching invited membership and sets a new password hash.
- Unknown, expired, revoked, consumed, suspended, removed, and replayed tokens fail closed.
- Two concurrent acceptance attempts yield exactly one success.
- A persistence failure rolls back token consumption, membership activation, and password update together.
- Resend invalidates the prior token.
- No response or log reveals account/family existence.

### Provider and integration coverage
- Run model/migration and transaction tests against SQLite, PostgreSQL, and SQL Server.
- Combined integration path: authenticated host login -> persisted family resolver -> authorized invitation -> token acceptance -> membership active -> login with the newly established password -> session revocation -> family resolver rejects revoked session.
- Keep PRs draft and do not publish packages until the combined security and provider gates pass.

## Implementation order

1. Add the invitation entity, DbSet, model configuration, migration, and provider model tests.
2. Add host-authorized issue/resend/revoke service and a delivery abstraction.
3. Add single-use acceptance service with atomic credential establishment.
4. Add narrowly scoped API endpoints only after host authorization and rate limiting are wired.
5. Add the combined end-to-end and provider matrix tests.
6. Reconcile the JWT subject with immutable persisted UserId and FamilyMembershipStatus.Active before integrating the resolver.

## Current implementation boundary

PR #18 creates the invited user/participant/membership with a random placeholder password hash. PR #19 now implements the initial invitation token persistence and acceptance service. The host must still supply a real persisted-membership authorizer and private delivery adapter; no public endpoint is mapped. Do not treat an invited account as usable until the token is accepted, and do not merge the workstream until the remaining provider, authorization, delivery, and combined authentication requirements above are implemented and validated.
