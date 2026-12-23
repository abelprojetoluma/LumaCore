# Universe family binding and command approval

Status: implementation design for PR #34. The API remains fail-closed until every invariant below is implemented and covered by HTTP/DI tests.

## Existing boundaries

- LumaCore owns family identity, membership, authentication, and authorization data.
- `ILumaFamilyContextResolver` is the trusted host boundary. A request must resolve an active family membership from the authenticated principal; caller-supplied actor identifiers are never authority.
- Luma.AI owns the world runtime and the `IUniverseWorldStore` storage port. `IUniverseRuntime.SubmitCommandAsync` commits only when the host policy returns `Applied` with a non-empty next-state payload.
- Family invitations are not command approvals and must not be reused for that purpose.

## Persistence model

### FamilyWorldBinding

One row binds one LumaCore family to one world.

- Primary key: internal binding identifier.
- Family foreign key: required, unique (one authoritative world per family in the initial family beta).
- World identifier: required, normalized, bounded string matching the Luma.AI world-store identifier.
- Lifecycle: active/revoked plus UTC creation and revocation timestamps.
- Unique constraint on the world identifier as well, preventing two families from claiming the same authoritative world.
- Restrict deletion while approval/audit history references the binding; use explicit revocation instead of cascading away authorization history.

The unique one-family/one-world rule is deliberately limited to the first family beta. A future multi-world feature should change this model explicitly rather than silently weakening its constraints.

### UniverseCommandApproval

One durable approval is bound to one exact command proposal.

- Primary key: opaque approval identifier.
- Family/world binding foreign key.
- Command identifier and canonical command fingerprint.
- Requesting member and approving member, both resolved from trusted family context and persisted membership; never copied from request-body actor fields.
- Expected world version, so approval cannot authorize a command against a different world state.
- Status: Pending, Approved, Rejected, Expired, Consumed, or Revoked.
- Created, expires, decided, and consumed UTC timestamps.
- Optional decision reason/audit metadata, excluding secrets and raw authentication tokens.
- Concurrency token or equivalent conditional update so only one decision/consumption wins.

Constraints and service rules:
- The approver must be a currently active family member with an approval-capable role (initially Owner or Adult).
- The requester cannot approve their own request.
- The command fingerprint, family, world, and expected version must match exactly at execution.
- Approval must be unexpired and still Pending/Approved as appropriate; consumption is atomic and single-use.
- Membership is revalidated at decision and execution time. Revoked/suspended membership invalidates pending authority.
- No approval record means no mutation. Expired, replayed, mismatched, or stale-version approvals fail closed.

## Request flow

1. Authenticate the request.
2. Resolve the selected family using `ILumaFamilyContextResolver`; reject missing, expired, revoked, or inactive membership.
3. Resolve the active `FamilyWorldBinding` from persistence. Never accept a world ID as proof of family ownership.
4. Read the world snapshot through `IUniverseRuntime`.
5. For a mutating command, persist a pending approval tied to the canonical command fingerprint and snapshot version.
6. A different eligible family member approves/rejects through an authenticated endpoint. Revalidate both memberships.
7. On execution, atomically consume the approval, verify binding/fingerprint/version/expiry, derive the actor from trusted context, then invoke the runtime.
8. If any check fails, return a non-applied result and preserve the world state.

## API and dependency-injection requirements

- Add an explicit Luma.AI.Core package/project reference to the API host.
- Register the world store and runtime using the existing Luma.AI contracts/implementation; do not duplicate the world persistence engine.
- Keep family context resolution and family policy request-scoped. Never register context-bound policy as singleton.
- Expose authenticated snapshot, command-request, approval-decision, and approved-execution operations. Do not expose a route that bypasses approval.
- Replace or ignore client-provided `ActorId`; the server derives actor identity from the resolved family context.
- Keep the policy fail-closed until durable approval is verified by the host service.

## Required tests before leaving Draft

