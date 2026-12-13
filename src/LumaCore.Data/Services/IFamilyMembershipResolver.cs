// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
namespace LumaCore.Data.Services;

/// <summary>Resolves active family membership from trusted account identity and a requested family.</summary>
public interface IFamilyMembershipResolver
{
    /// <summary>Returns a unique active membership or null when the family, account, or membership is unavailable.</summary>
    Task<FamilyMembershipContext?> ResolveActiveMembershipAsync(
        Guid accountPublicId,
        Guid familyPublicId,
        CancellationToken cancellationToken = default);
}
