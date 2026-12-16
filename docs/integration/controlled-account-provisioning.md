# Controlled account provisioning — Workstream 5

## Scope

Implement account creation as a host-authorized administrative operation, independently from the family JWT resolver integration. This workstream is stacked on `workstream/04-persistent-authentication` because it depends on the persistent `UserEntity`, `ParticipantEntity`, `FamilyEntity`, and `FamilyMembershipEntity` schema.

This document is the implementation contract and status record. The first service slice is implemented in the API layer; no public endpoint or invitation-token acceptance flow is exposed yet.

## Canonical identity and relationships

- The account's immutable identity is `UserEntity.Id` (`UserId`).
- The JWT subject is the serialized `UserId`; username and email are lookup/display attributes only.
- Each human account is linked to exactly one `ParticipantEntity` through `UserEntity.ParticipantId`.
- Family access is granted only by a persisted `FamilyMembershipEntity` row keyed by `FamilyId + UserId`.
- Membership authorization comes from database `Role` and `Status`, never from client-supplied claims or request fields.

## Authorized provisioning boundary

- No anonymous/public self-registration endpoint is introduced in this workstream.
- Provisioning must be invoked only by an authenticated host-side administrator or a validated invitation-acceptance flow.
- The caller's authority to manage the target family must be revalidated from persistent host state for every operation.
- The requested membership role must be bounded by the caller's authority. An ordinary member cannot create owners or grant administrative roles.
- The first family owner must be established by a separate trusted deployment/owner-bootstrap procedure; no default username, password, or privileged seed account is allowed.
- Public APIs must never accept internal database IDs as proof of authorization.

## Account creation transaction

Within one database transaction:

1. Validate and normalize username using the exact same rule as persistent login.
2. Enforce unique normalized username and unique non-null email using database constraints.
3. Create the participant with a generated stable public ID and display name.
4. Hash the initial password using the configured `IPasswordHasher`; never persist or log plaintext.
5. Create the user with immutable `UserId`, participant FK, normalized username, hash, and UTC creation timestamp.
6. Create the family membership in the requested initial state. Invitation flows begin as `Invited`; a trusted administrator-created member may begin as `Active` only if policy explicitly permits it.
7. Commit atomically. On any failure, roll back all entities; never leave an orphan user or participant.

## Current implementation status

- Implemented `FamilyAccountProvisioningService` behind the host-owned `IFamilyAccountProvisioningAuthorizer` contract.
- The service rejects unauthenticated callers, checks host authorization before family lookup, normalizes username/email, hashes a random undisclosed placeholder credential, and writes Participant/User/Invited Member membership in one EF transaction.
- The service is registered in dependency injection, but the host must supply the authorization implementation. No endpoint is mapped, so this commit does not expose account creation publicly.
- SQLite tests cover the authorized creation path and denial path. CI workflow has been added; passing build/test results are still required before treating this slice as validated.

## Invitation and credential setup

- Prefer one-time, high-entropy, expiring invitation/setup tokens over an administrator choosing or transmitting another person's password.
- Persist only a hash of each invitation/setup token; compare in constant time.
- Bind each token to one intended family, one intended membership, and one intended operation.
- Accept once only; revoke on successful use, expiry, cancellation, or account/family security event.
- Do not disclose whether a username/email already exists in public invitation responses.
- Password setup must enforce the active password policy and invalidate any prior setup token.

## Required automated tests

- Unauthorized caller cannot provision accounts or memberships.
- A caller authorized for Family A cannot provision into Family B.
- Caller cannot grant a role above their own delegated authority.
- Username normalization matches login and duplicate normalized usernames fail.
- Duplicate non-null email fails without partial rows.
- Participant, user, and membership are committed atomically.
- Stored password is a hash and never equals the supplied plaintext.
- JWT subject after login is the persisted immutable UserId.
- Invitation/setup token is one-time, expires, is family-bound, and cannot be replayed.
- Membership starts in the intended lifecycle state and resolver denies Invited, Suspended, and Removed.
- Concurrent duplicate provisioning is safely rejected by database constraints.
- SQLite integration tests run first; PostgreSQL and SQL Server provider workflows remain required before completion.

## Integration gate

The provisioning implementation must use the same canonical identity and membership schema as the family resolver workstream. The resolver must resolve JWT `sub` as `UserId`, not username, and must authorize only `FamilyMembershipStatus.Active` memberships under the canonical `FamilyMembershipRole` model.

This workstream does not enable chat. Chat remains gated on the combined authentication, family membership, durable session revocation, and authorization integration tests passing.
