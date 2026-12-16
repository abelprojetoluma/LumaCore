// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Data.Entities;

namespace LumaCore.Api.Features.Families;

/// <summary>
/// Immutable family-scoped identity resolved by the trusted API host.
/// It contains the persisted account subject and the participant linked to that account.
/// </summary>
public sealed class LumaFamilyContext
{
    internal LumaFamilyContext(
        Guid familyPublicId,
        string userId,
        Guid participantPublicId,
        FamilyMembershipRole role,
        string sessionId,
        DateTimeOffset expiresAtUtc)
    {
        FamilyPublicId = familyPublicId;
        UserId = userId;
        ParticipantPublicId = participantPublicId;
        Role = role;
        SessionId = sessionId;
        ExpiresAtUtc = expiresAtUtc;
    }

    /// <summary>Canonical public family selector resolved by the host.</summary>
    public Guid FamilyPublicId { get; }

    /// <summary>Immutable persisted account identifier from the validated JWT subject.</summary>
    public string UserId { get; }

    /// <summary>Public participant identifier loaded through the persisted account relationship.</summary>
    public Guid ParticipantPublicId { get; }

    /// <summary>Persisted role within this family at resolution time.</summary>
    public FamilyMembershipRole Role { get; }

    /// <summary>Validated JWT identifier used as the session handle.</summary>
    public string SessionId { get; }

    /// <summary>Expiry of the validated JWT.</summary>
    public DateTimeOffset ExpiresAtUtc { get; }
}
