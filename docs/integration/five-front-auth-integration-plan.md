# Five-front authentication and family integration plan

Status: active coordination contract. Implementation gates remain open until verified by integrated CI.

## Latest verified baseline — 16 December 2026 (rechecked)
- PR #17 head validation is green across PostgreSQL, SQL Server, SQLite, Windows CI, and Ubuntu CI.
- PR #18 dedicated controlled-provisioning validation is green.
- PR #19 dedicated invitation-lifecycle validation is green.
- PR #15 persistent-authentication workflow builds successfully, but its full solution test step fails: 37 Core tests and 1 Data test fail; API tests pass (212/212) and BackgroundProcessing tests pass (118/118). This is an existing baseline blocker, not a green authentication gate.
- PR #15, #17, #18, #19, and #21 remain draft/open; no merge or integrated lifecycle validation is established by these isolated runs.
- PR #17's green provider matrix does not resolve the verified contract mismatch with #15 and the newer #18/#19 membership schema.

## Current verified gate status
| Front | Evidence | Remaining blocker |
|---|---|---|
| 1. Immutable identity | #15 build passes; API suite 212/212 | Full solution tests fail (37 Core, 1 Data); resolver still treats `sub` as username in #17 |
| 2. Family context | #17 SQLite, PostgreSQL, SQL Server, Windows and Ubuntu workflows pass | Reconcile UserId subject, public family GUID lookup, and current membership status model |
| 3. Provisioning authorization | #18 dedicated workflow passes | Production host-owned authorizer and role policy still not registered/verified |
| 4. Invitation lifecycle | #19 dedicated workflow passes | Private delivery/outbox, rate limiting, concurrency and provider migration validation remain |
| 5. End-to-end integration | Contract and test sequence documented in this PR | No integrated login-to-family-to-invitation test run yet |

These results are evidence for isolated workstream checks only. Do not mark the milestone complete or expose public provisioning/invitation endpoints until the remaining blockers and integrated gates pass.

## Latest verified baseline — 16 December 2026
- PR #17, #18, #19, and #20 are open draft pull requests; none is merged.
- PR #19 validation run 49782025818 completed successfully: restore, full solution build, and API suite.
- PR #19 has focused SQLite coverage; PostgreSQL/SQL Server validation and cross-workstream integration remain open.
- GitHub Issues are disabled, so the plan and follow-up draft PRs are the work tracking mechanism.

## Current milestone — identity and authorization reconciliation
This is the active gate before invitation delivery and end-to-end integration.

### Verified contract conflicts to resolve
1. PR #15 persistent authentication emits the persisted UserId as AuthenticatedUser.Subject and uses it as the JWT subject.
2. PR #17's resolver currently interprets sub as a normalized username. This is incompatible with the persistent authentication contract.
3. PR #17's resolver queries the older membership shape (IsActive/RevokedAtUtc). PRs #18/#19 use FamilyMembershipStatus (Invited, Active, Suspended, Removed) and persisted Role.
4. PR #17 treats the selected public family GUID as if it were the membership's internal family key. The current family model distinguishes the public family identifier from its internal FamilyId; resolve the public ID to the persisted family first.
5. PR #18/#19 depend on a real host-owned IFamilyAccountProvisioningAuthorizer, but no production implementation is registered. Tests use a test authorizer only.

### Exit criteria
- JWT sub is the immutable persisted UserId; username remains lookup/display data only.
- Resolver maps sub to the persisted user, resolves the selected family by its public ID, and requires that exact user's Active membership.
- Session jti, expiry, and revocation are checked and membership is revalidated for protected operations.
- A production host authorizer checks current persisted membership and explicit role policy; no permissive fallback exists.
- Tests cover wrong family, wrong subject, inactive/suspended/removed membership, revoked/expired session, and role denial.
- PR #17/#18/#19 are reconciled against one schema and one identity contract before merge.

## Front 1 — immutable identity and family context
Status: active; contract conflict identified, implementation pending.
- Align PR #17 resolver with PR #15 immutable UserId subject.
- Resolve public family ID to internal persisted family key.
- Replace legacy IsActive membership checks with current FamilyMembershipStatus.Active.
- Verify JWT claim mapping, expiry, revocation, and membership revalidation.
- Add forged/missing identity and cross-family tests.

## Front 2 — production family authorization
Status: active; production implementation pending.
- Implement host-owned authorizer against persisted family membership and role.
- Define explicit permissions for provisioning, invitation issue/resend/revoke.
- Revalidate authority within transaction boundaries.
- Add cross-family, suspended/removed-member, and insufficient-role tests.

## Front 3 — private invitation delivery and abuse controls
Status: queued behind identity and authorization.
- Define trusted outbox/delivery adapter; raw tokens must never be logged or exposed to untrusted callers.
- Add bounded retries/idempotency, rate limits, and generic responses.
- Test delivery failure, resend, expiry, revocation, replay, and concurrency.

## Front 4 — relational provider validation
Status: queued; SQLite focused coverage exists.
- Apply the full migration chain from empty databases on SQLite, PostgreSQL, and SQL Server.
- Validate composite FKs, unique token digest, delete behavior, and concurrent issue/accept/revoke.
- Keep provider CI failures visible; do not weaken constraints to obtain green runs.

## Front 5 — end-to-end LumaCore and Luma.AI boundary
Status: queued behind fronts 1–4.
- Test authorized provisioning -> invitation -> acceptance -> credential login -> JWT -> family context.
- Verify revocation and membership suspension/removal block subsequent access.
- Deliver only host-validated family, participant, and conversation context to Luma.AI.
- Universo Luma remains the authority for world state; AI output is a proposal, not an authorization decision.

## Integration order and merge policy
The five fronts can be developed in parallel, but merge gates are ordered:
1. Identity/schema reconciliation and production authorization.
2. Private delivery and provider validation.
3. End-to-end lifecycle and Luma.AI contract tests.

Keep all dependent PRs draft until their own CI and the combined security/provider suite pass. Do not expose public account/invitation endpoints or publish packages before all gates pass.
