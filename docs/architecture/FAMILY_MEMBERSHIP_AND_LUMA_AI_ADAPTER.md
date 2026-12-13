# Family membership and Luma.AI adapter contract

**Status:** architecture proposal; implementation must remain behind a draft PR until migrations and CI pass.  
**Parent:** persistent authentication work in `integration/persistent-login-userid-subject`.

## 1. Non-negotiable trust boundary

- The authenticated principal is the only source of account identity.
- Never accept `FamilyId`, `UserId`, `ParticipantId`, membership role, or memory scope from a client as authorization evidence.
- Resolve the account from a validated, unexpired, non-revoked access token; resolve its active family membership from the database on the server.
- Re-check membership status for every protected memory operation (read, append, delete), not only when a conversation/session starts.
- Fail closed when identity, membership, persistence, or revocation checks fail.
- Legacy/unscoped memory remains isolated. Never infer or migrate a legacy record into a family/member scope automatically.

## 2. Identity correction required before adapter activation

The current persistent-login proposal uses the numeric `UserId` as JWT `sub`, while `UserEntity` documents that this key is internal and must not be exposed. Resolve this contradiction before shipping the adapter.

Recommended contract:
- Add a stable, opaque `UserEntity.PublicId` (`Guid`) with a unique database index.
- Issue JWT `sub` from `UserEntity.PublicId` in canonical `D` format; keep numeric `UserId` strictly internal.
- Keep `ParticipantEntity.PublicId` as the separate conversation/participant identifier. Do not interchange it with account identity.
- Username remains mutable login/display data and is never an identity claim.
- Adapter parses `sub` as a GUID and resolves the corresponding account from the database. Invalid/missing subject means deny.

This requires a forward migration and a backfill for existing users. Generate unique values for existing rows inside the migration (or a controlled migration step); do not derive public IDs from numeric keys. New users receive a GUID at creation. Existing JWTs using numeric `sub` should be invalidated or accepted only through an explicitly time-bounded compatibility policy; default recommendation is invalidation.

## 3. Persistence model

### FamilyEntity

- Internal primary key: strongly typed numeric `FamilyId` (database-only).
- Public identifier: `PublicId: Guid`, unique and opaque.
- `Name`: bounded display label; never used as an authorization key.
- `CreatedByUserId`: required FK to the account that created the family.
- `CreatedAtUtc`, `UpdatedAtUtc`.
- Navigation to memberships and audit events.

### FamilyMembershipEntity

- Internal primary key: strongly typed numeric `FamilyMembershipId`.
- `PublicId: Guid`, unique for safe external references.
- `FamilyId` and `UserId`: required FKs; unique composite index `(FamilyId, UserId)`.
- `Role`: enum with explicit allow-list (Owner, Administrator, Member); never accept arbitrary role strings.
- `Status`: enum (Invited, Active, Suspended, Revoked).
- `CreatedAtUtc`, `UpdatedAtUtc`, nullable `ActivatedAtUtc`, nullable `RevokedAtUtc`.
- A revoked/suspended membership is not authorization. Re-joining should reactivate or create a new audited membership according to a single documented lifecycle; do not create duplicate active rows.

A user may have memberships in multiple families in the data model, but every request must resolve exactly one selected family from trusted server-side session state or a server-validated route binding. If no unambiguous active membership exists, deny. Never silently choose the first family.

### FamilyAuditEventEntity

Record security-relevant changes: family creation, invitation, activation, role change, suspension, revocation, ownership transfer. Include family, actor account, target account (nullable where not applicable), event type, timestamp, and bounded non-secret metadata. Do not store passwords, tokens, raw invitation secrets, or private memory content.

### Database constraints

- Unique indexes on `Family.PublicId` and `FamilyMembership.PublicId`.
- Unique composite index on `(FamilyId, UserId)`.
- Index membership lookups by `(UserId, Status)` and `(FamilyId, Status)`.
- Restrict deletion of a family creator while the family exists; use explicit audited ownership transfer/deletion workflows.
- Prefer restrictive FK delete behavior for family/membership history. Revocation is a state transition, not a hard delete.
- Use provider-neutral EF Core mappings and migrations compatible with SQLite, PostgreSQL, and SQL Server.

## 4. Server-side membership resolution

Introduce a focused service, e.g. `IFamilyMembershipResolver`, that:
1. Receives only the already-validated authenticated session.
2. Resolves account by opaque account subject.
3. Resolves the requested family only from trusted server state; a client-provided family identifier may select a candidate but never proves access.
4. Confirms an active membership and current role in the database.
5. Returns an immutable authorized context containing internal family/account/participant identifiers for server-side use only.
6. Returns no context for missing, inactive, ambiguous, or inconsistent records.

The resolver must not cache authorization decisions beyond the request/operation boundary. If caching is later introduced, revocation invalidation must be immediate and tested.

## 5. LumaCore.LumaAIAdapter boundary

