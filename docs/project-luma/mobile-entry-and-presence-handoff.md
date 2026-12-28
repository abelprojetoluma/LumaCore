# Projeto Luma — mobile entry and Presence Handoff

## Status and scope

This is an integration specification, not an implemented Android application.
The current LumaCore repository contains a Blazor WebAssembly UI hosted by the API.
Its status roadmap marks the UI shell and login as functional, while responsive mobile
design and chat UI remain unimplemented. The first mobile milestone must therefore
reuse verified host capabilities without presenting the web shell as a finished native app.

## Experience model

The phone is the user's primary Luma presence and control surface. It has two distinct
modes that share identity and session state:

1. **Luma Assistente** — the landing experience for greeting, status, voice interaction,
   notifications, family controls, and launching the universe.
2. **Universo Luma / Play** — the interactive world view and avatar controls.

The transition between modes is a handoff, not a second login. The user returns to the
assistant without losing the active world session.

## First-launch and return flow

1. Show a lightweight branded loading state and check host availability.
2. If signed out, show the existing authenticated sign-in flow; never store credentials
   in UI preferences or logs.
3. If signed in, open the assistant home with a concise greeting:
   “Oi… vamos seguir para o Universo Luma”.
4. Show service state separately for identity, world session, and optional AI services.
5. On **Entrar no Universo**, request or resume a world session from the authoritative
   host, then transition to Play.
6. On **Voltar à Luma**, return to the assistant while preserving the world session.
7. On app restart, restore only a server-authorized session; expired or revoked sessions
   return to sign-in.

## Presence Handoff

The phone remains the control and assistant endpoint when another screen is active.

- **Phone only:** assistant and play can switch on the same device.
- **PC/TV companion display:** the phone may pair with a display session using a
  short-lived, one-time pairing challenge issued by the host.
- **Disconnect:** revoke the display session without signing out the phone.
- **Lost device:** host-side session revocation invalidates the affected device session.
- **No silent takeover:** a paired screen cannot become the primary identity or gain
  family permissions merely by being paired.

Pairing must be explicit, time-limited, scoped to display capabilities, and revocable.

## Permission and privacy behavior

- Microphone and camera are opt-in at the moment a feature needs them.
- Denial must not block ordinary assistant, account, or play navigation.
- Show a visible recording/capture indicator while camera or microphone is active.
- Do not capture or upload ambient audio/video in the background.
- Face-camera overlays for Studio are a separate user-started recording workflow.
- Notifications must not reveal private family or conversation content on a locked screen
  by default.

## State and service boundaries

- LumaCore authenticates the user, authorizes device and family scope, and issues
  server-controlled session/pairing state.
- The universe runtime owns world-session state and authoritative gameplay transitions.
- Luma.AI supplies optional assistant/dialogue capabilities; AI availability must not
  prevent sign-in, navigation, or resuming a valid world session.
- The UI displays service health honestly and distinguishes unavailable, not-ready,
  and signed-out states.
- The client never decides family membership or grants privileged access.

## Delivery slices

### Slice A — responsive assistant shell
- Mobile-first layout and accessible touch targets.
- Sign-in, assistant landing, service status, and navigation states.
- No dependency on world gameplay being available.

### Slice B — world-session handoff
- Authenticated create/resume/end world-session contracts.
- Return-to-assistant without losing a valid world session.
- Expiry, revocation, retry, and offline behavior tests.

### Slice C — paired display
- One-time pairing challenge, capability-scoped display token, expiry, and revoke.
- Phone remains the primary control surface.
- Tests for replay, expired challenge, revoked device, and privilege escalation.

### Slice D — voice and Studio capture
- Explicit per-session microphone/camera permissions.
- Visible capture state, user-controlled stop, and no background capture.
- Independent tests for permission denial and interrupted capture.

## Acceptance criteria for the first beta

- A user can sign in and reach the assistant home on a narrow mobile viewport.
- The greeting and entry action are visible without scrolling on a typical phone screen.
- If AI or world services are unavailable, the assistant explains the state and does not
  falsely report that the universe has opened.
- Returning from Play restores the assistant without a second sign-in while the session
  remains valid.
- Sign-out and device revocation invalidate server sessions.
- No microphone, camera, or Studio capture starts without a direct user action.
- Automated UI and contract tests cover signed-out, ready, unavailable, expired, and
  revoked states.

## Explicit non-goals for this slice

Native Android packaging, iOS, VR/AR rendering, TV controller mapping, live streaming,
face-camera overlays, and full gameplay UI are later integrations. This specification
does not claim those capabilities exist today.
