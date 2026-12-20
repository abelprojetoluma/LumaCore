// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

namespace LumaCore.FamilyContracts;

/// <summary>Immutable family-scoped identity issued only by the trusted resolver.</summary>
public sealed class LumaFamilyContext
{
    internal LumaFamilyContext(
        Guid familyPublicId,
        Guid participantPublicId,
        long userId,
        string tokenId,
        DateTimeOffset expiresAtUtc)
    {
        FamilyId = familyPublicId;
        ParticipantId = participantPublicId;
        UserId = userId;
        TokenId = tokenId;
        ExpiresAtUtc = expiresAtUtc;
    }

    public Guid FamilyId { get; }
    public Guid ParticipantId { get; }
    internal long UserId { get; }
    public string TokenId { get; }
    public DateTimeOffset ExpiresAtUtc { get; }
}
