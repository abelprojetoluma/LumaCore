# Family identity and membership data model

**Status:** proposed architecture; documentation only.  
**Scope:** persistent family ownership and membership needed before a host may create a trusted Universo Luma session.

## Context

The authentication flow is moving toward a stable account subject (UserEntity.UserId) in the database-backed authentication work. The Universe session boundary requires a trusted PrincipalId, FamilyId, and AuthenticationTokenId. A stable account identifier alone does not prove that the account belongs to a family, nor that its membership is still active.

The current data model has users linked to participants and role assignments, but it does not yet provide a persistent family or family-membership resolver. Do not manufacture a family identifier from a username, participant identifier, client profile, or device identifier.

## Proposed persistent model

### Family

A Family record represents one private family space.

- Internal database primary key: generated numeric key consistent with the existing data layer.
- Public identifier: immutable, randomly generated GUID exposed as the family reference.
- Display name: user-editable and never used as an authorization key.
- Status: Active, Suspended, or Closed.
- Created/updated timestamps and an optimistic-concurrency token.

The public identifier is opaque. It is not a secret and is not proof of membership.

### FamilyMembership

A FamilyMembership record links one account to one family.

- Internal primary key and foreign keys to Family and UserEntity.
- Status: Invited, Active, Suspended, or Revoked.
- Family-scoped role: Owner, Administrator, or Member.
- Created, accepted, suspended, revoked, and last-updated timestamps as applicable.
- Inviter account reference for auditability.
- Optimistic-concurrency token.

Enforce a unique constraint on (FamilyId, UserId). If product requirements later allow an account to participate in more than one family, the active family must be selected as context and independently authorized; never assume the first membership is the intended one.

The first active membership must be created atomically with family creation and identify its owner. A family must not become active without an active owner. Owner transfer and family closure require explicit, audited operations.

## Invitation security

Invitation codes are high-entropy, single-use credentials:

- Store only a cryptographic hash of the invitation secret.
- Bind the invitation to one family, intended recipient where applicable, issuing account, expiry, and allowed role.
- Enforce expiration, revocation, and one-time consumption transactionally.
- Do not allow an invitation to grant Owner or Administrator unless an explicit owner-authorized flow permits it.
- Never log raw invitation secrets or return them after creation.

An invitation is not an active membership. The invited account must authenticate and accept it before the membership becomes active.

## Trusted identity resolution

The host-side authorization adapter must:

1. Validate JWT signature, issuer, audience, expiry, and not-before.
2. Read sub as the stable account subject and jti as the token identifier; reject missing or malformed values.
3. Check that the token has not been revoked.
4. Resolve the account from the stable subject and confirm that it remains enabled.
5. Resolve the requested family context against a persisted, active membership for that exact account.
6. Confirm that the family itself is active and that the membership role permits the requested world operation.
7. Construct TrustedUniverseHostIdentity on the server using the resolved account ID, persisted family public ID, and validated JWT jti.

A family identifier supplied by a client may be used only as a lookup selector. It must never be copied directly into a trusted identity or treated as evidence of membership. The adapter must fail closed when any lookup is missing, ambiguous, suspended, revoked, or unavailable.

## Revocation and session continuity

Membership status and family status must be checked at every Universe session authorization boundary, not only at login. Revoking or suspending a membership must therefore prevent subsequent create, resume, and lifecycle operations for that family. The token revocation check remains independent: a valid membership does not make a revoked token valid, and a valid token does not restore a revoked membership.

For high-risk membership changes, the application should also revoke active authentication tokens for the affected account or invalidate their authorization version. The exact mechanism must be designed with the existing token revocation service and session lifecycle before implementation.

## Data integrity and privacy

- Use foreign keys and database constraints for family, membership, user, and inviter relationships.
- Use transactions for family creation, owner membership creation, invitation acceptance, role changes, and revocation.
- Keep an audit trail for membership and ownership changes without storing passwords, raw invitation secrets, or bearer tokens.
- Avoid exposing internal numeric database keys in public APIs.
- Do not treat device possession, participant profile, display name, or a client-provided role as authorization.
- Apply the project's existing data deletion and privacy policies when an account is deleted; preserve only the minimum audit data required by policy.

## Implementation sequence

1. Review existing entity, configuration, migration, and data-service conventions.
2. Add Family and FamilyMembership entities, mappings, indexes, and a migration.
3. Add focused data-service methods with transactional membership operations.
4. Add invitation lifecycle only after the membership invariants are covered by tests.
5. Implement the host-side membership resolver and token-revocation checks.
6. Connect the resolver to the Luma.AI session authorization adapter.
7. Add integration tests for active, absent, suspended, revoked, cross-family, and concurrent membership cases.

## Explicit non-goals

This document does not implement family tables, invitations, endpoints, account registration, a family picker, device trust, or a session bridge. It does not authorize client-side family claims. Those changes require code, migrations, and tests in separate reviewable steps.
