// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Globalization;
using System.Security.Claims;

using Luma.AI.Core.Contracts;
using LumaCore.Data;
using LumaCore.Definitions;

using Microsoft.EntityFrameworkCore;

namespace LumaCore.Api.Features.Universe;

/// <summary>
/// Enforces global Observatório Vivo read access using the authenticated HTTP
/// principal and the persisted, dedicated Multiverse observer role assignment.
/// Family membership and caller-supplied role claims are never authorization proof.
/// </summary>
sealed class PersistedObservatoryReadAccessPolicy : ILumaObservatoryReadAccessPolicy
{
    private readonly IHttpContextAccessor mHttpContextAccessor;
    private readonly LumaCoreDbContext mDbContext;

    public PersistedObservatoryReadAccessPolicy(
        IHttpContextAccessor httpContextAccessor,
        LumaCoreDbContext dbContext)
    {
        mHttpContextAccessor = httpContextAccessor
            ?? throw new ArgumentNullException(nameof(httpContextAccessor));
        mDbContext = dbContext
            ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task EnsureReadAccessAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        HttpContext? httpContext = mHttpContextAccessor.HttpContext;
        ClaimsPrincipal? principal = httpContext?.User;

        if (principal?.Identity?.IsAuthenticated != true)
            throw new UnauthorizedAccessException("Observatory read access denied.");

        // The subject is issued by LumaCore after database-backed authentication.
        // Do not trust role claims: current authorization is re-read from persistence
        // so removal of the admin assignment takes effect on the next request.
        string? subject = principal.FindFirst("sub")?.Value;
        if (!long.TryParse(subject, NumberStyles.None, CultureInfo.InvariantCulture, out long userIdValue) ||
            userIdValue <= 0)
        {
            throw new UnauthorizedAccessException("Observatory read access denied.");
        }

        var userId = new LumaCore.Definitions.UserId(userIdValue);
        bool isGlobalAdministrator = await mDbContext.UserRoles
            .AsNoTracking()
            .AnyAsync(
                assignment =>
                    assignment.UserId == userId &&
                    assignment.Role != null &&
                    assignment.Role.Name == RoleDefinitions.MultiverseObserver.Name,
                cancellationToken)
            .ConfigureAwait(false);

        if (!isGlobalAdministrator)
            throw new UnauthorizedAccessException("Observatory read access denied.");
    }
}
