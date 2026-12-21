// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Globalization;
using System.Security.Claims;

using LumaCore.Api.Features.UserManagement;
using LumaCore.Core.Cryptography;
using LumaCore.Data;
using LumaCore.Data.Entities;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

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


	[Fact]
	public async Task ProductionAuthenticationSubject_FlowsThroughJwtAndAuthorizesInvitationIssuance()
	{
		await using var connection = new SqliteConnection("Data Source=:memory:");
		await connection.OpenAsync();
		var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
			.UseSqlite(connection)
			.Options;
		await using var db = new LumaCoreDbContext(options);
		await db.Database.EnsureCreatedAsync();

		var timeProvider = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(DateTimeOffset.UtcNow);
		var hasher = new Pbkdf2PasswordHasher(new PasswordHashingOptions
		{
			Iterations = PasswordHashingOptions.MinAllowedIterations
		});
		var family = new FamilyEntity
		{
			PublicId = Guid.NewGuid(),
			Name = "Production authentication family",
			CreatedAtUtc = timeProvider.GetUtcNow().UtcDateTime
		};
		var hostParticipant = new ParticipantEntity
		{
			PublicId = Guid.NewGuid(),
			DisplayName = "Persisted host",
			CreatedAtUtc = timeProvider.GetUtcNow().UtcDateTime
		};
		var inviteeParticipant = new ParticipantEntity
		{
			PublicId = Guid.NewGuid(),
			DisplayName = "Invited member",
			CreatedAtUtc = timeProvider.GetUtcNow().UtcDateTime
		};
		db.Families.Add(family);
		db.Participants.AddRange(hostParticipant, inviteeParticipant);
		await db.SaveChangesAsync();

		var host = new UserEntity
		{
			Participant = hostParticipant,
			Username = "ProductionHost",
			UsernameNormalized = "PRODUCTIONHOST",
			PasswordHash = hasher.Hash("correct-host-password".AsSpan()),
			CreatedAtUtc = timeProvider.GetUtcNow().UtcDateTime
		};
		var invitee = new UserEntity
		{
			Participant = inviteeParticipant,
			Username = "InvitedMember",
			UsernameNormalized = "INVITEDMEMBER",
			PasswordHash = hasher.Hash("placeholder-password".AsSpan()),
			CreatedAtUtc = timeProvider.GetUtcNow().UtcDateTime
		};
		db.Users.AddRange(host, invitee);
		await db.SaveChangesAsync();
		db.FamilyMemberships.AddRange(
			new FamilyMembershipEntity
			{
				Family = family,
				User = host,
				Role = FamilyMembershipRole.Owner,
				Status = FamilyMembershipStatus.Active
			},
			new FamilyMembershipEntity
			{
				Family = family,
				User = invitee,
				Role = FamilyMembershipRole.Member,
				Status = FamilyMembershipStatus.Invited,
				InvitedAtUtc = timeProvider.GetUtcNow().UtcDateTime
			});
		await db.SaveChangesAsync();

		// Exercise the same persistent authentication service registered in production.
		var authentication = new PersistentUserAuthenticationService(db, hasher, timeProvider);
		var authenticated = await authentication.AuthenticateAsync("ProductionHost", "correct-host-password");
		Assert.NotNull(authenticated);
		Assert.Equal(host.Id.Value.ToString(CultureInfo.InvariantCulture), authenticated!.Subject);

		const string issuer = "LumaCore.IntegrationTests";
		const string audience = "LumaCore.Api.IntegrationTests";
		const string signingKey = "LumaCore-Integration-Test-Signing-Key-32!";
		var jwtOptions = Options.Create(new LumaCore.Api.Features.Auth.JwtOptions
		{
			Issuer = issuer,
			Audience = audience,
			SigningKey = signingKey,
			AccessTokenLifetimeMinutes = 10
		});
		var tokenFactory = new LumaCore.Api.Features.Auth.JwtTokenFactory(jwtOptions, timeProvider);
		string jwt = tokenFactory.CreateToken(authenticated.Subject, []);
		var principal = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ValidateToken(
			jwt,
			new Microsoft.IdentityModel.Tokens.TokenValidationParameters
			{
				ValidateIssuer = true,
				ValidIssuer = issuer,
				ValidateAudience = true,
				ValidAudience = audience,
				ValidateIssuerSigningKey = true,
				IssuerSigningKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
					System.Text.Encoding.UTF8.GetBytes(signingKey)),
				ValidateLifetime = true,
				ClockSkew = TimeSpan.Zero
			},
			out _);

		var authorizer = new PersistedFamilyAccountProvisioningAuthorizer(db);
		Assert.True(await authorizer.CanInviteMemberAsync(principal, family.PublicId));

		var invitationService = new FamilyInvitationService(
			db,
			authorizer,
			hasher,
			timeProvider,
			Options.Create(new FamilyInvitationOptions()));
		FamilyInvitationIssueResult issued = await invitationService.IssueAsync(
			principal, family.PublicId, invitee.Username);

		Assert.Equal(FamilyInvitationIssueStatus.Issued, issued.Status);
		Assert.NotNull(issued.Token);
		FamilyInvitationEntity stored = await db.FamilyInvitations.AsNoTracking().SingleAsync();
		Assert.Equal(host.Id.Value.ToString(CultureInfo.InvariantCulture), stored.IssuedBySubject);
		Assert.NotEqual(issued.Token, stored.TokenDigest);
	}

}
