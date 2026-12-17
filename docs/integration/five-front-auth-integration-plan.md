# Five-front authentication and family integration plan

Status: coordination contract for the five parallel workstreams. This document does not claim that the implementation gates below are complete.

## Baseline verified before this plan
- PR #17, #18, and #19 remain draft.
- PR #19's latest validation run 49782025818 completed successfully: restore, full solution build, and API test suite.
- The invitation lifecycle has focused SQLite coverage; provider-matrix and cross-workstream integration remain open.
- GitHub Issues are disabled for this repository, so this document and its follow-up pull requests are the coordination record.

## Front 1 — Immutable identity and family context
**Goal:** use persisted UserId consistently as the JWT subject and resolve the canonical participant through persisted relationships.

Tasks:
- Reconcile the persistent login subject with the family context resolver.
- Remove username-based subject interpretation from the trusted resolver.
- Verify claim mapping, token expiry, revocation, and active membership revalidation.
- Add integration tests proving that client-selected family IDs cannot change identity.

Exit criteria:
- JWT sub is the immutable persisted UserId.
- Resolver returns only the participant linked to that user and an active family membership.
- Forged, missing, expired, and revoked identity/session claims fail closed.

## Front 2 — Production family authorization
**Goal:** replace test-only authorization with a real host-owned persisted policy.

Tasks:
- Implement the host-owned authorizer against current persisted family membership and role.
- Define which persisted roles may provision, issue, resend, and revoke invitations.
- Revalidate authority at the transaction boundary.
- Add cross-family, suspended-member, removed-member, and insufficient-role denial tests.

Exit criteria:
- No permissive production implementation or client-supplied authority.
- Provisioning and invitation operations share the same persisted authorization policy.

## Front 3 — Private invitation delivery and abuse controls
**Goal:** connect the existing digest-only invitation service to a trusted delivery boundary.

Tasks:
- Define an outbox/delivery abstraction that receives the raw token only inside the trusted host.
- Ensure raw tokens and invitation URLs are excluded from logs, telemetry, and persistence.
- Add retry/idempotency behavior that does not mint multiple active tokens.
- Add host-boundary rate limits and generic failure responses.
- Test delivery failure, resend, expiry, revocation, replay, and concurrent acceptance.

Exit criteria:
- Only the intended private delivery adapter receives the bearer token.
- Storage retains only the token digest and non-secret audit metadata.
- Abuse controls are enforced before any public endpoint is exposed.

## Front 4 — Relational provider validation
**Goal:** validate migrations, constraints, and concurrency on all supported database providers.

Tasks:
- Apply the complete migration chain against an empty database for SQLite, PostgreSQL, and SQL Server.
- Validate composite membership foreign keys, invitation digest uniqueness, and delete behavior.
- Exercise concurrent issue/accept/revoke operations.
- Verify model snapshot and provider-specific SQL behavior.

Exit criteria:
- Provider CI passes without weakening unique constraints or concurrency guarantees.
- Migration behavior is documented and reproducible.

## Front 5 — End-to-end LumaCore and Luma.AI boundary
**Goal:** prove the complete account lifecycle and the host-authoritative AI integration contract.

Tasks:
- Test authorized provisioning -> invitation -> acceptance -> credential login -> JWT -> family context.
- Verify session revocation and membership suspension/removal immediately block subsequent access.
- Add contract tests for Luma.AI context delivery: host-validated family, participant, and conversation identity only.
- Keep world-state authority in Universo Luma; AI output remains a proposal, never an authorization decision.

Exit criteria:
- Full lifecycle and negative-security cases pass on the provider matrix.
- Luma.AI cannot elevate identity, family role, or mutate authoritative world state.
- No public account/invitation endpoint or package publication before all gates pass.

## Integration order and merge policy
The five fronts may be developed in parallel, but integration gates are ordered:
1. Identity reconciliation and production authorization.
2. Private delivery and provider validation.
3. End-to-end lifecycle and Luma.AI contract tests.

Keep PRs draft until their own CI and the combined security/provider suite pass. Do not merge stacked workstreams or expose public endpoints merely because an isolated workflow is green.
