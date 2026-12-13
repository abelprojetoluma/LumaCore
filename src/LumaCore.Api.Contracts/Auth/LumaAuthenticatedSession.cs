// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
namespace LumaCore.Api.Contracts.Auth;

/// <summary>Immutable metadata extracted from the current validated access token.</summary>
/// <param name="Subject">Stable opaque account public identifier from the validated JWT subject.</param>
/// <param name="TokenId">Unique JWT identifier (jti), checked against token revocation storage.</param>
/// <param name="ExpiresAtUtc">Natural token expiration in UTC.</param>
/// <param name="Roles">Roles from the validated principal; not a family membership grant.</param>
public sealed record LumaAuthenticatedSession(
    string Subject,
    string TokenId,
    DateTimeOffset ExpiresAtUtc,
    IReadOnlyList<string> Roles);
