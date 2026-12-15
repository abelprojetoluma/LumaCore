# Luma.AI.Core + LumaCore integration

## Current boundary

- `Luma.AI.Core` owns conversation-memory contracts, scoped authorization abstractions, and its SQLite-backed implementation.
- `LumaCore.Core` remains framework-agnostic and must not take a direct dependency on the AI package.
- Runtime integration belongs in the dedicated `LumaCore.LumaAIAdapter` hosting layer.
- The trusted adapter implementation and authorization tests are tracked separately in [PR #8](https://github.com/abelprojetoluma/LumaCore/pull/8). Do not duplicate that adapter in this foundation PR.
- Authentication and authorization remain responsibilities of the LumaCore host. A conversation identifier is a storage key, not proof of identity or family membership.

## Integration sequence

1. Publish `Luma.AI.Core 2.0.0-preview.2` and verify that LumaCore can restore it.
2. Pin that exact published version centrally in `src/Directory.Packages.props`.
3. Keep the dedicated adapter bound to the public package contracts and the host's validated session/family membership services.
4. Register the adapter through the host's dependency-injection composition root, with one engine/facade per authorized conversation scope.
5. Run tests for scope isolation, bounded history, deletion idempotency, authorization on every operation, revocation, and failure handling.
6. Keep cross-device synchronization, multi-host coordination, encryption, and conflict resolution outside the SQLite package until their dedicated services are designed.

## Package access and publication

`Luma.AI.Core 2.0.0-preview.2` has now been published to GitHub Packages from the tested release branch.

- Package workflow: [successful preview.2 publication](https://github.com/abelprojetoluma/Luma.Ai/actions/runs/49625133963).
- The publication run passed restore, the full Release test suite, package creation, package-content inspection, and the GitHub Packages push.
- The adapter validation workflow has been updated to use the current setup-dotnet actions and verify the published package through the consuming repository's package feed.
- The adapter workflow must still complete its package restore/build, authorization tests, and LumaCore regression tests before this integration is accepted.

The preferred package access configuration is granting the `abelprojetoluma/LumaCore` repository Actions **Read** access in the `Luma.AI.Core` package settings. The workflow supports a dedicated read-only token as a fallback.

See [GitHub Packages access instructions](github-packages-access.md).

## CI responsibility

The package-connection workflow proves two separate things:

- the selected, actually published NuGet package can be authenticated, restored, and compiled from GitHub Packages;
- the current LumaCore core tests and API host still build independently.

A successful package probe is not, by itself, proof that runtime integration has been implemented. The adapter PR must also pass its authorization tests and full regression suite.
