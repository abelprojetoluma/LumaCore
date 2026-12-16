// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

namespace LumaCore.Api.Features.Families;

/// <summary>
/// Immutable family-scoped identity resolved by the trusted API host.
/// The constructor is internal so callers cannot manufacture a validated context.
/// </summary>
public sealed class LumaFamilyContext
{
    internal LumaFamilyContext(
        Guid familyId,
        Guid participantId,
        string sessionId,
        DateTimeOffset expiresAtUtc)
    {
        FamilyId = familyId.ToString("N");
        PrincipalId = participantId.ToString("N");
        SessionId = sessionId;
        ExpiresAtUtc = expiresAtUtc;
    }

    /// <summary>Canonical public family identifier.</summary>
    public string FamilyId { get; }

    /// <summary>Canonical public participant identifier, not a username.</summary>
    public string PrincipalId { get; }

    /// <summary>Validated JWT identifier used as the session handle.</summary>
    public string SessionId { get; }

    /// <summary>Expiry of the validated JWT.</summary>
    public DateTimeOffset ExpiresAtUtc { get; }
}
