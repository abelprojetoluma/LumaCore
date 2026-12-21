// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Globalization;
using System.Security.Claims;

using LumaCore.Api.Features.UserManagement;
using LumaCore.Data;
using LumaCore.Data.Entities;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using Xunit;

namespace LumaCore.Api.Tests.Features.UserManagement;

[Trait("Category", "UserManagement")]
public sealed class PersistedFamilyAccountProvisioningAuthorizerTests
{
	[Theory]
	[InlineData(FamilyMembershipRole.Owner, FamilyMembershipStatus.Active, true)]
	[InlineData(FamilyMembershipRole.Adult, FamilyMembershipStatus.Active, true)]
	[InlineData(FamilyMembershipRole.Member, FamilyMembershipStatus.Active, false)]
	[InlineData(FamilyMembershipRole.Owner, FamilyMembershipStatus.Invited, false)]
	[InlineData(FamilyMembershipRole.Owner, FamilyMembershipStatus.Suspended, false)]
	[InlineData(FamilyMembershipRole.Owner, FamilyMembershipStatus.Removed, false)]
	public async Task CanInviteMemberAsync_UsesPersistedRoleAndMembershipState(
		FamilyMembershipRole role,
		FamilyMembershipStatus status,
		bool expected)
	{
		await using var connection = new SqliteConnection("Data Source=:memory:");
		await connection.OpenAsync();
		var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
			.UseSqlite(connection)
			.Options;
		await using var db = new LumaCoreDbContext(options);
		await db.Database.EnsureCreatedAsync();

		var family = new FamilyEntity
		{
			PublicId = Guid.NewGuid(),
			Name = "Authorization test family",
			CreatedAtUtc = DateTime.UtcNow
		};
		var participant = new ParticipantEntity
		{
			PublicId = Guid.NewGuid(),
			DisplayName = "Authorized caller",
			CreatedAtUtc = DateTime.UtcNow
		};
		db.Families.Add(family);
		db.Participants.Add(participant);
		await db.SaveChangesAsync();

		var user = new UserEntity
		{
			Participant = participant,
			Username = "FamilyOwner",
			UsernameNormalized = "FAMILYOWNER",
			PasswordHash = "not-used-by-this-test",
			CreatedAtUtc = DateTime.UtcNow
		};
		db.Users.Add(user);
		await db.SaveChangesAsync();

		db.FamilyMemberships.Add(new FamilyMembershipEntity
		{
			Family = family,
			User = user,
			Role = role,
			Status = status
		});
		await db.SaveChangesAsync();

		var caller = new ClaimsPrincipal(new ClaimsIdentity(
			[new Claim("sub", user.Id.Value.ToString(CultureInfo.InvariantCulture))],
			"test"));
		var authorizer = new PersistedFamilyAccountProvisioningAuthorizer(db);

		bool allowed = await authorizer.CanInviteMemberAsync(caller, family.PublicId);

		Assert.Equal(expected, allowed);
	}

	[Fact]
	public async Task CanInviteMemberAsync_RejectsMalformedSubjectAnonymousAndCrossFamilyAccess()
	{
		await using var connection = new SqliteConnection("Data Source=:memory:");
		await connection.OpenAsync();
		var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
			.UseSqlite(connection)
			.Options;
		await using var db = new LumaCoreDbContext(options);
		await db.Database.EnsureCreatedAsync();

		var family = new FamilyEntity
		{
			PublicId = Guid.NewGuid(),
			Name = "Caller family",
			CreatedAtUtc = DateTime.UtcNow
		};
		var otherFamily = new FamilyEntity
		{
			PublicId = Guid.NewGuid(),
			Name = "Other family",
			CreatedAtUtc = DateTime.UtcNow
		};
		var participant = new ParticipantEntity
		{
			PublicId = Guid.NewGuid(),
			DisplayName = "Persisted owner",
			CreatedAtUtc = DateTime.UtcNow
		};
		db.Families.AddRange(family, otherFamily);
		db.Participants.Add(participant);
		await db.SaveChangesAsync();

		var user = new UserEntity
		{
			Participant = participant,
			Username = "PersistedOwner",
			UsernameNormalized = "PERSISTEDOWNER",
			PasswordHash = "not-used-by-this-test",
			CreatedAtUtc = DateTime.UtcNow
		};
		db.Users.Add(user);
		await db.SaveChangesAsync();
		db.FamilyMemberships.Add(new FamilyMembershipEntity
		{
			Family = family,
			User = user,
			Role = FamilyMembershipRole.Owner,
			Status = FamilyMembershipStatus.Active
		});
		await db.SaveChangesAsync();

		var authorizer = new PersistedFamilyAccountProvisioningAuthorizer(db);
		var validCaller = new ClaimsPrincipal(new ClaimsIdentity(
			[new Claim("sub", user.Id.Value.ToString(CultureInfo.InvariantCulture))], "test"));
		var malformed = new ClaimsPrincipal(new ClaimsIdentity(
			[new Claim("sub", "not-a-database-user-id")], "test"));
		var anonymous = new ClaimsPrincipal(new ClaimsIdentity());

		Assert.True(await authorizer.CanInviteMemberAsync(validCaller, family.PublicId));
		Assert.False(await authorizer.CanInviteMemberAsync(validCaller, otherFamily.PublicId));
		Assert.False(await authorizer.CanInviteMemberAsync(malformed, family.PublicId));
		Assert.False(await authorizer.CanInviteMemberAsync(anonymous, family.PublicId));
		Assert.False(await authorizer.CanInviteMemberAsync(validCaller, Guid.Empty));
	}

