// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Security.Claims;

namespace LumaCore.Api.Features.Families;

/// <summary>Resolves and revalidates the server-authoritative family context for a validated JWT.</summary>
interface ILumaFamilyContextResolver
{
    Task<LumaFamilyContext?> ResolveAsync(
        ClaimsPrincipal principal,
        Guid selectedFamilyPublicId,
        CancellationToken cancellationToken = default);

    Task<bool> IsStillAuthorizedAsync(
        LumaFamilyContext context,
        CancellationToken cancellationToken = default);
}
