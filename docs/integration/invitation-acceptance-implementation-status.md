# Family invitation lifecycle implementation status

## Implemented in this workstream

- Added FamilyInvitationEntity with a unique SHA-256 token digest and timestamps for creation, expiry, consumption, and revocation.
- Added EF Core mapping for FamilyInvitations, including a composite foreign key to the exact FamilyMemberships row.
- Added a migration that creates Families, FamilyMemberships, and FamilyInvitations. The earlier migration chain did not yet create the persistent family tables, so the schema prerequisite is included explicitly rather than leaving the invitation migration dependent on a table that does not exist.
- Added host-authorized invitation issuance for an existing Invited membership. Tokens contain 256 bits of cryptographic randomness, are returned only to the trusted host caller, and only their digest is persisted.
- Reissuing an invitation revokes previous unconsumed invitations for that membership; a separate host-authorized revoke operation is also implemented.
- Added token acceptance that conditionally consumes the invitation, activates the membership, and replaces the placeholder password hash in one transaction.
- Added focused SQLite tests for digest-only persistence, successful activation, replay rejection, resend invalidation, and suspended-membership rejection.
- Registered the invitation service and bounded lifetime configuration (default 24 hours, maximum seven days).

## Deliberate non-goals / remaining integration work

- No public HTTP endpoint has been mapped. The raw token must not be returned to an untrusted client or written to logs; it remains available only to the trusted host until a private delivery adapter exists.
- The stacked authentication/family-context workstream now supplies a persisted production authorizer: only an authenticated, unrevoked user with an active Owner membership in the target family can issue or revoke invitations. SQLite coverage is included; end-to-end API coverage is still required.
- A delivery adapter (email or another approved private channel), retry/outbox handling, and rate limiting are not implemented. Recipient contact data and provider/key-management decisions must be defined before adding an endpoint; a token must not be placed in a public response or plaintext outbox.
- The earlier invitation-only workflow passed 222/222 API tests on its then-current head. The combined stacked branch has not yet passed CI. Provider-specific migration execution and concurrency behavior still require validation against PostgreSQL and SQL Server in addition to SQLite.
- The family resolver now interprets the JWT `sub` as the persistent numeric UserId and resolves the participant through an active persisted membership. A combined login → family-context → invitation authorization integration test remains required.
- The full solution still has the previously documented baseline failures in Core and Data test projects; this workstream does not suppress those failures.

## Safety gate

Keep this PR in draft. Do not expose account provisioning or invitation acceptance publicly until host authorization, delivery, rate limiting, provider validation, and the combined authentication/family-resolver tests are complete.
