// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/abelprojetoluma/LumaCore

namespace LumaCore.Api.Features.Auth;

/// <summary>
/// Provides the current request's authenticated LumaCore session after JWT validation
/// and a fresh token-revocation check.
/// </summary>
/// <remarks>
/// This contract exposes only validated server-side identity metadata. It does not
/// establish family membership or grant application permissions.
/// </remarks>
public interface ILumaAuthenticatedSessionAccessor
{
    /// <summary>
    /// Gets the authenticated session for the current HTTP request, or null when the
    /// request has no valid authenticated session.
    /// </summary>
    ValueTask<LumaAuthenticatedSession?> GetCurrentAsync(
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Immutable metadata extracted from the current, validated access token.
/// The subject must not be treated as a family/member ID unless the identity provider
/// explicitly guarantees that it is a stable, immutable account identifier.
/// </summary>
/// <param name="Subject">Subject claim from the validated JWT. It is not guaranteed to be a durable account identifier.</param>
/// <param name="TokenId">Unique JWT identifier (jti).</param>
/// <param name="ExpiresAtUtc">Natural token expiration in UTC.</param>
/// <param name="Roles">Roles present in the validated principal.</param>
public sealed record LumaAuthenticatedSession(
    string Subject,
    string TokenId,
    DateTimeOffset ExpiresAtUtc,
    IReadOnlyList<string> Roles);
