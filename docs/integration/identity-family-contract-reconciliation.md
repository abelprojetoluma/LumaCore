# Identity and family contract reconciliation — milestone 1

Status: implementation specification for the active integration milestone. This document records the verified mismatch between current workstreams; it does not claim the code changes are complete.

## Source contracts inspected
- PR #15, branch workstream/04-persistent-authentication: AuthenticatedUser carries a stable Subject; the persistent authentication service sets it from the persisted user ID, and the auth endpoint issues the JWT with user.Subject.
- PR #17, branch feature/family-membership-host-context: LumaFamilyContextResolver currently reads sub, normalizes it as a username, and queries the older IsActive membership shape.
- PR #18/#19: the family model uses a public family GUID separately from the internal family key; memberships use FamilyMembershipRole and FamilyMembershipStatus. The invitation/provisioning services require host-owned authorization.

## Required code reconciliation

### A. Subject identity
- Treat JWT sub as the immutable persisted UserId only.
- Parse/resolve the subject using the repository's actual UserId value-object API; do not compare it to UsernameNormalized.
- Load the canonical participant through the persisted User -> Participant relationship.
- Keep username only for credential lookup and display.
- Do not add a fallback from malformed or missing sub to username or Identity.Name.

### B. Selected family
- Treat the request's selected family GUID as a public selector, never as membership proof or the internal family key.
- Resolve FamilyEntity.PublicId to its persisted family entity/key.
- Query the exact membership by resolved internal family key and authenticated persisted UserId.
- Return the participant linked to that same user; never select a participant independently of the authenticated user.

### C. Membership state
- Replace legacy boolean IsActive and legacy revocation timestamp assumptions with the current status lifecycle.
- Only FamilyMembershipStatus.Active grants normal family access.
- Invited, Suspended, and Removed must fail closed.
- Revalidation must query current persisted membership state, not trust a previously resolved context alone.

### D. Session validity
- Preserve MapInboundClaims = false so standard sub, jti, and exp claims are read consistently.
- Require an authenticated principal, a valid immutable subject, a non-empty jti, a valid future exp, and a non-revoked session.
- Recheck expiry, revocation, and active membership at protected-operation boundaries.

### E. Production family authorization
- Implement and register a production IFamilyAccountProvisioningAuthorizer owned by the host.
- Resolve the caller from the validated JWT subject to the persisted user.
- Resolve the target family by public ID, then check current persisted membership and role.
- Define the explicit permission matrix for provisioning, invitation issue, resend, and revoke; do not infer privilege from client claims.
- Fail closed for unknown users/families, inactive membership, insufficient role, and unavailable authorization state.
- Do not register a permissive fallback. Test doubles remain test-only.

## Required tests
1. Valid JWT subject resolves the correct persisted user and canonical participant.
2. Username-like, malformed, missing, or foreign UserId subject is rejected.
3. A valid user cannot select another participant by changing family selector.
4. Public family GUID resolves correctly to the internal family key.
5. Only Active membership resolves; Invited, Suspended, and Removed do not.
6. Revoked and expired sessions fail at initial resolution and subsequent revalidation.
7. Caller from family A cannot provision/invite/revoke in family B.
8. Role policy rejects Member and allows only roles explicitly authorized by host policy.
9. Invitation issue/acceptance and provisioning use the same persisted membership schema.
10. Integration test covers persistent login -> JWT -> family resolver -> host authorization.

## Acceptance gate
The milestone is complete only when the implementation compiles against the PR #18/#19 schema, the above tests pass, and the dependent PRs have a compatible base/merge order. A green isolated workflow on the old PR #17 schema is not sufficient.
