// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using LumaCore.Core.Cryptography;
using LumaCore.Data;
using LumaCore.Data.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LumaCore.Api.Features.UserManagement;

/// <summary>Configuration for invitation token lifetime.</summary>
sealed class FamilyInvitationOptions
{
	public const string SectionName = "FamilyInvitations";

	/// <summary>Maximum lifetime of a newly issued invitation.</summary>
	public TimeSpan Lifetime { get; set; } = TimeSpan.FromHours(24);

	public bool IsValid() => Lifetime > TimeSpan.Zero && Lifetime <= TimeSpan.FromDays(7);
}

enum FamilyInvitationIssueStatus
{
	Issued,
	InvalidInput,
	UnauthorizedOrUnavailable
}

sealed record FamilyInvitationIssueResult(
	FamilyInvitationIssueStatus Status,
	string? Token = null,
	DateTime? ExpiresAtUtc = null);

enum FamilyInvitationRevokeStatus
{
	Revoked,
	UnauthorizedOrUnavailable
}

sealed record FamilyInvitationRevokeResult(FamilyInvitationRevokeStatus Status);

enum FamilyInvitationAcceptanceStatus
{
	Accepted,
	InvalidOrExpired
}

sealed record FamilyInvitationAcceptanceResult(FamilyInvitationAcceptanceStatus Status);

/// <summary>
/// Issues, revokes-by-resend, and consumes one-time family invitations.
/// Raw tokens are returned only to the trusted host caller and are never persisted.
/// </summary>
sealed class FamilyInvitationService
{
	private const int TokenByteLength = 32;
	private const int MaximumPasswordLength = 1024;

	private readonly LumaCoreDbContext mDbContext;
	private readonly IFamilyAccountProvisioningAuthorizer mAuthorizer;
	private readonly IPasswordHasher mPasswordHasher;
	private readonly TimeProvider mTimeProvider;
	private readonly TimeSpan mLifetime;

	public FamilyInvitationService(
		LumaCoreDbContext dbContext,
		IFamilyAccountProvisioningAuthorizer authorizer,
		IPasswordHasher passwordHasher,
		TimeProvider timeProvider,
		IOptions<FamilyInvitationOptions> options)
	{
		mDbContext = dbContext;
		mAuthorizer = authorizer;
		mPasswordHasher = passwordHasher;
		mTimeProvider = timeProvider;
		ArgumentNullException.ThrowIfNull(options);
		if (!options.Value.IsValid())
			throw new ArgumentException("Family invitation lifetime must be positive and no greater than seven days.", nameof(options));
		mLifetime = options.Value.Lifetime;
	}

	/// <summary>
	/// Creates or replaces the outstanding invitation for an invited account.
	/// The host must deliver the returned token through a trusted channel and must never log it.
	/// </summary>
	public async Task<FamilyInvitationIssueResult> IssueAsync(
		ClaimsPrincipal caller,
		Guid familyPublicId,
		string username,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(caller);
		if (caller.Identity?.IsAuthenticated != true ||
			familyPublicId == Guid.Empty ||
			string.IsNullOrWhiteSpace(username))
			return new FamilyInvitationIssueResult(FamilyInvitationIssueStatus.InvalidInput);

		string issuerSubject = caller.FindFirst("sub")?.Value
			?? caller.FindFirst(ClaimTypes.NameIdentifier)?.Value
			?? string.Empty;
		if (!long.TryParse(
				issuerSubject,
				global::System.Globalization.NumberStyles.None,
				global::System.Globalization.CultureInfo.InvariantCulture,
				out long issuerUserId) ||
			issuerUserId <= 0)
			return new FamilyInvitationIssueResult(FamilyInvitationIssueStatus.UnauthorizedOrUnavailable);

		// Persist one canonical representation of the immutable database identity for audit.
		issuerSubject = issuerUserId.ToString(global::System.Globalization.CultureInfo.InvariantCulture);

		await using var transaction = await mDbContext.Database
			.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
			.ConfigureAwait(false);

		if (!await mAuthorizer.CanInviteMemberAsync(caller, familyPublicId, cancellationToken)
			.ConfigureAwait(false))
			return new FamilyInvitationIssueResult(FamilyInvitationIssueStatus.UnauthorizedOrUnavailable);

		string normalizedUsername = username.Trim().ToUpperInvariant();
		FamilyMembershipEntity? membership = await mDbContext.FamilyMemberships
			.Include(candidate => candidate.Family)
			.Include(candidate => candidate.User)
			.SingleOrDefaultAsync(
				candidate => candidate.Family!.PublicId == familyPublicId &&
					candidate.User!.UsernameNormalized == normalizedUsername &&
					candidate.Status == FamilyMembershipStatus.Invited,
				cancellationToken)
			.ConfigureAwait(false);

		if (membership?.User is null || membership.Family is null)
			return new FamilyInvitationIssueResult(FamilyInvitationIssueStatus.UnauthorizedOrUnavailable);

		DateTime now = mTimeProvider.GetUtcNow().UtcDateTime;
		DateTime expiresAt = now.Add(mLifetime);

		// Resend invalidates every earlier live invitation for this exact family membership.
		await mDbContext.FamilyInvitations
			.Where(invitation => invitation.FamilyId == membership.FamilyId &&
				invitation.UserId == membership.UserId &&
				invitation.ConsumedAtUtc == null &&
				invitation.RevokedAtUtc == null)
			.ExecuteUpdateAsync(
				updates => updates.SetProperty(invitation => invitation.RevokedAtUtc, now),
				cancellationToken)
			.ConfigureAwait(false);

		byte[] tokenBytes = RandomNumberGenerator.GetBytes(TokenByteLength);
		string token = EncodeToken(tokenBytes);
		string digest = ComputeDigest(tokenBytes);
		CryptographicOperations.ZeroMemory(tokenBytes);

		mDbContext.FamilyInvitations.Add(new FamilyInvitationEntity
		{
			FamilyId = membership.FamilyId,
			UserId = membership.UserId,
			IssuedBySubject = issuerSubject,
			TokenDigest = digest,
			CreatedAtUtc = now,
			ExpiresAtUtc = expiresAt
		});

		await mDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

		return new FamilyInvitationIssueResult(FamilyInvitationIssueStatus.Issued, token, expiresAt);
	}

