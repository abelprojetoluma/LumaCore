// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Globalization;
using System.Security.Claims;

using LumaCore.Api.Features.Auth;
using LumaCore.Data;
using LumaCore.Data.Entities;
using LumaCore.Definitions;

using Microsoft.EntityFrameworkCore;

namespace LumaCore.Api.Features.Families;

/// <summary>
/// Resolves family identity exclusively from the immutable JWT subject and persisted membership.
/// Display names, usernames, and client-provided participant identifiers are never authorization keys.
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
        Guid selectedFamilyPublicId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(principal);

        if (principal.Identity?.IsAuthenticated != true || selectedFamilyPublicId == Guid.Empty)
            return null;

        // MapInboundClaims is disabled for the Bearer handler; therefore this is the literal,
        // signature-validated JWT "sub" claim. Never substitute username or Identity.Name.
        string? subject = principal.FindFirst("sub")?.Value;
        string? sessionId = principal.FindFirst("jti")?.Value;
        string? expiryClaim = principal.FindFirst("exp")?.Value;

        if (!TryParseUserId(subject, out UserId userId) ||
            string.IsNullOrWhiteSpace(sessionId) ||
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

        var membership = await mDbContext.FamilyMemberships
            .AsNoTracking()
            .Where(candidate =>
                candidate.Family != null &&
                candidate.Family.PublicId == selectedFamilyPublicId &&
                candidate.UserId == userId &&
                candidate.Status == FamilyMembershipStatus.Active &&
                candidate.User != null &&
                candidate.User.Participant != null)
            .Select(candidate => new
            {
                ParticipantPublicId = candidate.User!.Participant!.PublicId,
                candidate.Role
            })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (membership is null || membership.ParticipantPublicId == Guid.Empty)
            return null;

        return new LumaFamilyContext(
            selectedFamilyPublicId,
            userId.Value.ToString(CultureInfo.InvariantCulture),
            membership.ParticipantPublicId,
            membership.Role,
            sessionId,
            expiresAtUtc);
    }

    public async Task<bool> IsStillAuthorizedAsync(
        LumaFamilyContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.FamilyPublicId == Guid.Empty ||
            !TryParseUserId(context.UserId, out UserId userId) ||
            context.ParticipantPublicId == Guid.Empty ||
            string.IsNullOrWhiteSpace(context.SessionId) ||
            context.ExpiresAtUtc <= mTimeProvider.GetUtcNow())
            return false;

        if (await mTokenRevocation.IsRevokedAsync(context.SessionId, cancellationToken).ConfigureAwait(false))
            return false;

        return await mDbContext.FamilyMemberships
            .AsNoTracking()
            .AnyAsync(candidate =>
                candidate.Family != null &&
                candidate.Family.PublicId == context.FamilyPublicId &&
                candidate.UserId == userId &&
                candidate.Status == FamilyMembershipStatus.Active &&
                candidate.Role == context.Role &&
                candidate.User != null &&
                candidate.User.Participant != null &&
                candidate.User.Participant.PublicId == context.ParticipantPublicId,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static bool TryParseUserId(string? subject, out UserId userId)
    {
        userId = default;
        if (!long.TryParse(subject, NumberStyles.None, CultureInfo.InvariantCulture, out long value) || value <= 0)
            return false;

        userId = new UserId(value);
        return true;
    }
}
