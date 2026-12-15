# GitHub Packages access for Luma.AI.Core

The adapter consumes the NuGet package published by `abelprojetoluma/Luma.Ai`. Configuring the feed is not enough: GitHub must authorize the consuming repository to read the package.

## Preferred setup: grant repository Actions access

1. Publish the intended version from `abelprojetoluma/Luma.Ai` using **Actions → Publish Luma.AI.Core package**.
2. Open the `Luma.AI.Core` package settings under the package owner's GitHub Packages.
3. Under **Manage Actions access**, add `abelprojetoluma/LumaCore` and grant **Read**.
4. In LumaCore Actions, run **LumaCore Luma.AI adapter validation** and verify the exact published version.

The workflow declares `packages: read`. The package owner must still grant the consuming repository access when package permissions are restricted.

## Alternative: dedicated read token

If repository Actions access cannot be granted, create a narrowly scoped classic personal access token with `read:packages` and access to the package's owning repository. Store it only as the LumaCore Actions secret `LUMA_AI_PACKAGES_TOKEN`. The adapter workflow prefers this secret and otherwise uses its repository-scoped `GITHUB_TOKEN`.

Never commit a token, place it in workflow text, or paste it into an issue or chat.

## Latest validation result

The latest adapter run successfully reached the GitHub Packages feed and enumerated the available package version, but restore failed because the adapter requests `2.0.0-preview.2` while the feed currently offers only `2.0.0-preview.1`. This is now a **publication/version blocker**, not the earlier HTTP 403 authorization failure.

Publish `Luma.AI.Core 2.0.0-preview.2` from the Luma.AI repository's publish workflow, then rerun adapter validation.

## Interpreting restore failures

- **403 Forbidden**: the selected credential is not authorized. Check package Actions access or token scope/repository access.
- **NU1102 / nearest version 2.0.0-preview.1**: feed access works, but the requested version has not been published.
- **Restore succeeds**: continue to Release build, adapter authorization tests, and the full LumaCore regression suite. A package probe alone is not runtime integration validation.

An example version in a README or project file is not evidence that the version exists in GitHub Packages.