Create a server-only adapter project referencing LumaCore.Data and the Luma.AI contract package. It must:
- Obtain the authenticated session through `ILumaAuthenticatedSessionAccessor`.
- Resolve active membership through `IFamilyMembershipResolver`.
- Construct Luma.AI execution and memory scope only after both checks succeed.
- Keep internal numeric keys and authorization context out of client DTOs.
- Expose narrow operations, not raw DbContext or unrestricted memory-store access.
- Re-authorize every read/append/delete operation through the same current membership boundary.
- Map the server-authorized scope to the exact Luma.AI family/member scope contract; do not create a parallel, incompatible scope format.

If the adapter cannot prove the identity-to-account-to-membership chain, it must deny by default.

## 5.1 Cross-repository build dependency and session contract

The adapter must not reference the ASP.NET Web API project. The current `ILumaAuthenticatedSessionAccessor` and `LumaAuthenticatedSession` declarations live in `LumaCore.Api`; move these contract types to `LumaCore.Api.Contracts` and leave only the HTTP implementation in `LumaCore.Api`. The API host may reference the adapter, but the adapter must not reference the API host, avoiding a project-reference cycle.

Luma.AI is maintained in a separate repository. Before creating the adapter project, choose and automate one reproducible dependency strategy for `Luma.AI.Core`:
- preferred: publish versioned `Luma.AI.Core` packages to a configured package feed and pin the exact package version in LumaCore CI; or
- alternative: add the Luma.AI repository as a git submodule pinned to a reviewed commit and build its project from source.

Do not copy the Luma.AI source files into LumaCore or reference a floating branch. The adapter assembly name must remain exactly `LumaCore.LumaAIAdapter`, matching the friend-assembly declaration in Luma.AI.Core that permits access to the internal host-authorized context and scope factories.

Use canonical `Guid.ToString("D")` account and family public identifiers for `LumaExecutionContext.PrincipalId` and `FamilyId`; use the validated token `jti` for `SessionId`. The adapter resolves those identifiers from the trusted session and current database membership on every operation.

Until a separate, persisted sharing-grant model exists, authorize only `PrivateConversation` scopes for an active member whose principal matches the authenticated account. Deny `FamilySharedResource` operations by default; membership alone must not imply permission to access family-shared resources.

## 5.2 Membership lifecycle and ownership invariants

- The unique `(FamilyId, UserId)` row is the single membership record for that account/family pair. Re-inviting a revoked member reuses that row through an audited transition back to `Invited`; it does not create a second row.
- Allowed transitions are explicit: `Invited → Active`, `Active → Suspended`, `Suspended → Active`, and any non-revoked state to `Revoked`. Re-entry after revocation requires a new invitation and an audited `Revoked → Invited` transition.
- Every family has exactly one active `Owner`. Creation creates the family and its initial owner membership atomically. Ownership transfer changes the old and new owner in one transaction and writes audit events.
- The last active owner cannot be suspended, revoked, or deleted. Ownership must be transferred or the family explicitly dissolved first.
- Audit events retain actor/target public account identifiers as immutable snapshots rather than relying on account foreign keys that could disappear during account deletion.
- Account deletion must be blocked while the account owns a family or has family memberships that have not completed the audited leave/transfer/dissolution workflow.

## 6. Required tests

### Identity and session
- Missing, malformed, expired, or revoked token is denied.
- Username/display name cannot substitute for `sub`.
- Opaque account subject resolves exactly one account.
- Numeric internal keys never appear in client-facing contracts.

### Membership and isolation
- Active member can access only its authorized family scope.
- User A cannot read, append, or delete User B's memory.
- Membership in Family A does not authorize Family B.
- Invited, suspended, and revoked memberships are denied.
- Membership revocation between two operations blocks the second operation.
- Ambiguous family selection is denied.
- Missing database/revocation service fails closed.
- Family IDs, membership roles, or scopes forged by the client do not grant access.

### Migration and lifecycle
- Upgrade from the latest schema succeeds on SQLite, PostgreSQL, and SQL Server.
- Existing users receive unique opaque public IDs.
- Migration rollback behavior is documented and safe.
- Unique/FK constraints and delete behavior are tested.
- Ownership transfer and membership revocation create audit events.

### Memory compatibility
- Legacy memory remains separate from scoped family memory.
- No legacy record is auto-assigned to a family.
- Read, append, and delete each perform current authorization.
- Existing Luma.AI scoped-memory contracts remain the source of truth.

## 7. Delivery order

1. Correct account subject in persistent login and add `User.PublicId` migration/backfill.
2. Implement Family, FamilyMembership, roles/status lifecycle, audit events, data-service interfaces, and EF mappings.
3. Generate migrations and update the model snapshot using the repository's EF tooling; do not hand-edit generated snapshots.
4. Add provider integration tests and DI tests.
5. Implement membership resolver and tests.
6. Implement LumaCore.LumaAIAdapter against the current Luma.AI contracts.
7. Run full Linux and Windows CI; retain draft status until all required checks pass.
8. Only then consider merging in dependency order.

## 8. Explicitly out of scope for this block

- Payments, commercial rentals, subscriptions, public registration, and waitlist.
- Client-side authority over family membership.
- Automatic migration of legacy memories.
- Public family administration endpoints before the trust boundary and audit model are tested.
- Enabling production adapter registration before CI and end-to-end isolation tests pass.
