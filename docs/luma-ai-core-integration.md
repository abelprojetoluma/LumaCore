# Luma.AI.Core + LumaCore integration

## Current boundary

- `Luma.AI.Core` owns conversation-memory contracts and its SQLite-backed implementation.
- `LumaCore.Core` remains framework-agnostic and must not take a direct dependency on the AI package.
- The integration belongs in a dedicated adapter/hosting layer, not in the LumaCore core library.
- Authentication and authorization remain responsibilities of the LumaCore host. A conversation identifier is a storage key, not proof of identity or family membership.

## Integration sequence

1. Publish a version of `Luma.AI.Core` and verify that the LumaCore repository can restore and compile against it.
2. Pin that exact published version centrally in `src/Directory.Packages.props`.
3. Add a dedicated adapter project that references `LumaCore.Core` and `Luma.AI.Core`.
4. Implement the adapter against the actual public contracts exposed by the published package; do not duplicate or guess those contracts.
5. Register the adapter through the host's dependency-injection composition root.
6. Add tests for scope isolation, bounded history, deletion idempotency, authorization boundaries, and failure handling.
7. Keep cross-device synchronization, multi-host coordination, encryption, and conflict resolution outside the SQLite package until their dedicated services are designed.

## CI responsibility

The package-connection workflow must prove two separate things:

- the selected NuGet package can be authenticated, restored, and compiled from GitHub Packages;
- the current LumaCore solution and core tests still build independently.

A successful package probe is not, by itself, proof that runtime integration has been implemented.
