// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Globalization;
using System.Security.Claims;

using LumaCore.Api.Features.Auth;
using LumaCore.Api.Features.Families;
using LumaCore.Data;
using LumaCore.Data.Entities;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using Xunit;

namespace LumaCore.Api.Tests.Features.Families;

public sealed class LumaFamilyContextResolverTests
{
	private static readonly DateTimeOffset sNow = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

	[Fact]
	public async Task ResolveAsync_UsesPersistedUserIdAndReturnsCanonicalParticipantForActiveMembership()
	{
		await using TestDatabase database = await TestDatabase.CreateAsync();
		var resolver = new LumaFamilyContextResolver(database.Db, new FakeTokenRevocationService(), new FixedTimeProvider(sNow));

		LumaFamilyContext? context = await resolver.ResolveAsync(
			CreatePrincipal("21", sNow.AddMinutes(10), "token-1"),
			database.FamilyPublicId);

		Assert.NotNull(context);
		Assert.Equal(database.FamilyPublicId, context.FamilyId);
		Assert.Equal(database.ParticipantPublicId, context.ParticipantId);
		Assert.Equal("token-1", context.TokenId);
	}

	[Theory]
	[InlineData(FamilyMembershipStatus.Invited)]
	[InlineData(FamilyMembershipStatus.Suspended)]
	[InlineData(FamilyMembershipStatus.Removed)]
	public async Task ResolveAsync_RejectsNonActiveMembership(FamilyMembershipStatus status)
	{
		await using TestDatabase database = await TestDatabase.CreateAsync(status);
		var resolver = new LumaFamilyContextResolver(database.Db, new FakeTokenRevocationService(), new FixedTimeProvider(sNow));

		LumaFamilyContext? context = await resolver.ResolveAsync(
			CreatePrincipal("21", sNow.AddMinutes(10), "token-1"),
			database.FamilyPublicId);

		Assert.Null(context);
	}

	[Fact]
	public async Task ResolveAsync_RejectsUsernameInSubject()
	{
		await using TestDatabase database = await TestDatabase.CreateAsync();
		var resolver = new LumaFamilyContextResolver(database.Db, new FakeTokenRevocationService(), new FixedTimeProvider(sNow));

		LumaFamilyContext? context = await resolver.ResolveAsync(
			CreatePrincipal("family.member", sNow.AddMinutes(10), "token-1"),
			database.FamilyPublicId);

		Assert.Null(context);
	}

	[Fact]
	public async Task ResolveAsync_RejectsRevokedToken()
	{
		await using TestDatabase database = await TestDatabase.CreateAsync();
		var revocation = new FakeTokenRevocationService();
		revocation.Revoked.Add("token-1");
		var resolver = new LumaFamilyContextResolver(database.Db, revocation, new FixedTimeProvider(sNow));

		LumaFamilyContext? context = await resolver.ResolveAsync(
			CreatePrincipal("21", sNow.AddMinutes(10), "token-1"),
			database.FamilyPublicId);

		Assert.Null(context);
	}

	[Fact]
	public async Task ResolveAsync_RejectsExpiredToken()
	{
		await using TestDatabase database = await TestDatabase.CreateAsync();
		var resolver = new LumaFamilyContextResolver(database.Db, new FakeTokenRevocationService(), new FixedTimeProvider(sNow));

		LumaFamilyContext? context = await resolver.ResolveAsync(
			CreatePrincipal("21", sNow, "token-1"),
			database.FamilyPublicId);

		Assert.Null(context);
	}

	[Fact]
	public async Task IsStillAuthorizedAsync_AllowsUnchangedActiveMembership()
	{
		await using TestDatabase database = await TestDatabase.CreateAsync();
		var resolver = new LumaFamilyContextResolver(database.Db, new FakeTokenRevocationService(), new FixedTimeProvider(sNow));
		LumaFamilyContext context = Assert.IsType<LumaFamilyContext>(
			await resolver.ResolveAsync(CreatePrincipal("21", sNow.AddMinutes(10), "token-1"), database.FamilyPublicId));

		Assert.True(await resolver.IsStillAuthorizedAsync(context));
	}

	[Fact]
	public async Task IsStillAuthorizedAsync_RejectsMembershipSuspendedAfterResolution()
	{
		await using TestDatabase database = await TestDatabase.CreateAsync();
		var resolver = new LumaFamilyContextResolver(database.Db, new FakeTokenRevocationService(), new FixedTimeProvider(sNow));
		LumaFamilyContext context = Assert.IsType<LumaFamilyContext>(
			await resolver.ResolveAsync(CreatePrincipal("21", sNow.AddMinutes(10), "token-1"), database.FamilyPublicId));

		FamilyMembershipEntity membership = await database.Db.FamilyMemberships.SingleAsync();
		membership.Status = FamilyMembershipStatus.Suspended;
		await database.Db.SaveChangesAsync();

		Assert.False(await resolver.IsStillAuthorizedAsync(context));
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

		private TestDatabase(SqliteConnection connection, LumaCoreDbContext db, Guid familyPublicId, Guid participantPublicId)
		{
			mConnection = connection;
			Db = db;
			FamilyPublicId = familyPublicId;
			ParticipantPublicId = participantPublicId;
		}

		public LumaCoreDbContext Db { get; }
		public Guid FamilyPublicId { get; }
		public Guid ParticipantPublicId { get; }

		public static async Task<TestDatabase> CreateAsync(FamilyMembershipStatus status = FamilyMembershipStatus.Active)
		{
			var connection = new SqliteConnection("Data Source=:memory:");
			await connection.OpenAsync();
			var options = new DbContextOptionsBuilder<LumaCoreDbContext>().UseSqlite(connection).Options;
			var db = new LumaCoreDbContext(options);
			await db.Database.EnsureCreatedAsync();

			Guid familyPublicId = Guid.NewGuid();
			Guid participantPublicId = Guid.NewGuid();
			var participant = new ParticipantEntity
			{
				Id = new ParticipantId(11),
				PublicId = participantPublicId,
				DisplayName = "Member",
				CreatedAtUtc = sNow.UtcDateTime
			};
			var user = new UserEntity
			{
				Id = new UserId(21),
				ParticipantId = participant.Id,
				Participant = participant,
				Username = "Family.Member",
				UsernameNormalized = "FAMILY.MEMBER",
				PasswordHash = "test-hash",
				CreatedAtUtc = sNow.UtcDateTime
			};
			var family = new FamilyEntity
			{
				Id = new FamilyId(31),
				PublicId = familyPublicId,
				Name = "Test Family",
				CreatedAtUtc = sNow.UtcDateTime
			};
			var membership = new FamilyMembershipEntity
			{
				FamilyId = family.Id,
				Family = family,
				UserId = user.Id,
				User = user,
				Role = FamilyMembershipRole.Member,
				Status = status,
				JoinedAtUtc = status == FamilyMembershipStatus.Active ? sNow.UtcDateTime : null
			};

			db.Participants.Add(participant);
			db.Users.Add(user);
			db.Families.Add(family);
			db.FamilyMemberships.Add(membership);
			await db.SaveChangesAsync();

			return new TestDatabase(connection, db, familyPublicId, participantPublicId);
		}

		public async ValueTask DisposeAsync()
		{
			await Db.DisposeAsync();
			await mConnection.DisposeAsync();
		}
	}
}
