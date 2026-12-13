# LumaCore.LumaAIAdapter

Trusted server-side bridge between LumaCore authentication/family membership and the
versioned Luma.AI.Core memory contracts.

## Security behavior

- Resolves the account only from `ILumaAuthenticatedSessionAccessor` (validated JWT subject).
- Resolves active family membership from the database; a requested family ID is only a selector.
- Revalidates the session (including revocation through the session accessor) and membership
  for every read, append, and delete operation.
- Binds private conversation scopes to the authenticated account and family.
- Exposes the resulting private conversation facade as `ILumaConversationMemory`, so `LumaIntelligenceEngine` can use the authorized path without accepting caller-selected conversation IDs.
- Denies family-shared memory and unsupported operations until explicit share grants exist.
- Does not expose the underlying store or accept client-supplied roles, account IDs, or membership IDs.

## Package dependency

The project consumes `Luma.AI.Core 2.0.0-preview.2` from GitHub Packages.
The `2.0.0-preview.2` package must be published from the Luma.AI authorized-memory integration branch after its CI passes. The package is published by the Luma.AI repository workflow
`.github/workflows/publish-core-package.yml`.

A consumer CI environment must configure a read-only GitHub Packages token as
`LUMA_AI_PACKAGES_TOKEN` and authenticate to
`https://nuget.pkg.github.com/abelprojetoluma/index.json` before restoring this project.
The token must have `read:packages` access to the private package. Do not commit credentials.

## Deliberate limitations

- No family-shared resource access until grant/revoke entities, audited lifecycle, and tests exist.
- No API endpoints are exposed by this library.
- The adapter supports the versioned Luma.AI SQLite store for a single application host. Enable it with
  `services.AddLumaAIAdapter(configuration)` and set `LumaAI:Memory:DatabasePath` to a durable,
  writable location. The path is mandatory; no default production location is assumed.
- For a multi-host deployment, do not share a local SQLite file across hosts. A coordinated store
  and synchronization design must be implemented and tested before horizontal scaling.
- Device trust and encryption-at-rest are not claimed by this adapter.
