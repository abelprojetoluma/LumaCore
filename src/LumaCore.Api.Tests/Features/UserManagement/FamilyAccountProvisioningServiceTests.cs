// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Security.Claims;

using LumaCore.Api.Features.UserManagement;
using LumaCore.Core.Cryptography;
using LumaCore.Data;
using LumaCore.Data.Entities;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using Xunit;

namespace LumaCore.Api.Tests.Features.UserManagement;

[Trait("Category", "UserManagement")]
public sealed class FamilyAccountProvisioningServiceTests
{
	[Fact]
	public async Task CreateInvitedMemberAsync_WhenAuthorized_CreatesHashedAccountAndInvitedMembership()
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
			Name = "Luma family",
			CreatedAtUtc = DateTime.UtcNow
		};
		db.Families.Add(family);
		await db.SaveChangesAsync();

		var authorizer = new TestAuthorizer(allowed: true);
		var hasher = new Pbkdf2PasswordHasher(new PasswordHashingOptions
		{
			Iterations = PasswordHashingOptions.MinAllowedIterations
		});
		var service = new FamilyAccountProvisioningService(
			db, authorizer, hasher, TimeProvider.System);
		var caller = new ClaimsPrincipal(new ClaimsIdentity(
			[new Claim(ClaimTypes.NameIdentifier, "trusted-host-admin")],
			"test"));

		AccountProvisioningResult result = await service.CreateInvitedMemberAsync(
			caller,
			new CreateFamilyMemberAccountRequest(
				family.PublicId, "  NewMember  ", "New Member", " MEMBER@EXAMPLE.COM"));

		Assert.Equal(AccountProvisioningStatus.Created, result.Status);
		Assert.NotEqual(Guid.Empty, result.ParticipantPublicId);

		UserEntity user = await db.Users.SingleAsync();
		ParticipantEntity participant = await db.Participants.SingleAsync();
		FamilyMembershipEntity membership = await db.FamilyMemberships.SingleAsync();

		Assert.Equal("NewMember", user.Username);
		Assert.Equal("NEWMember".ToUpperInvariant(), user.UsernameNormalized);
		Assert.Equal("member@example.com", user.Email);
		Assert.StartsWith("$pbkdf2-sha512$", user.PasswordHash);
		Assert.NotEqual("NewMember", user.PasswordHash);
		Assert.Equal(participant.Id, user.ParticipantId);
		Assert.Equal(participant.PublicId, result.ParticipantPublicId);
		Assert.Equal(FamilyMembershipRole.Member, membership.Role);
		Assert.Equal(FamilyMembershipStatus.Invited, membership.Status);
		Assert.NotNull(membership.InvitedAtUtc);
		Assert.Null(membership.JoinedAtUtc);
	}

	[Fact]
	public async Task CreateInvitedMemberAsync_WhenHostAuthorizationFails_CreatesNothing()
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
			Name = "Luma family",
			CreatedAtUtc = DateTime.UtcNow
		};
		db.Families.Add(family);
		await db.SaveChangesAsync();

		var service = new FamilyAccountProvisioningService(
			db,
			new TestAuthorizer(allowed: false),
			new Pbkdf2PasswordHasher(new PasswordHashingOptions
			{
				Iterations = PasswordHashingOptions.MinAllowedIterations
			}),
			TimeProvider.System);
		var caller = new ClaimsPrincipal(new ClaimsIdentity(
			[new Claim(ClaimTypes.NameIdentifier, "untrusted-caller")],
			"test"));

		AccountProvisioningResult result = await service.CreateInvitedMemberAsync(
			caller,
			new CreateFamilyMemberAccountRequest(
				family.PublicId, "BlockedMember", "Blocked Member", null));

		Assert.Equal(AccountProvisioningStatus.UnauthorizedOrFamilyUnavailable, result.Status);
		Assert.Empty(await db.Users.ToListAsync());
		Assert.Empty(await db.Participants.ToListAsync());
		Assert.Empty(await db.FamilyMemberships.ToListAsync());
	}

	private sealed class TestAuthorizer(bool allowed) : IFamilyAccountProvisioningAuthorizer
	{
		public Task<bool> CanInviteMemberAsync(
			ClaimsPrincipal caller,
			Guid familyPublicId,
			CancellationToken cancellationToken = default)
		{
			return Task.FromResult(allowed);
		}
	}
}
