# Family invitation lifecycle implementation status

## Current verified state — PR #19 head 8efd6398

The following implementation is present in the current PR head:

- Persistent `FamilyInvitationEntity` with a unique SHA-256 token digest; raw 256-bit bearer tokens are not stored.
- EF Core mapping and migration for `Families`, `FamilyMemberships`, and `FamilyInvitations`, including a composite foreign key to the exact membership.
- Invitation issuance, resend invalidation, explicit revocation, bounded expiry (24-hour default; maximum seven days), and single-use acceptance.
- Acceptance conditionally consumes the token, activates the matching invited membership, records `JoinedAtUtc`, and replaces the placeholder password hash in a transaction.
- `PersistedFamilyAccountProvisioningAuthorizer` is now implemented and registered in `AddUserManagementFeatureCore`. It resolves the caller from the immutable numeric database UserId in `sub` (or mapped `NameIdentifier`) and checks the persisted family membership, active status, and Owner/Adult role.
- Focused SQLite tests cover invitation lifecycle behavior; separate authorizer tests cover Owner/Adult versus Member and inactive membership states.
- Dedicated GitHub Actions run 50694843551 completed successfully: Restore, Build, and API suite passed.

## Important verification distinction

The production authorizer implementation and DI registration are now present in PR #19; the earlier statement that the implementation itself was absent is outdated.

The remaining identity integration gate is to prove that the actual authentication issuer emits the same immutable numeric database UserId expected by the authorizer, and that the complete login-to-family authorization path uses it consistently. Invitation lifecycle tests currently use a test authorizer, so they do not replace the production-authorizer integration test.

## Remaining gates before leaving Draft

1. **Issuer identity/audit contract:** `FamilyInvitationEntity.IssuedBySubject` currently stores the caller's raw `sub`/NameIdentifier string. Reconcile this with the lifecycle contract's requirement to audit a persisted user ID; either persist a typed database UserId or explicitly define and test the subject-to-user mapping.
2. **Delivery boundary:** add a private delivery abstraction and durable outbox. Persist before dispatch; retries must reuse the same live invitation rather than minting another token. Never persist or log the raw token or full invitation URL.
3. **Abuse controls:** add host-boundary rate limits for issue, resend, revoke, and accept; keep invalid/expired/revoked/unknown responses generic.
4. **Concurrency and rollback:** add parallel acceptance and issue/resend/revoke tests. Prove exactly one acceptance succeeds and that token consumption, membership activation, and password update roll back together on failure.
5. **Provider matrix:** execute migration up/down and lifecycle/concurrency tests against PostgreSQL and SQL Server as well as SQLite; document any unsupported provider explicitly.
6. **Integrated authentication path:** verify login -> immutable persisted UserId -> current family authorization -> invitation issue/accept -> login with the new password -> revocation/session invalidation.
7. **Release gate:** review dependency advisories, remove Draft only after all gates pass, and request final review.

## Safety boundary

Keep this PR in Draft. No public invitation/account-creation endpoint is enabled. Do not expose the raw token to an untrusted client or activate public endpoints until delivery, rate limiting, provider, concurrency, and integrated authentication gates pass.
