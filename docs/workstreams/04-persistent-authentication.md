# Workstream 4/5 — Persistent accounts, credentials, and session lifecycle

## Purpose

Replace the in-memory bootstrap login with a persistent account and credential flow.
The API must issue access tokens only after verifying a stored password hash, and must
be able to revoke a session independently of the user's family membership.

This is an implementation contract. It does not enable chat or make the current
bootstrap authentication safe for public exposure.

## Required account model

- Use the existing immutable `UserId` as the account identifier and JWT subject.
- Keep username/display-name data separate from identity; normalize usernames for
  uniqueness and lookup.
- Store only password hashes and the parameters needed to verify them. Never persist,
  log, return, or compare plaintext passwords outside the verification operation.
- Use the existing `IPasswordHasher` abstraction and its versioned/parameterized hash
  format. Keep verification compatible with existing hashes and support rehash-on-login
  when parameters are upgraded.
- Do not silently create privileged family memberships during ordinary login.

## Required authentication flow

1. Accept credentials over HTTPS only.
2. Normalize the username using one shared normalization rule.
3. Resolve the persistent account by normalized username.
4. Verify the supplied password using the password-hasher abstraction. Use a generic
   authentication failure for unknown users and incorrect passwords.
5. Apply account status and security policy checks before issuing tokens.
6. Issue a signed access token with immutable `sub = UserId` and a unique `jti`.
7. Persist enough session/revocation state to invalidate the token before its expiry.
8. On logout, revoke the current `jti`; on administrative session revocation, revoke
   the selected session(s) without deleting the account.
9. Recheck revocation and active family membership on protected requests as defined
   by Workstream 3.

## Security requirements

- Never use username, email, display name, or client-supplied IDs as the JWT subject.
- Never store plaintext passwords or reversible password encryption.
- Use constant-time password-hash verification through the hasher implementation.
- Do not reveal whether an account exists during login or password-reset initiation.
- Apply bounded login throttling/rate limiting and avoid account-enumeration signals.
- Do not log passwords, password hashes, access tokens, refresh tokens, or secrets.
- Keep signing keys and database credentials outside source control.
- Session revocation must fail closed if its authoritative store cannot be checked.
- Password changes and account disablement must invalidate or rotate affected sessions
  according to an explicit policy.

## Required automated tests

### Persistent account store

- Account creation persists an immutable `UserId` and normalized unique username.
- Duplicate normalized usernames are rejected safely.
- Password hashes are persisted; plaintext is never persisted.
- Correct password succeeds; incorrect password and unknown account return equivalent
  public authentication failures.
- Disabled or locked accounts cannot obtain a token.

### Token and session lifecycle

- JWT `sub` equals the persisted `UserId`, never the username.
- Every issued token has a unique `jti` and bounded expiry.
- Logout revokes only the intended session.
- Revoked, expired, malformed, and unknown sessions are denied.
- Session revocation remains effective across API process restarts.
- Password change/account disablement applies the documented session invalidation policy.

### Integration and regression

- Existing bootstrap-only login is not exposed as a production authentication path.
- The resolver from Workstream 3 consumes the persistent identity and revocation store.
- Unauthorized requests are rejected before model or memory dependencies are invoked.
- Persistence tests run against SQLite, PostgreSQL, and SQL Server where supported.

## Completion gate

Workstream 4 is complete only when persistent account lookup, password verification,
token issuance, durable revocation, and their integration tests pass. Chat remains
disabled until Workstreams 2, 3, and 4 are implemented and validated together.
