# ADR: Private delivery for family invitations

- Status: Proposed for implementation
- Date: 2026-12-20
- Scope: PR #19, family invitation lifecycle

## Context

The invitation service creates a high-entropy bearer token, persists only its SHA-256 digest, and returns the raw token to its trusted caller after the database transaction commits. Durable delivery requires retries after process restarts, but a retry must not mint a replacement invitation or persist the bearer token in plaintext.

A database-only outbox containing a plaintext token or a URL containing that token would turn a database read or backup leak into account-activation capability. Keeping only the token digest is insufficient for delivery because the original token cannot be reconstructed from the digest.

## Decision

Use a transactional outbox whose sensitive delivery envelope is protected with ASP.NET Core Data Protection before it is persisted.

The implementation must satisfy all of these constraints:

1. Generate the invitation once. Persist the invitation digest and the outbox record in the same database transaction.
2. Protect the minimal delivery envelope (recipient address and raw token; construct the final URL only at dispatch time) with a dedicated Data Protection purpose string scoped to family invitation delivery and a versioned envelope format.
3. Persist only the protected ciphertext in the outbox. Never persist the raw token, token-bearing URL, or plaintext delivery body.
4. Persist and protect Data Protection keys outside the application database, using a durable shared key ring, encryption at rest, and access restricted to the service identity. Production startup must fail closed if the configured durable key protection/storage is absent; do not silently fall back to ephemeral keys.
5. The worker unprotects the envelope only immediately before dispatch. It must never include token, ciphertext, URL, recipient address, or message body in logs, traces, exception text, metrics labels, or diagnostic artifacts.
6. Use a stable idempotency key derived from the persisted invitation ID. Retries reuse the same outbox row and the same still-valid invitation; they must never call invitation issuance again.
7. Use a lease/claim protocol with bounded attempts, backoff, and lease expiry. Delivery is at-least-once: the provider may receive a duplicate if a worker crashes after provider acceptance but before marking the row delivered. Where supported, pass the stable idempotency key to the provider.
8. On successful delivery, erase the protected envelope and retain only non-sensitive delivery metadata needed for audit. On permanent failure or invitation expiry/revocation, mark the outbox item terminal and erase the protected envelope.
9. If unprotect fails (missing/rotated key, tampering, invalid purpose, unsupported envelope version), fail closed, mark a non-sensitive terminal/review state, and do not regenerate or expose a token.
10. Keep the outbox worker and delivery provider private to the trusted server. No anonymous/public invitation endpoint is part of this decision.

## Proposed outbox metadata

- Outbox ID
- Invitation ID (foreign key)
- Stable idempotency key (unique)
- Protected payload (nullable after terminal/success state)
- CreatedAtUtc, NextAttemptAtUtc, nullable LeaseUntilUtc
- AttemptCount, status, nullable DeliveredAtUtc, nullable LastFailureCode

Do not store raw token, invitation URL, plaintext email body, or secrets in failure details. Avoid storing recipient address in clear text unless an explicit operational requirement and retention policy justify it.

## Transaction and dispatch sequence

1. Generate token and digest in memory.
2. Protect the minimal envelope using the configured Data Protection purpose.
3. In one transaction, revoke any prior invitation, insert the new invitation digest, and insert the protected outbox envelope with a stable idempotency key.
4. Commit.
5. A background worker claims due rows with a lease and dispatches the same invitation to the configured private provider.
6. On success, clear the protected envelope and mark delivered. On transient failure, schedule retry with backoff without changing the invitation token. On permanent failure, expiry, or revocation, clear the envelope and mark terminal.
7. A resend is a new invitation and a new outbox item; the previous invitation and its pending delivery item must be invalidated/terminalized transactionally.

## Required tests

- Database inspection proves the outbox contains ciphertext, not the token, URL, recipient/body plaintext, or digest.
- Only the expected purpose and supported envelope version can unprotect the payload.
- Missing/invalid key material fails closed; ephemeral-key configuration is rejected in production.
- Invitation and outbox creation commit or roll back together.
- Retry reuses the same invitation ID and idempotency key and does not issue a new token.
- Lease expiry allows recovery after worker interruption; duplicate delivery behavior is documented and tested.
- Resend/revoke/accept/expiry terminalizes pending delivery and clears protected payload.
- Logs and exception paths contain no token, URL, ciphertext, or recipient data.
- Provider contract tests verify idempotency support where available and explicitly document at-least-once behavior otherwise.

## Consequences and unresolved deployment input

This design protects the database/outbox from direct plaintext token disclosure, but security depends on protecting the Data Protection key ring separately from the database. A database attacker who also obtains the key ring and service authorization may decrypt pending deliveries. Key backup, rotation, access control, and recovery procedures must be operationally tested.

Before production delivery is enabled, select and configure the actual durable key-ring store/protection mechanism and the private delivery provider. No provider, key store, or credentials are assumed by this ADR.
