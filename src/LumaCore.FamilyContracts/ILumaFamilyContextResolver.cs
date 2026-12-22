// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Security.Claims;

namespace LumaCore.FamilyContracts;

/// <summary>Resolves authenticated requests to server-authorized family context.</summary>
public interface ILumaFamilyContextResolver
{
    Task<LumaFamilyContext?> ResolveAsync(
        ClaimsPrincipal principal,
        Guid selectedFamilyPublicId,
        CancellationToken cancellationToken = default);

    Task<bool> IsStillAuthorizedAsync(
        LumaFamilyContext context,
        CancellationToken cancellationToken = default);
}
