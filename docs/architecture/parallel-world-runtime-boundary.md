# Universo Luma — Parallel World Runtime Boundary

## Goal

Build the world runtime in parallel with Luma.AI so that the first runnable Universo Luma does not have to wait for the intelligence subsystem, and Luma.AI does not have to wait for a complete game world. Both sides integrate through versioned contracts from the beginning.

## Ownership boundaries

- **Universo Luma runtime** owns simulation time, world state, locations, entities, creatures, NPCs, relationships, events, rules, and persistence.
- **Luma.AI** owns model orchestration, bounded reasoning context, memory abstractions, and structured character proposals.
- **Luma Avatar** is an in-world character/persona. It is not the Luma.AI Núcleo.
- **LumaCore host** owns authentication, family/account authorization, trusted APIs, and orchestration between modules.

The world runtime must not depend on an AI provider to start, advance its clock, load persisted state, or process ordinary deterministic world events.

## Minimal world runtime slice

1. World and entity identity contracts.
2. Simulation clock with pause/resume and offline elapsed-time policy.
3. Versioned event envelope and append/replay boundary.
4. Persistent world snapshot plus ordered event history.
5. Deterministic rule processing for the initial scene.
6. NPC/creature state model with identity, goals, relationships, and bounded autonomy.
7. AI decision-request adapter that can be disabled or replaced by a test double.

Offline progression must be bounded by explicit simulation policy and resource budgets. Replaying an event must be idempotent. Critical or destructive world changes must pass the configured approval policy rather than being accepted from an AI proposal alone.

## Event flow

The world emits a typed event or decision request. The trusted host authenticates and scopes the request before forwarding the minimum required context to Luma.AI. Luma.AI returns a structured proposal. The world validates the proposal against current state, rules, permissions, and entity capabilities, then commits or rejects it and emits a result event.

The world runtime remains the source of truth. Model output is advisory until validated and committed by the world.

## Parallel workstreams

- **World foundation:** domain model, simulation clock, persistence, event log, initial scene.
- **World behavior:** NPC/creature autonomy, relationships, goals, discovery, and progression rules.
- **AI foundation:** Luma.AI identity/context/memory/provider work continues independently in its own repository.
- **Integration:** shared schemas, host adapter, authorization, replay, failure recovery, and end-to-end tests.

The first scene and its entities should be usable with deterministic scripted behavior while the AI adapter is still under development. The AI adapter should be testable against simulated events before the complete world exists.

## Acceptance criteria for the first joint runtime

- The world starts and loads persisted state without requiring Luma.AI or an external model.
- Simulation events can be processed, persisted, replayed, and deduplicated.
- The Avatar identity is distinct from the Núcleo identity.
- Authorized world context can be sent to Luma.AI through a versioned adapter.
- AI proposals are validated by the world before any state change.
- Provider outages do not halt world progression.
- Tests cover standalone world behavior, standalone AI contracts, authorization boundaries, and the integrated event cycle.

## Implementation boundary

This document defines the architecture and acceptance criteria only. It does not claim the world runtime or autonomous offline simulation is already implemented. Keep the domain runtime independently packageable; avoid coupling world rules to ASP.NET, database-provider details, or a specific AI vendor. A dedicated Universo Luma repository/module can be introduced when its source layout and ownership are established.
