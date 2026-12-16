// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Security.Claims;
using System.Security.Cryptography;

using LumaCore.Core.Cryptography;
using LumaCore.Data;
using LumaCore.Data.Entities;
using LumaCore.Definitions;

using Microsoft.EntityFrameworkCore;

namespace LumaCore.Api.Features.UserManagement;

/// <summary>Host-owned authorization boundary for creating a family invitation.</summary>
/// <remarks>
/// Implementations must validate the authenticated caller and their current persisted
/// authority over the target family on every invocation. No permissive default is provided.
/// </remarks>
interface IFamilyAccountProvisioningAuthorizer
{
	Task<bool> CanInviteMemberAsync(
		ClaimsPrincipal caller,
		Guid familyPublicId,
		CancellationToken cancellationToken = default);
}

/// <summary>Input for creating a new, invited family member account.</summary>
sealed record CreateFamilyMemberAccountRequest(
	Guid FamilyPublicId,
	string Username,
	string DisplayName,
	string? Email);

/// <summary>Outcome of a controlled account provisioning operation.</summary>
enum AccountProvisioningStatus
{
	Created,
	InvalidInput,
	UnauthorizedOrFamilyUnavailable,
	Conflict
}

/// <summary>Non-secret result of a successful provisioning operation.</summary>
sealed record AccountProvisioningResult(
	AccountProvisioningStatus Status,
	Guid? ParticipantPublicId = null);

/// <summary>Creates a persisted account and an invitation-only family membership.</summary>
interface IFamilyAccountProvisioningService
{
	Task<AccountProvisioningResult> CreateInvitedMemberAsync(
		ClaimsPrincipal caller,
		CreateFamilyMemberAccountRequest request,
		CancellationToken cancellationToken = default);
}

/// <summary>
/// Creates a user, participant, and invited membership in one database transaction.
/// The host authorization service is mandatory; this class never grants access by itself.
/// </summary>
sealed class FamilyAccountProvisioningService : IFamilyAccountProvisioningService
{
	private readonly LumaCoreDbContext mDbContext;
	private readonly IFamilyAccountProvisioningAuthorizer mAuthorizer;
	private readonly IPasswordHasher mPasswordHasher;
	private readonly TimeProvider mTimeProvider;

	public FamilyAccountProvisioningService(
		LumaCoreDbContext dbContext,
		IFamilyAccountProvisioningAuthorizer authorizer,
		IPasswordHasher passwordHasher,
		TimeProvider timeProvider)
	{
		mDbContext = dbContext;
		mAuthorizer = authorizer;
		mPasswordHasher = passwordHasher;
		mTimeProvider = timeProvider;
	}

	public async Task<AccountProvisioningResult> CreateInvitedMemberAsync(
		ClaimsPrincipal caller,
		CreateFamilyMemberAccountRequest request,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(caller);
		ArgumentNullException.ThrowIfNull(request);

		if (caller.Identity?.IsAuthenticated != true)
			return new AccountProvisioningResult(AccountProvisioningStatus.UnauthorizedOrFamilyUnavailable);

		string username = request.Username?.Trim() ?? string.Empty;
		string displayName = request.DisplayName?.Trim() ?? string.Empty;
		string? email = string.IsNullOrWhiteSpace(request.Email)
			? null
			: request.Email.Trim().ToLowerInvariant();

		if (request.FamilyPublicId == Guid.Empty ||
			string.IsNullOrWhiteSpace(username) ||
			string.IsNullOrWhiteSpace(displayName) ||
			username.Length > EntityLimits.UsernameMaxLength ||
			displayName.Length > EntityLimits.ParticipantDisplayNameMaxLength ||
			(email is not null && email.Length > EntityLimits.EmailMaxLength))
		{
			return new AccountProvisioningResult(AccountProvisioningStatus.InvalidInput);
		}

		// Authorize before looking up the family to avoid exposing family existence.
		if (!await mAuthorizer.CanInviteMemberAsync(
				caller, request.FamilyPublicId, cancellationToken).ConfigureAwait(false))
		{
			return new AccountProvisioningResult(AccountProvisioningStatus.UnauthorizedOrFamilyUnavailable);
		}

		FamilyEntity? family = await mDbContext.Families
			.SingleOrDefaultAsync(
				candidate => candidate.PublicId == request.FamilyPublicId,
				cancellationToken)
			.ConfigureAwait(false);

		if (family is null)
			return new AccountProvisioningResult(AccountProvisioningStatus.UnauthorizedOrFamilyUnavailable);

		string normalizedUsername = username.ToUpperInvariant();
		bool usernameExists = await mDbContext.Users
			.AnyAsync(candidate => candidate.UsernameNormalized == normalizedUsername, cancellationToken)
			.ConfigureAwait(false);
		if (usernameExists)
			return new AccountProvisioningResult(AccountProvisioningStatus.Conflict);

		if (email is not null && await mDbContext.Users
				.AnyAsync(candidate => candidate.Email == email, cancellationToken)
				.ConfigureAwait(false))
		{
			return new AccountProvisioningResult(AccountProvisioningStatus.Conflict);
		}

		DateTime now = mTimeProvider.GetUtcNow().UtcDateTime;
		var participant = new ParticipantEntity
		{
			PublicId = Guid.NewGuid(),
			DisplayName = displayName,
			CreatedAtUtc = now
		};

		// The account is not usable until the separate invitation/setup flow establishes
		// a credential. Store only a hash of an unshared, random placeholder secret.
		byte[] secretBytes = RandomNumberGenerator.GetBytes(48);
		string placeholderSecret = Convert.ToBase64String(secretBytes);
		CryptographicOperations.ZeroMemory(secretBytes);
		string passwordHash;
		try
		{
			passwordHash = mPasswordHasher.Hash(placeholderSecret.AsSpan());
		}
		finally
		{
			placeholderSecret = string.Empty;
		}

		var user = new UserEntity
		{
			Participant = participant,
			Username = username,
			UsernameNormalized = normalizedUsername,
			PasswordHash = passwordHash,
			Email = email,
			CreatedAtUtc = now
		};

		var membership = new FamilyMembershipEntity
		{
			Family = family,
			User = user,
			Role = FamilyMembershipRole.Member,
			Status = FamilyMembershipStatus.Invited,
			InvitedAtUtc = now
		};

		await using var transaction = await mDbContext.Database
			.BeginTransactionAsync(cancellationToken)
			.ConfigureAwait(false);
		try
		{
			mDbContext.Participants.Add(participant);
			mDbContext.Users.Add(user);
			mDbContext.FamilyMemberships.Add(membership);
			await mDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
			await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

			return new AccountProvisioningResult(
				AccountProvisioningStatus.Created,
				participant.PublicId);
		}
		catch (DbUpdateException)
		{
			await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
			return new AccountProvisioningResult(AccountProvisioningStatus.Conflict);
		}
	}
}
