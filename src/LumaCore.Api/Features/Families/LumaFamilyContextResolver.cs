// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Globalization;
using System.Security.Claims;

using LumaCore.Api.Features.Auth;
using LumaCore.Data;

using Microsoft.EntityFrameworkCore;

namespace LumaCore.Api.Features.Families;

/// <summary>
/// Database-backed family identity resolver. It deliberately fails closed for bootstrap
/// identities that do not correspond to a persisted user and active family membership.
/// </summary>
sealed class LumaFamilyContextResolver : ILumaFamilyContextResolver
{
    private readonly LumaCoreDbContext mDbContext;
    private readonly ITokenRevocationService mTokenRevocation;
    private readonly TimeProvider mTimeProvider;

    public LumaFamilyContextResolver(
        LumaCoreDbContext dbContext,
        ITokenRevocationService tokenRevocation,
        TimeProvider timeProvider)
    {
        mDbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        mTokenRevocation = tokenRevocation ?? throw new ArgumentNullException(nameof(tokenRevocation));
        mTimeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<LumaFamilyContext?> ResolveAsync(
        ClaimsPrincipal principal,
        Guid selectedFamilyId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(principal);

        // This resolver is called after JWT bearer validation. Do not accept a principal
        // that merely contains attacker-supplied claims but is not authenticated.
        if (principal.Identity?.IsAuthenticated != true || selectedFamilyId == Guid.Empty)
            return null;

        string? subject = principal.FindFirst("sub")?.Value
            ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? principal.Identity.Name;
        string? sessionId = principal.FindFirst("jti")?.Value;
        string? expiryClaim = principal.FindFirst("exp")?.Value;

        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(sessionId) ||
            !long.TryParse(expiryClaim, NumberStyles.None, CultureInfo.InvariantCulture, out long expirySeconds))
            return null;

        DateTimeOffset expiresAtUtc;
        try
        {
            expiresAtUtc = DateTimeOffset.FromUnixTimeSeconds(expirySeconds);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }

        if (expiresAtUtc <= mTimeProvider.GetUtcNow())
            return null;

        if (await mTokenRevocation.IsRevokedAsync(sessionId, cancellationToken).ConfigureAwait(false))
            return null;

        string normalizedUsername = subject.Trim().ToUpperInvariant();
        Guid participantId = await mDbContext.FamilyMemberships
            .AsNoTracking()
            .Where(m => m.FamilyId == selectedFamilyId &&
                        m.IsActive &&
                        m.User != null &&
                        m.User.UsernameNormalized == normalizedUsername &&
                        m.User.Participant != null)
            .Select(m => m.User!.Participant!.PublicId)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (participantId == Guid.Empty)
            return null;

        return new LumaFamilyContext(selectedFamilyId, participantId, sessionId, expiresAtUtc);
    }

    public async Task<bool> IsStillAuthorizedAsync(
        LumaFamilyContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!Guid.TryParseExact(context.FamilyId, "N", out Guid familyId) ||
            !Guid.TryParseExact(context.PrincipalId, "N", out Guid participantId) ||
            string.IsNullOrWhiteSpace(context.SessionId) ||
            context.ExpiresAtUtc <= mTimeProvider.GetUtcNow())
            return false;

        if (await mTokenRevocation.IsRevokedAsync(context.SessionId, cancellationToken).ConfigureAwait(false))
            return false;

        return await mDbContext.FamilyMemberships
            .AsNoTracking()
            .AnyAsync(m => m.FamilyId == familyId &&
                           m.IsActive &&
                           m.User != null &&
                           m.User.Participant != null &&
                           m.User.Participant.PublicId == participantId,
                cancellationToken)
            .ConfigureAwait(false);
    }
}