	[Fact]
	public async Task CanInviteMemberAsync_AcceptsPersistedUserIdAfterSignedJwtValidation()
	{
		await using var connection = new SqliteConnection("Data Source=:memory:");
		await connection.OpenAsync();
		var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
			.UseSqlite(connection)
			.Options;
		await using var db = new LumaCoreDbContext(options);
		await db.Database.EnsureCreatedAsync();

		var family = new FamilyEntity
		{
			PublicId = Guid.NewGuid(),
			Name = "JWT authorization family",
			CreatedAtUtc = DateTime.UtcNow
		};
		var participant = new ParticipantEntity
		{
			PublicId = Guid.NewGuid(),
			DisplayName = "JWT owner",
			CreatedAtUtc = DateTime.UtcNow
		};
		db.Families.Add(family);
		db.Participants.Add(participant);
		await db.SaveChangesAsync();

		var user = new UserEntity
		{
			Participant = participant,
			Username = "JwtOwner",
			UsernameNormalized = "JWTOWNER",
			PasswordHash = "not-used-by-this-test",
			CreatedAtUtc = DateTime.UtcNow
		};
		db.Users.Add(user);
		await db.SaveChangesAsync();
		db.FamilyMemberships.Add(new FamilyMembershipEntity
		{
			Family = family,
			User = user,
			Role = FamilyMembershipRole.Owner,
			Status = FamilyMembershipStatus.Active
		});
		await db.SaveChangesAsync();

		const string issuer = "LumaCore.Tests";
		const string audience = "LumaCore.Api.Tests";
		const string signingKey = "LumaCore-Integration-Test-Signing-Key-32!";
		var jwtOptions = Microsoft.Extensions.Options.Options.Create(new LumaCore.Api.Features.Auth.JwtOptions
		{
			Issuer = issuer,
			Audience = audience,
			SigningKey = signingKey,
			AccessTokenLifetimeMinutes = 10
		});
		var tokenFactory = new LumaCore.Api.Features.Auth.JwtTokenFactory(
			jwtOptions,
			new Microsoft.Extensions.Time.Testing.FakeTimeProvider(DateTimeOffset.UtcNow));
		string token = tokenFactory.CreateToken(user.Id.Value.ToString(CultureInfo.InvariantCulture), []);

		var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
		var principal = handler.ValidateToken(
			token,
			new Microsoft.IdentityModel.Tokens.TokenValidationParameters
			{
				ValidateIssuer = true,
				ValidIssuer = issuer,
				ValidateAudience = true,
				ValidAudience = audience,
				ValidateIssuerSigningKey = true,
				IssuerSigningKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
					System.Text.Encoding.UTF8.GetBytes(signingKey)),
				ValidateLifetime = false
			},
			out _);

		var authorizer = new PersistedFamilyAccountProvisioningAuthorizer(db);
		Assert.True(await authorizer.CanInviteMemberAsync(principal, family.PublicId));
		Assert.False(await authorizer.CanInviteMemberAsync(principal, Guid.NewGuid()));
	}

}
