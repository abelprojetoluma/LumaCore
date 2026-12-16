# Identity and family-context reconciliation

Status: implementation workstream opened from the five-front integration plan. This document records the compatibility contract and the first acceptance slice; it does not claim that the resolver has already been corrected.

## Confirmed cross-PR incompatibility

- Persistent authentication (PR #15) issues the immutable persisted `UserId` as JWT `sub`. Username is display/lookup data and may change independently.
- The family resolver introduced in PR #17 normalizes `sub` as though it were a username, and also falls back to `ClaimTypes.NameIdentifier` and `Identity.Name`. That is incompatible with the persistent identity contract and can accidentally turn display data into an authorization key.
- The family-membership model evolved in the provisioning/invitation work (PRs #18/#19). The resolver must target the final persisted membership shape and its canonical public family identifier, not mix earlier `IsActive`/GUID assumptions with the later status/internal-key model.

## Canonical contract

1. JWT `sub` is the immutable persisted `UserId`, serialized using one documented invariant representation.
2. The resolver reads only the validated `sub` claim as the account identity. It must not fall back to username, email, display name, `Identity.Name`, or client-supplied participant IDs.
3. The selected public family identifier is a selector only. Resolve it to the canonical persisted family row, then require an active membership row for the authenticated `UserId`.
4. Resolve the participant through the persisted User -> Participant relationship. Never accept a participant identifier from the client or infer it from the username.
5. Check token expiry and revocation, then revalidate membership and required role at the protected operation boundary. Missing or ambiguous records fail closed.
6. Family role and membership status come only from persisted host data. Luma.AI receives the host-validated context as read-only authority metadata; it cannot grant membership, change roles, or mutate authoritative world state.

## First implementation slice

- Reconcile the resolver's identity lookup with the immutable `UserId` subject.
- Align family selection and membership queries with the final entity/migration model on the stacked branch.
- Remove username/display-name fallback paths from authorization.
- Add tests for a valid immutable subject, a username used as `sub`, missing/malformed subject, mismatched family selector, inactive/revoked membership, expired token, and revoked session.
- Add a regression test proving that changing a username does not change the account's family authorization.

## Acceptance gate

This slice is complete only when the API build and focused resolver tests pass on the fully stacked authentication + provisioning + invitation branch. The full solution/provider matrix and end-to-end lifecycle remain separate gates. Keep the workstream draft and do not expose family endpoints until those gates pass.