	/// <summary>
	/// Revokes every outstanding invitation for an invited account after revalidating host authority.
	/// </summary>
	public async Task<FamilyInvitationRevokeResult> RevokeAsync(
		ClaimsPrincipal caller,
		Guid familyPublicId,
		string username,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(caller);
		if (caller.Identity?.IsAuthenticated != true ||
			familyPublicId == Guid.Empty ||
			string.IsNullOrWhiteSpace(username))
			return new FamilyInvitationRevokeResult(FamilyInvitationRevokeStatus.UnauthorizedOrUnavailable);

		await using var transaction = await mDbContext.Database
			.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
			.ConfigureAwait(false);

		if (!await mAuthorizer.CanInviteMemberAsync(caller, familyPublicId, cancellationToken)
			.ConfigureAwait(false))
			return new FamilyInvitationRevokeResult(FamilyInvitationRevokeStatus.UnauthorizedOrUnavailable);

		string normalizedUsername = username.Trim().ToUpperInvariant();
		FamilyMembershipEntity? membership = await mDbContext.FamilyMemberships
			.Include(candidate => candidate.Family)
			.Include(candidate => candidate.User)
			.SingleOrDefaultAsync(
				candidate => candidate.Family!.PublicId == familyPublicId &&
					candidate.User!.UsernameNormalized == normalizedUsername &&
					candidate.Status == FamilyMembershipStatus.Invited,
				cancellationToken)
			.ConfigureAwait(false);

		if (membership is null)
			return new FamilyInvitationRevokeResult(FamilyInvitationRevokeStatus.UnauthorizedOrUnavailable);

		DateTime now = mTimeProvider.GetUtcNow().UtcDateTime;
		int revoked = await mDbContext.FamilyInvitations
			.Where(invitation => invitation.FamilyId == membership.FamilyId &&
				invitation.UserId == membership.UserId &&
				invitation.ConsumedAtUtc == null &&
				invitation.RevokedAtUtc == null)
			.ExecuteUpdateAsync(
				updates => updates.SetProperty(invitation => invitation.RevokedAtUtc, now),
				cancellationToken)
			.ConfigureAwait(false);

		if (revoked == 0)
			return new FamilyInvitationRevokeResult(FamilyInvitationRevokeStatus.UnauthorizedOrUnavailable);

		await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
		return new FamilyInvitationRevokeResult(FamilyInvitationRevokeStatus.Revoked);
	}

