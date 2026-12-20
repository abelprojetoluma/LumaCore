// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Globalization;
using System.Security.Claims;

using LumaCore.Data;
using LumaCore.Data.Entities;

using Microsoft.EntityFrameworkCore;

namespace LumaCore.Api.Features.UserManagement;

/// <summary>
/// Authorizes family invitations from the caller's persisted, active family membership.
/// JWT role claims and client-supplied family identifiers are never treated as authority.
/// </summary>
sealed class PersistedFamilyAccountProvisioningAuthorizer : IFamilyAccountProvisioningAuthorizer
{
	private readonly LumaCoreDbContext mDbContext;

	public PersistedFamilyAccountProvisioningAuthorizer(LumaCoreDbContext dbContext)
	{
		mDbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
	}

	public async Task<bool> CanInviteMemberAsync(
		ClaimsPrincipal caller,
		Guid familyPublicId,
		CancellationToken cancellationToken = default)
	{
		if (caller?.Identity?.IsAuthenticated != true || familyPublicId == Guid.Empty)
			return false;

		// Authentication issues the immutable database UserId as the JWT subject.
		// NameIdentifier is accepted only as the standard mapped equivalent.
		string? subject = caller.FindFirst("sub")?.Value
			?? caller.FindFirst(ClaimTypes.NameIdentifier)?.Value;

		if (!long.TryParse(subject, NumberStyles.None, CultureInfo.InvariantCulture, out long rawUserId) ||
			rawUserId <= 0)
			return false;

		var userId = new UserId(rawUserId);

		return await mDbContext.FamilyMemberships
			.AsNoTracking()
			.AnyAsync(
				membership =>
					membership.UserId == userId &&
					membership.Family != null &&
					membership.Family.PublicId == familyPublicId &&
					membership.Status == FamilyMembershipStatus.Active &&
					(membership.Role == FamilyMembershipRole.Owner ||
						membership.Role == FamilyMembershipRole.Adult),
				cancellationToken)
			.ConfigureAwait(false);
	}
}
