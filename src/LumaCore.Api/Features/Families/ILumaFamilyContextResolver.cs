// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Security.Claims;

namespace LumaCore.Api.Features.Families;

/// <summary>
/// Resolves a request's selected family against persisted membership and validated JWT state.
/// The family ID is only a selector; it is never accepted as proof of membership.
/// </summary>
public interface ILumaFamilyContextResolver
{
    /// <summary>
    /// Resolves the authenticated subject to an active family membership.
    /// Returns null when the account, membership, session, or family is not valid.
    /// </summary>
    Task<LumaFamilyContext?> ResolveAsync(
        ClaimsPrincipal principal,
        Guid selectedFamilyId,
        string sessionId,
        DateTimeOffset expiresAtUtc,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Revalidates expiry, token revocation, and active membership before a protected operation.
    /// </summary>
    Task<bool> IsStillAuthorizedAsync(
        LumaFamilyContext context,
        CancellationToken cancellationToken = default);
}
