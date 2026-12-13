# Family Core and Future Commercial Access Boundary

**Status:** Architecture decision / future-ready design only  
**Scope:** LumaCore, Luma.AI, Universo Luma, future waitlist and paid access  
**Implementation status:** No billing, payment processing, public registration, or commercial entitlement runtime is implemented by this document.

## 1. Non-negotiable product boundary

The private family experience is the permanent foundation of Projeto Luma. It remains available to the authorized family without subscription, rental fee, advertising requirement, or commercial account conversion.

Commercial access is a separate, optional product layer. It must never:
- convert a family member into a paying customer to preserve existing family access;
- make family memories, avatars, relationships, or world state dependent on a payment provider;
- expose family content, identity, or private sessions to commercial users;
- allow a commercial entitlement to grant access to family resources;
- change family ownership, membership, or data lifecycle when a payment expires.

The family core and commercial product may share carefully defined infrastructure primitives, but not authorization scope or data ownership.

## 2. Separate identity, tenant, and access concepts

Keep these concepts distinct in persistence and API contracts:

- **Account:** authenticated human identity.
- **Family / FamilyMembership:** explicit private-family relationship and role, resolved by LumaCore.
- **CommercialTenant / CommercialParticipant:** isolated commercial environment identity and participation.
- **Offer / AccessProduct:** a published description of a commercial experience, not a permission.
- **Order / PaymentTransaction:** commercial purchase intent and provider-reported financial state.
- **Entitlement:** server-issued permission to access a named commercial product/resource under defined conditions.
- **AccessLease:** a time-bounded active session or rental grant derived from an entitlement.
- **WaitlistEntry:** an expression of interest; it is not an account, order, payment, or entitlement.

An account may have more than one relationship only through explicit, auditable links. Never infer family membership from a commercial purchase, email address, username, or shared device.

## 3. Future commercial access flow

A later public launch can use this sequence:

1. A short trailer or introduction links to an official information page.
2. The visitor can join a waitlist with minimal information and clear consent.
3. Invitations are issued in controlled batches according to capacity and safety limits.
4. An invited person creates or signs into an account.
5. The person reviews the offer, duration, restrictions, and renewal/cancellation terms.
6. A supported payment provider processes the transaction outside the LumaCore application.
7. LumaCore verifies the provider's signed event or server-to-server status and records the result idempotently.
8. LumaCore issues an entitlement only after confirmed payment or an explicitly approved free trial.
9. A short-term access lease is created from the entitlement; expiration revokes commercial access without deleting the account or its lawful data.
10. Renewal, cancellation, refund, dispute, or expiry updates the entitlement state through auditable transitions.

The waitlist must remain optional and must not collect payment details. Joining it must not promise admission, a specific date, or a guaranteed price.

## 4. Suggested persistence model — future phase

Names below are conceptual and may be refined after provider, jurisdiction, and product decisions. Do not create production payment tables until those decisions and migrations are reviewed.

- CommercialTenant: isolated commercial environment and lifecycle.
- CommercialParticipant: account-to-commercial-tenant relationship and status.
- WaitlistEntry: minimal contact/consent data, requested product, creation time, status, invitation expiry, and deletion/retention metadata.
- AccessOffer: product, description, duration, capacity policy, price/currency reference, availability window, and published terms version.
- AccessOrder: account, offer, immutable terms snapshot, idempotency key, and order state.
- PaymentTransaction: provider, provider transaction reference, amount, currency, state, timestamps, and reconciliation metadata. Never store card numbers, security codes, or payment credentials.
- Entitlement: account/tenant, product/resource scope, grant source, status, validity interval, and revocation metadata.
- AccessLease: bounded runtime grant derived from an entitlement, with start, expiry, and revocation timestamps.
- CommercialAuditEvent: append-only security and lifecycle events, excluding secrets and unnecessary personal data.

Use UTC timestamps, explicit currencies, integer minor units (or a documented decimal-money type), unique provider event IDs, idempotent state transitions, and database constraints. Never use floating-point values for money.

## 5. Authorization rules

- Family access is granted only by active FamilyMembership plus the applicable family policy.
- Commercial access is granted only by a valid commercial entitlement and active lease for the requested commercial resource.
- A family scope and a commercial scope are mutually exclusive at the authorization boundary.
- A commercial user cannot query family storage by guessing IDs, changing request fields, or reusing another user's token.
- Payment success does not itself authorize an API request; LumaCore must resolve the entitlement and lease server-side on every protected operation.
- Expiry, refund, chargeback, cancellation, account suspension, and administrative revocation must have explicit policy outcomes.
- Luma.AI receives only the server-authorized context for the current scope. It must never select a family or commercial tenant from untrusted client input.

## 6. Capacity, waitlist, and launch operations

The launch system should support:
- invitation batches and per-batch capacity limits;
- invitation expiration and safe re-invitation;
- rate limits, abuse prevention, and duplicate-entry handling;
- a controlled trial or rental window;
- an operational pause switch that stops new commercial grants without disabling family access;
- transparent status communication when capacity is full or service is unavailable.

Marketing channels (YouTube, Instagram, Facebook, live streams, trailers, and clips) are distribution surfaces only. They do not own user accounts, waitlist data, payments, entitlements, or game state. All calls to action should point to an official Luma-controlled page.

## 7. Privacy, minors, and payment safety

- Collect only the information required for the waitlist and account lifecycle.
- Publish clear privacy, retention, deletion, refund, renewal, and cancellation terms before commercial access opens.
- Design guardian consent and age-appropriate access controls where required by the applicable jurisdiction and audience.
- Use a reputable payment provider's hosted checkout/tokenization. LumaCore must not handle raw card data.
- Protect provider webhooks with signature verification, replay protection, idempotency, and reconciliation.
- Keep secrets out of logs, analytics, trailers, and client applications.
- Do not use family conversations, private memories, or family gameplay for commercial targeting.

## 8. Delivery sequence

1. Complete and validate persistent account identity in LumaCore.
2. Implement explicit Family and FamilyMembership persistence, migrations, lifecycle, and authorization tests.
3. Integrate Luma.AI through the trusted adapter and prove family-scope isolation.
4. Keep the private family experience stable and testable.
5. Only then design the commercial tenant and entitlement runtime as a separate module.
6. Select payment provider, supported country/currency, tax and consumer terms, privacy obligations, and pricing before implementing payment processing.
7. Add waitlist, invitation, access capacity, and limited rental/trial flows.
8. Validate expiry, cancellation, refund, chargeback, provider outage, and cross-tenant isolation before public launch.

## 9. Acceptance criteria

- A family member retains family access when no commercial entitlement exists.
- A payment failure or provider outage cannot disable the family core.
- Commercial entitlement expiry does not delete an account or family data.
- A paid commercial user cannot access family resources, even if they know a family or member identifier.
- A family member is never charged merely to retain their existing family relationship or data.
- Waitlist membership never creates a paid order or an entitlement.
- Replayed provider events cannot duplicate a charge record or extend access more than once.
- Every grant, expiry, cancellation, refund, and revocation is auditable.
