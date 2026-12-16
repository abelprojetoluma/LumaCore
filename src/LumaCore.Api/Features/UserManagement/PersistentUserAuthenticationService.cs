// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Globalization;

using LumaCore.Core.Cryptography;
using LumaCore.Data;
using LumaCore.Data.Entities;

using Microsoft.EntityFrameworkCore;

namespace LumaCore.Api.Features.UserManagement;

/// <summary>
/// Validates credentials against persisted user accounts and returns database-backed identity.
/// </summary>
sealed class PersistentUserAuthenticationService : IUserAuthenticationService
{
	private readonly LumaCoreDbContext mDbContext;
	private readonly IPasswordHasher mPasswordHasher;
	private readonly TimeProvider mTimeProvider;

	public PersistentUserAuthenticationService(
		LumaCoreDbContext dbContext,
		IPasswordHasher passwordHasher,
		TimeProvider timeProvider)
	{
		mDbContext = dbContext;
		mPasswordHasher = passwordHasher;
		mTimeProvider = timeProvider;
	}

	public async Task<AuthenticatedUser?> AuthenticateAsync(
		string username,
		string password,
		CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(username);
		ArgumentException.ThrowIfNullOrWhiteSpace(password);

		string normalizedUsername = username.Trim().ToUpperInvariant();
		UserEntity? user = await mDbContext.Users
			.AsTracking()
			.Include(candidate => candidate.UserRoles)
			.ThenInclude(assignment => assignment.Role)
			.SingleOrDefaultAsync(
				candidate => candidate.UsernameNormalized == normalizedUsername,
				cancellationToken)
			.ConfigureAwait(false);

		if (user is null || string.IsNullOrWhiteSpace(user.PasswordHash))
			return null;

		bool verified;
		bool needsRehash;
		try
		{
			verified = mPasswordHasher.Verify(password.AsSpan(), user.PasswordHash.AsSpan(), out needsRehash);
		}
		catch (FormatException)
		{
			// Corrupt or legacy plaintext credential data must never be treated as a valid password.
			return null;
		}
		catch (NotSupportedException)
		{
			// Unknown hash algorithms fail closed. Account recovery must replace the stored hash.
			return null;
		}

		if (!verified)
			return null;

		DateTime now = mTimeProvider.GetUtcNow().UtcDateTime;
		user.LastLoginAtUtc = now;
		if (needsRehash)
			user.PasswordHash = mPasswordHasher.Hash(password.AsSpan());

		await mDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

		string[] roles = user.UserRoles
			.Where(assignment => assignment.Role is not null)
			.Select(assignment => assignment.Role!.Name)
			.Distinct(StringComparer.Ordinal)
			.Order(StringComparer.Ordinal)
			.ToArray();

		return new AuthenticatedUser(
			user.Id.Value.ToString(CultureInfo.InvariantCulture),
			user.Username,
			roles);
	}
}