	/// <summary>
	/// Consumes an invitation and establishes the account password atomically.
	/// Unknown, expired, revoked, consumed, or no-longer-invited tokens share one generic result.
	/// </summary>
	public async Task<FamilyInvitationAcceptanceResult> AcceptAsync(
		string token,
		string newPassword,
		CancellationToken cancellationToken = default)
	{
		if (!TryDecodeToken(token, out byte[] tokenBytes) ||
			string.IsNullOrWhiteSpace(newPassword) ||
			newPassword.Length > MaximumPasswordLength)
			return InvalidAcceptance();

		string digest = ComputeDigest(tokenBytes);
		CryptographicOperations.ZeroMemory(tokenBytes);

		DateTime now = mTimeProvider.GetUtcNow().UtcDateTime;
		await using var transaction = await mDbContext.Database
			.BeginTransactionAsync(cancellationToken)
			.ConfigureAwait(false);

		FamilyInvitationEntity? invitation = await mDbContext.FamilyInvitations
			.AsNoTracking()
			.SingleOrDefaultAsync(candidate => candidate.TokenDigest == digest, cancellationToken)
			.ConfigureAwait(false);

		if (invitation is null ||
			invitation.ConsumedAtUtc is not null ||
			invitation.RevokedAtUtc is not null ||
			invitation.ExpiresAtUtc <= now)
			return InvalidAcceptance();

		string passwordHash;
		try
		{
			passwordHash = mPasswordHasher.Hash(newPassword.AsSpan());
		}
		catch (ArgumentException)
		{
			return InvalidAcceptance();
		}

		// Conditional update is the single-use gate. Concurrent requests can consume at most once.
		int consumed = await mDbContext.FamilyInvitations
			.Where(candidate => candidate.Id == invitation.Id &&
				candidate.ConsumedAtUtc == null &&
				candidate.RevokedAtUtc == null &&
				candidate.ExpiresAtUtc > now)
			.ExecuteUpdateAsync(
				updates => updates.SetProperty(candidate => candidate.ConsumedAtUtc, now),
				cancellationToken)
			.ConfigureAwait(false);

		if (consumed != 1)
			return InvalidAcceptance();

		int activated = await mDbContext.FamilyMemberships
			.Where(candidate => candidate.FamilyId == invitation.FamilyId &&
				candidate.UserId == invitation.UserId &&
				candidate.Status == FamilyMembershipStatus.Invited)
			.ExecuteUpdateAsync(
				updates => updates
					.SetProperty(candidate => candidate.Status, FamilyMembershipStatus.Active)
					.SetProperty(candidate => candidate.JoinedAtUtc, now)
					.SetProperty(candidate => candidate.EndedAtUtc, (DateTime?)null),
				cancellationToken)
			.ConfigureAwait(false);

		if (activated != 1)
			return InvalidAcceptance();

		int credentialUpdated = await mDbContext.Users
			.Where(candidate => candidate.Id == invitation.UserId)
			.ExecuteUpdateAsync(
				updates => updates.SetProperty(candidate => candidate.PasswordHash, passwordHash),
				cancellationToken)
			.ConfigureAwait(false);

		if (credentialUpdated != 1)
			return InvalidAcceptance();

		// Retire any other outstanding token for the same membership.
		await mDbContext.FamilyInvitations
			.Where(candidate => candidate.FamilyId == invitation.FamilyId &&
				candidate.UserId == invitation.UserId &&
				candidate.Id != invitation.Id &&
				candidate.ConsumedAtUtc == null &&
				candidate.RevokedAtUtc == null)
			.ExecuteUpdateAsync(
				updates => updates.SetProperty(candidate => candidate.RevokedAtUtc, now),
				cancellationToken)
			.ConfigureAwait(false);

		await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
		return new FamilyInvitationAcceptanceResult(FamilyInvitationAcceptanceStatus.Accepted);
	}

	private static FamilyInvitationAcceptanceResult InvalidAcceptance() =>
		new(FamilyInvitationAcceptanceStatus.InvalidOrExpired);

	private static string EncodeToken(ReadOnlySpan<byte> bytes) =>
		Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

	private static bool TryDecodeToken(string? token, out byte[] bytes)
	{
		bytes = [];
		if (token is null || token.Length != 43)
			return false;

		try
		{
			string base64 = token.Replace('-', '+').Replace('_', '/') + "=";
			byte[] decoded = Convert.FromBase64String(base64);
			if (decoded.Length != TokenByteLength ||
				!string.Equals(EncodeToken(decoded), token, StringComparison.Ordinal))
			{
				CryptographicOperations.ZeroMemory(decoded);
				return false;
			}

			bytes = decoded;
			return true;
		}
		catch (FormatException)
		{
			return false;
		}
	}

	private static string ComputeDigest(ReadOnlySpan<byte> tokenBytes)
	{
		byte[] digest = SHA256.HashData(tokenBytes);
		try
		{
			return Convert.ToHexString(digest);
		}
		finally
		{
			CryptographicOperations.ZeroMemory(digest);
		}
	}
}