- A family cannot read or mutate another family's world.
- A world cannot be bound to two families; a family cannot acquire two active worlds in the initial model.
- Unauthenticated, expired-token, revoked-token, suspended-member, and removed-member requests fail.
- A Member cannot approve; requester self-approval fails.
- Expired, rejected, revoked, replayed, fingerprint-mismatched, and stale-version approvals do not mutate the world.
- Concurrent approval consumption permits at most one execution.
- A valid approval by a different Owner/Adult can execute once and only once.
- HTTP/DI tests prove the host derives the actor and never trusts request-body `ActorId`.
- SQLite integration tests verify migrations, uniqueness, foreign keys, transactions, and atomic consumption.

## Rollout and compatibility

- Existing worlds are not automatically assigned to a family. Binding is an explicit, audited operation by an authorized family Owner.
- Existing world snapshots remain in the existing Luma.AI world store. The binding table stores the relationship, not a duplicate snapshot.
- The first beta can use the existing SQLite world-store implementation on a single host. Multi-device synchronization/replication is a separate capability and must not be implied by SQLite alone.
- Keep PR #34 in Draft and do not merge until API integration, migrations, approval flow, and all required tests pass.

## Global Observatório Vivo authorization boundary

Family membership and family approval roles are not global Multiverse administrator authority.

- A valid `LumaFamilyContext`, including an active Owner or Adult membership, grants only the family-scoped capabilities explicitly defined by the family policy. It must never implicitly grant access to the global Observatório Vivo.
- The global observatory read contract is `ILumaObservatoryReadAccessPolicy` in Luma.AI.Core. The API host must provide its implementation and derive the caller from the authenticated server request context.
- The contract intentionally accepts no caller-supplied user ID, family ID, role, or administrator flag. The host implementation must fail closed when the authenticated principal cannot be mapped to a persisted, explicitly authorized global administrator.
- Do not invent or assume a JWT role name, promote every family Owner/Adult, or treat a client-provided claim/parameter as proof of global authority. The authoritative global-administrator assignment and its lifecycle must be defined in LumaCore's persisted authorization model before the host policy is implemented.
- If the persisted global-administrator source is absent, ambiguous, revoked, or unavailable, deny the observatory read. Do not fall back to family membership.
- The host policy must be request-scoped and tested for anonymous callers, ordinary authenticated users, family Owners/Adults without global assignment, revoked/disabled administrators, and explicitly authorized administrators. Denial must occur before any dimension-catalog read.
- This read permission does not authorize structural changes. Dimension creation, deletion, transformation, global rule changes, and other high-impact operations require a separate proposal, simulation, audit, and explicit administrator approval workflow. Missing approval is never consent.

This boundary is a prerequisite for leaving the Observatório Vivo host integration in Draft. It records the security contract; it does not claim that global administrator persistence or the host implementation already exists.



## Dedicated Multiverse Observatório Vivo read role

The host implementation of `ILumaObservatoryReadAccessPolicy` checks the persisted
`multiverse_observer` role assignment. The general `admin` role is deliberately
insufficient: it grants broad LumaCore platform administration and must not implicitly
grant global Multiverse visibility.

The default-role seed creates the `multiverse_observer` role for provisioning, but
does not assign it to any account. A trusted, separately audited operator workflow
must grant or revoke the assignment. Until such a workflow exists and an assignment
is explicitly persisted, Observatory reads remain denied.

The role is read-only. It does not authorize world commands, dimension creation or
deletion, portal manipulation, creature control, or changes to global rules. Those
operations remain behind their separate proposal, simulation, approval, and audit
boundaries. A client-supplied JWT role claim is never sufficient; the API re-reads
the persisted assignment for each Observatory request.


## Read-only Observatório Vivo API

The LumaCore API host registers the preview.4 Luma.AI dimension catalog as a
durable SQLite service at `Universe:ObservatoryDatabasePath` (default:
`App_Data/observatory.db`). It exposes only the following authenticated v1
read operations:

- `GET /api/v1/universe/observatory/dimensions?pageSize=50&continuationToken=...`
  returns a stable, paginated dimension catalog.
- `GET /api/v1/universe/observatory/dimensions/{dimensionId}`
  returns one immutable dimension observation and its portal lifecycle records.

Both operations pass through `LumaObservatoryQueryService`, which checks the
persisted `multiverse_observer` grant before touching the catalog. Invalid
pagination tokens and identifiers return client errors. No HTTP write route is
mapped for dimensions or portals; trusted runtime registration is a separate
server-side capability and does not imply approval to alter world state.
