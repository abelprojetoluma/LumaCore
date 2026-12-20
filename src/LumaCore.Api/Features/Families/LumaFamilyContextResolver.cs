// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Globalization;
using System.Security.Claims;

using LumaCore.Api.Features.Auth;
using LumaCore.FamilyContracts;
using LumaCore.Data;
using LumaCore.Data.Entities;

using Microsoft.EntityFrameworkCore;

namespace LumaCore.Api.Features.Families;

/// <summary>
/// Resolves JWT subject identifiers to persisted users and active family memberships.
/// Usernames and caller-supplied family identifiers are never treated as authorization proof.
/// </summary>
sealed class LumaFamilyContextResolver : LumaCore.FamilyContracts.ILumaFamilyContextResolver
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

	public async Task<LumaCore.FamilyContracts.LumaFamilyContext?> ResolveAsync(
		ClaimsPrincipal principal,
		Guid selectedFamilyPublicId,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(principal);
		if (principal.Identity?.IsAuthenticated != true || selectedFamilyPublicId == Guid.Empty)
			return null;

		string? subject = principal.FindFirst("sub")?.Value;
		string? tokenId = principal.FindFirst("jti")?.Value;
		string? expiryValue = principal.FindFirst("exp")?.Value;

		if (!long.TryParse(subject, NumberStyles.None, CultureInfo.InvariantCulture, out long userIdValue) ||
		    userIdValue <= 0 ||
		    string.IsNullOrWhiteSpace(tokenId) ||
		    !long.TryParse(expiryValue, NumberStyles.None, CultureInfo.InvariantCulture, out long expirySeconds))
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

		if (expiresAtUtc <= mTimeProvider.GetUtcNow() ||
		    await mTokenRevocation.IsRevokedAsync(tokenId, cancellationToken).ConfigureAwait(false))
			return null;

		UserId userId = new(userIdValue);
		Guid participantPublicId = await mDbContext.FamilyMemberships
			.AsNoTracking()
			.Where(membership =>
				membership.Family != null &&
				membership.Family.PublicId == selectedFamilyPublicId &&
				membership.UserId == userId &&
				membership.Status == FamilyMembershipStatus.Active &&
				membership.User != null &&
				membership.User.Participant != null)
			.Select(membership => membership.User!.Participant!.PublicId)
			.SingleOrDefaultAsync(cancellationToken)
			.ConfigureAwait(false);

		if (participantPublicId == Guid.Empty)
			return null;

		return new LumaCore.FamilyContracts.LumaFamilyContext(selectedFamilyPublicId, participantPublicId, userIdValue, tokenId, expiresAtUtc);
	}

	public async Task<bool> IsStillAuthorizedAsync(
		LumaCore.FamilyContracts.LumaFamilyContext context,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(context);
		if (context.FamilyId == Guid.Empty ||
		    context.ParticipantId == Guid.Empty ||
		    context.UserId <= 0 ||
		    string.IsNullOrWhiteSpace(context.TokenId) ||
		    context.ExpiresAtUtc <= mTimeProvider.GetUtcNow())
			return false;

		if (await mTokenRevocation.IsRevokedAsync(context.TokenId, cancellationToken).ConfigureAwait(false))
			return false;

		UserId contextUserId = new(context.UserId);
		return await mDbContext.FamilyMemberships
			.AsNoTracking()
			.AnyAsync(membership =>
				membership.Family != null &&
				membership.Family.PublicId == context.FamilyId &&
				membership.Status == FamilyMembershipStatus.Active &&
				membership.UserId == contextUserId &&
				membership.User != null &&
				membership.User.Participant != null &&
				membership.User.Participant.PublicId == context.ParticipantId,
				cancellationToken)
			.ConfigureAwait(false);
	}
}
