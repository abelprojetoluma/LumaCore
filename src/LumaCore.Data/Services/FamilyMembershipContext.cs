// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
using LumaCore.Data.Entities;

namespace LumaCore.Data.Services;

/// <summary>Trusted, server-resolved family membership context. Never accept this object from a client.</summary>
public sealed record FamilyMembershipContext(
    long MembershipId,
    long InternalFamilyId,
    Guid FamilyPublicId,
    Guid AccountPublicId,
    FamilyRole Role);
