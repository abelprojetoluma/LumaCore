// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Globalization;
using System.Security.Claims;

using LumaCore.Api.Features.Auth;
using LumaCore.Data;
using LumaCore.Data.Entities;

using Microsoft.EntityFrameworkCore;

namespace LumaCore.Api.Features.UserManagement;

/// <summary>
/// Authorizes family account provisioning only for an authenticated, unrevoked user
/// with a persisted active Owner membership in the requested family.
/// </summary>
sealed class PersistedFamilyAccountProvisioningAuthorizer : IFamilyAccountProvisioningAuthorizer
{
	private readonly LumaCoreDbContext mDbContext;
	private readonly ITokenRevocationService mTokenRevocation;
	private readonly TimeProvider mTimeProvider;

	public PersistedFamilyAccountProvisioningAuthorizer(
		LumaCoreDbContext dbContext,
		ITokenRevocationService tokenRevocation,
		TimeProvider timeProvider)
	{
		mDbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
		mTokenRevocation = tokenRevocation ?? throw new ArgumentNullException(nameof(tokenRevocation));
		mTimeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
	}

	public async Task<bool> CanInviteMemberAsync(
		ClaimsPrincipal caller,
		Guid familyPublicId,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(caller);
		if (caller.Identity?.IsAuthenticated != true || familyPublicId == Guid.Empty)
			return false;

		string? subject = caller.FindFirst("sub")?.Value;
		string? tokenId = caller.FindFirst("jti")?.Value;
		string? expiryValue = caller.FindFirst("exp")?.Value;

		if (!long.TryParse(subject, NumberStyles.None, CultureInfo.InvariantCulture, out long userIdValue) ||
			userIdValue <= 0 ||
			string.IsNullOrWhiteSpace(tokenId) ||
			!long.TryParse(expiryValue, NumberStyles.None, CultureInfo.InvariantCulture, out long expirySeconds))
			return false;

		DateTimeOffset expiresAtUtc;
		try
		{
			expiresAtUtc = DateTimeOffset.FromUnixTimeSeconds(expirySeconds);
		}
		catch (ArgumentOutOfRangeException)
		{
			return false;
		}

		if (expiresAtUtc <= mTimeProvider.GetUtcNow() ||
			await mTokenRevocation.IsRevokedAsync(tokenId, cancellationToken).ConfigureAwait(false))
			return false;

		UserId userId = new(userIdValue);
		return await mDbContext.FamilyMemberships
			.AsNoTracking()
			.AnyAsync(membership =>
				membership.Family != null &&
				membership.Family.PublicId == familyPublicId &&
				membership.UserId == userId &&
				membership.Status == FamilyMembershipStatus.Active &&
				membership.Role == FamilyMembershipRole.Owner,
				cancellationToken)
			.ConfigureAwait(false);
	}
}
