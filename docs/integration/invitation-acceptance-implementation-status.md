# Family invitation lifecycle implementation status

## Current verified state — 20 December 2026

The current PR #19 head is `8278682d4e99d21323ecb733facaec7b13b2c546`. Its dedicated GitHub Actions run **50696490648** completed successfully on that exact SHA (Restore, Build, and API suite). The current PR #18 and PR #29 heads were also validated successfully; PR #29's adapter authorization tests and the persistent-authentication workflow passed.

Implemented in the current branch:

- Persistent `FamilyInvitationEntity` with a unique SHA-256 token digest; raw 256-bit bearer tokens are not stored.
- EF Core mapping and migration for `Families`, `FamilyMemberships`, and `FamilyInvitations`, including a composite foreign key to the exact membership.
- Invitation issuance, resend invalidation, explicit revocation, bounded expiry (24-hour default; maximum seven days), and single-use acceptance.
- Acceptance conditionally consumes the token, activates the matching invited membership, records `JoinedAtUtc`, and replaces the placeholder password hash in a transaction.
- `PersistedFamilyAccountProvisioningAuthorizer` is registered in `AddUserManagementFeatureCore`. It reads the immutable numeric database UserId from JWT `sub` (or mapped `NameIdentifier`) and checks persisted family membership, active status, and Owner/Adult role.
- `PersistentUserAuthenticationService` returns the database `UserEntity.Id` as the authenticated subject; `JwtTokenFactory` writes the supplied subject to the JWT `sub` claim.
- Focused SQLite tests cover invitation lifecycle and persisted authorization rules.

## Verification boundary

The current passing workflows prove the build and the test suites they execute. They do **not** yet prove the entire production path from database-backed login, through bearer-token validation, to the persisted family authorizer and invitation operation. The existing auth HTTP test harness substitutes an in-memory authentication service; invitation service tests use a test authorizer. A dedicated end-to-end test using the production registrations and a persisted user is still required.

## Remaining gates before leaving Draft

1. **End-to-end identity and authorization:** test database-backed login -> JWT `sub` -> bearer-token validation -> persisted family authorization -> invitation operation, using the production DI registrations and a persisted Owner/Adult membership.
2. **Issuer identity/audit contract:** `FamilyInvitationEntity.IssuedBySubject` stores the raw authenticated subject string. Confirm and test whether the audit contract requires a typed database UserId instead.
3. **Delivery boundary:** add a private delivery abstraction and durable outbox. Persist before dispatch; retries must reuse the same live invitation rather than minting another token. Never persist or log the raw token or full invitation URL.
4. **Abuse controls:** add host-boundary rate limits for issue, resend, revoke, and accept; keep invalid/expired/revoked/unknown responses generic.
5. **Concurrency and rollback:** add parallel acceptance and issue/resend/revoke tests. Prove exactly one acceptance succeeds and that token consumption, membership activation, and password update roll back together on failure.
6. **Provider matrix:** execute migration up/down and lifecycle/concurrency tests against PostgreSQL and SQL Server as well as SQLite; document any unsupported provider explicitly.
7. **Release gate:** review dependency advisories, remove Draft only after all gates pass, and request final review.

## Safety boundary

Keep this PR in Draft. No public invitation/account-creation HTTP endpoint is enabled. Do not expose raw tokens to untrusted clients or activate public endpoints until delivery, rate limiting, provider, concurrency, and integrated authentication gates pass.
