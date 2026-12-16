// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Globalization;
using System.Security.Claims;

using LumaCore.Api.Features.Auth;
using LumaCore.Api.Features.UserManagement;
using LumaCore.Data;
using LumaCore.Data.Entities;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using Xunit;

namespace LumaCore.Api.Tests.Features.UserManagement;

public sealed class PersistedFamilyAccountProvisioningAuthorizerTests
{
	private static readonly DateTimeOffset sNow = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

	[Fact]
	public async Task CanInviteMemberAsync_AllowsOnlyPersistedActiveOwner()
	{
		await using TestDatabase database = await TestDatabase.CreateAsync(FamilyMembershipRole.Owner);
		var authorizer = new PersistedFamilyAccountProvisioningAuthorizer(
			database.Db, new FakeTokenRevocationService(), new FixedTimeProvider(sNow));

		bool allowed = await authorizer.CanInviteMemberAsync(
			CreatePrincipal("21", sNow.AddMinutes(10), "owner-token"), database.FamilyPublicId);

		Assert.True(allowed);
	}

	[Fact]
	public async Task CanInviteMemberAsync_RejectsOrdinaryMember()
	{
		await using TestDatabase database = await TestDatabase.CreateAsync(FamilyMembershipRole.Member);
		var authorizer = new PersistedFamilyAccountProvisioningAuthorizer(
			database.Db, new FakeTokenRevocationService(), new FixedTimeProvider(sNow));

		bool allowed = await authorizer.CanInviteMemberAsync(
			CreatePrincipal("21", sNow.AddMinutes(10), "member-token"), database.FamilyPublicId);

		Assert.False(allowed);
	}

	[Fact]
	public async Task CanInviteMemberAsync_RejectsRevokedToken()
	{
		await using TestDatabase database = await TestDatabase.CreateAsync(FamilyMembershipRole.Owner);
		var revocation = new FakeTokenRevocationService();
		revocation.Revoked.Add("revoked-token");
		var authorizer = new PersistedFamilyAccountProvisioningAuthorizer(
			database.Db, revocation, new FixedTimeProvider(sNow));

		bool allowed = await authorizer.CanInviteMemberAsync(
			CreatePrincipal("21", sNow.AddMinutes(10), "revoked-token"), database.FamilyPublicId);

		Assert.False(allowed);
	}

	[Fact]
	public async Task CanInviteMemberAsync_RejectsExpiredToken()
	{
		await using TestDatabase database = await TestDatabase.CreateAsync(FamilyMembershipRole.Owner);
		var authorizer = new PersistedFamilyAccountProvisioningAuthorizer(
			database.Db, new FakeTokenRevocationService(), new FixedTimeProvider(sNow));

		bool allowed = await authorizer.CanInviteMemberAsync(
			CreatePrincipal("21", sNow, "expired-token"), database.FamilyPublicId);

		Assert.False(allowed);
	}

	private static ClaimsPrincipal CreatePrincipal(string subject, DateTimeOffset expiry, string tokenId) =>
		new(new ClaimsIdentity(
		[
			new Claim("sub", subject),
			new Claim("jti", tokenId),
			new Claim("exp", expiry.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture))
		],
		"Bearer"));

	private sealed class FakeTokenRevocationService : ITokenRevocationService
	{
		public HashSet<string> Revoked { get; } = new(StringComparer.Ordinal);

		public Task<bool> RevokeAsync(string jti, DateTime expiresAtUtc, string subject, string reason,
			CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();
			return Task.FromResult(Revoked.Add(jti));
		}

		public Task<bool> IsRevokedAsync(string jti, CancellationToken cancellationToken = default)
		{
			cancellationToken.ThrowIfCancellationRequested();
			return Task.FromResult(Revoked.Contains(jti));
		}
	}

	private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
	{
		public override DateTimeOffset GetUtcNow() => now;
	}

	private sealed class TestDatabase : IAsyncDisposable
	{
		private readonly SqliteConnection mConnection;

		private TestDatabase(SqliteConnection connection, LumaCoreDbContext db, Guid familyPublicId)
		{
			mConnection = connection;
			Db = db;
			FamilyPublicId = familyPublicId;
		}

		public LumaCoreDbContext Db { get; }
		public Guid FamilyPublicId { get; }

		public static async Task<TestDatabase> CreateAsync(FamilyMembershipRole role)
		{
			var connection = new SqliteConnection("Data Source=:memory:");
			await connection.OpenAsync();
			var options = new DbContextOptionsBuilder<LumaCoreDbContext>().UseSqlite(connection).Options;
			var db = new LumaCoreDbContext(options);
			await db.Database.EnsureCreatedAsync();

			var participant = new ParticipantEntity
			{
				Id = new ParticipantId(11),
				PublicId = Guid.NewGuid(),
				DisplayName = "Owner",
				CreatedAtUtc = sNow.UtcDateTime
			};
			var user = new UserEntity
			{
				Id = new UserId(21),
				ParticipantId = participant.Id,
				Participant = participant,
				Username = "owner",
				UsernameNormalized = "OWNER",
				PasswordHash = "test-hash",
				CreatedAtUtc = sNow.UtcDateTime
			};
			var family = new FamilyEntity
			{
				Id = new FamilyId(31),
				PublicId = Guid.NewGuid(),
				Name = "Test Family",
				CreatedAtUtc = sNow.UtcDateTime
			};
			var membership = new FamilyMembershipEntity
			{
				FamilyId = family.Id,
				Family = family,
				UserId = user.Id,
				User = user,
				Role = role,
				Status = FamilyMembershipStatus.Active,
				JoinedAtUtc = sNow.UtcDateTime
			};

			db.Participants.Add(participant);
			db.Users.Add(user);
			db.Families.Add(family);
			db.FamilyMemberships.Add(membership);
			await db.SaveChangesAsync();

			return new TestDatabase(connection, db, family.PublicId);
		}

		public async ValueTask DisposeAsync()
		{
			await Db.DisposeAsync();
			await mConnection.DisposeAsync();
		}
	}
}
