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
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;

using Xunit;

namespace LumaCore.Api.Tests.Features.UserManagement;

[Trait("Category", "UserManagement")]
public sealed class FamilyInvitationServiceTests
{
	[Fact]
	public async Task IssueAndAcceptAsync_StoresOnlyDigestAndActivatesMembershipOnce()
	{
		await using var fixture = await Fixture.CreateAsync();
		var service = fixture.CreateService();
		ClaimsPrincipal host = AuthenticatedHost();

		FamilyInvitationIssueResult issued = await service.IssueAsync(
			host, fixture.Family.PublicId, fixture.User.Username);

		Assert.Equal(FamilyInvitationIssueStatus.Issued, issued.Status);
		Assert.NotNull(issued.Token);
		Assert.Equal(43, issued.Token!.Length);
		FamilyInvitationEntity stored = await fixture.Db.FamilyInvitations.SingleAsync();
		Assert.Equal(64, stored.TokenDigest.Length);
		Assert.Equal("1", stored.IssuedBySubject);
		Assert.NotEqual(issued.Token, stored.TokenDigest);
		Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
			Convert.FromBase64String(issued.Token.Replace('-', '+').Replace('_', '/') + "="))),
			stored.TokenDigest);

		FamilyInvitationAcceptanceResult accepted = await service.AcceptAsync(issued.Token, "a-new-secure-password");
		Assert.Equal(FamilyInvitationAcceptanceStatus.Accepted, accepted.Status);

		FamilyMembershipEntity membership = await fixture.Db.FamilyMemberships.AsNoTracking().SingleAsync();
		UserEntity user = await fixture.Db.Users.AsNoTracking().SingleAsync();
		Assert.Equal(FamilyMembershipStatus.Active, membership.Status);
		Assert.NotNull(membership.JoinedAtUtc);
		Assert.True(fixture.Hasher.Verify("a-new-secure-password".AsSpan(), user.PasswordHash.AsSpan()));

		FamilyInvitationAcceptanceResult replay = await service.AcceptAsync(issued.Token, "another-password");
		Assert.Equal(FamilyInvitationAcceptanceStatus.InvalidOrExpired, replay.Status);
	}

	[Fact]
	public async Task IssueAsync_WhenResent_RevokesPreviousToken()
	{
		await using var fixture = await Fixture.CreateAsync();
		var service = fixture.CreateService();
		ClaimsPrincipal host = AuthenticatedHost();

		FamilyInvitationIssueResult first = await service.IssueAsync(host, fixture.Family.PublicId, fixture.User.Username);
		FamilyInvitationIssueResult second = await service.IssueAsync(host, fixture.Family.PublicId, fixture.User.Username);

		Assert.Equal(FamilyInvitationIssueStatus.Issued, first.Status);
		Assert.Equal(FamilyInvitationIssueStatus.Issued, second.Status);
		FamilyInvitationEntity[] invitations = await fixture.Db.FamilyInvitations.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync();
		Assert.Equal(2, invitations.Length);
		Assert.NotNull(invitations[0].RevokedAtUtc);
		Assert.Null(invitations[1].RevokedAtUtc);

		FamilyInvitationAcceptanceResult oldToken = await service.AcceptAsync(first.Token!, "a-new-secure-password");
		Assert.Equal(FamilyInvitationAcceptanceStatus.InvalidOrExpired, oldToken.Status);
		FamilyInvitationAcceptanceResult currentToken = await service.AcceptAsync(second.Token!, "a-new-secure-password");
		Assert.Equal(FamilyInvitationAcceptanceStatus.Accepted, currentToken.Status);
	}

	[Fact]
	public async Task RevokeAsync_WhenAuthorized_RevokesTokenAndPreventsAcceptance()
	{
		await using var fixture = await Fixture.CreateAsync();
		var service = fixture.CreateService();
		FamilyInvitationIssueResult issued = await service.IssueAsync(
			AuthenticatedHost(), fixture.Family.PublicId, fixture.User.Username);

		FamilyInvitationRevokeResult revoked = await service.RevokeAsync(
			AuthenticatedHost(), fixture.Family.PublicId, fixture.User.Username);

		Assert.Equal(FamilyInvitationRevokeStatus.Revoked, revoked.Status);
		Assert.NotNull((await fixture.Db.FamilyInvitations.AsNoTracking().SingleAsync()).RevokedAtUtc);
		FamilyInvitationAcceptanceResult accepted = await service.AcceptAsync(
			issued.Token!, "a-new-secure-password");
		Assert.Equal(FamilyInvitationAcceptanceStatus.InvalidOrExpired, accepted.Status);
	}

	[Fact]
	public async Task IssueAsync_WhenHostAuthorizationIsDenied_DoesNotCreateInvitation()
	{
		await using var fixture = await Fixture.CreateAsync();
		var service = fixture.CreateService(allowInvitation: false);

		FamilyInvitationIssueResult result = await service.IssueAsync(
			AuthenticatedHost(), fixture.Family.PublicId, fixture.User.Username);

		Assert.Equal(FamilyInvitationIssueStatus.UnauthorizedOrUnavailable, result.Status);
		Assert.Null(result.Token);
		Assert.Empty(await fixture.Db.FamilyInvitations.AsNoTracking().ToListAsync());
	}

	[Fact]
	public async Task IssueAsync_WhenCallerIsUnauthenticated_DoesNotIssueToken()
	{
		await using var fixture = await Fixture.CreateAsync();
		var service = fixture.CreateService();
		var caller = new ClaimsPrincipal(new ClaimsIdentity());

		FamilyInvitationIssueResult result = await service.IssueAsync(
			caller, fixture.Family.PublicId, fixture.User.Username);

		Assert.Equal(FamilyInvitationIssueStatus.InvalidInput, result.Status);
		Assert.Null(result.Token);
		Assert.Empty(await fixture.Db.FamilyInvitations.ToListAsync());
	}

	[Fact]
	public async Task AcceptAsync_WhenTokenHasExpired_DoesNotActivateMembership()
	{
		await using var fixture = await Fixture.CreateAsync();
		var service = fixture.CreateService();
		FamilyInvitationIssueResult issued = await service.IssueAsync(
			AuthenticatedHost(), fixture.Family.PublicId, fixture.User.Username);
		fixture.AdvanceClock(TimeSpan.FromHours(24));

		FamilyInvitationAcceptanceResult result = await service.AcceptAsync(
			issued.Token!, "a-new-secure-password");

		Assert.Equal(FamilyInvitationAcceptanceStatus.InvalidOrExpired, result.Status);
		Assert.Null((await fixture.Db.FamilyInvitations.AsNoTracking().SingleAsync()).ConsumedAtUtc);
		Assert.Equal(FamilyMembershipStatus.Invited,
			(await fixture.Db.FamilyMemberships.AsNoTracking().SingleAsync()).Status);
	}

	[Fact]
	public async Task Migration_WhenAppliedToSqlite_CreatesFamilyAndInvitationTables()
	{
		await using var connection = new SqliteConnection("Data Source=:memory:");
		await connection.OpenAsync();
		var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
			.UseSqlite(connection)
			.ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning))
			.Options;
		await using var db = new LumaCoreDbContext(options);

		await db.Database.MigrateAsync();

		Assert.Equal(0, await db.Families.CountAsync());
		Assert.Equal(0, await db.FamilyMemberships.CountAsync());
		Assert.Equal(0, await db.FamilyInvitations.CountAsync());
	}

	[Fact]
	public async Task AcceptAsync_WhenMembershipIsNoLongerInvited_DoesNotConsumeTokenOrSetPassword()
	{
		await using var fixture = await Fixture.CreateAsync();
		var service = fixture.CreateService();
		FamilyInvitationIssueResult issued = await service.IssueAsync(
			AuthenticatedHost(), fixture.Family.PublicId, fixture.User.Username);

		await fixture.Db.FamilyMemberships.ExecuteUpdateAsync(
			updates => updates.SetProperty(x => x.Status, FamilyMembershipStatus.Suspended));

		FamilyInvitationAcceptanceResult result = await service.AcceptAsync(issued.Token!, "a-new-secure-password");

		Assert.Equal(FamilyInvitationAcceptanceStatus.InvalidOrExpired, result.Status);
		Assert.Null((await fixture.Db.FamilyInvitations.SingleAsync()).ConsumedAtUtc);
		Assert.Equal(FamilyMembershipStatus.Suspended, (await fixture.Db.FamilyMemberships.AsNoTracking().SingleAsync()).Status);
		UserEntity unchangedUser = await fixture.Db.Users.AsNoTracking().SingleAsync();
		Assert.False(fixture.Hasher.Verify("a-new-secure-password".AsSpan(), unchangedUser.PasswordHash.AsSpan()));
	}

	private static ClaimsPrincipal AuthenticatedHost() =>
		new(new ClaimsIdentity(
			[new Claim("sub", "1")],
			"test"));

	private sealed class AllowInvitationAuthorizer(bool allow) : IFamilyAccountProvisioningAuthorizer
	{
		public Task<bool> CanInviteMemberAsync(
			ClaimsPrincipal caller,
			Guid familyPublicId,
			CancellationToken cancellationToken = default) => Task.FromResult(allow);
	}

	private sealed class Fixture : IAsyncDisposable
	{
		private readonly SqliteConnection mConnection;
		public LumaCoreDbContext Db { get; }
		public FamilyEntity Family { get; }
		public UserEntity User { get; }
		public Pbkdf2PasswordHasher Hasher { get; }
		private readonly MutableTimeProvider mClock;

		private Fixture(SqliteConnection connection, LumaCoreDbContext db,
			FamilyEntity family, UserEntity user, Pbkdf2PasswordHasher hasher, MutableTimeProvider clock)
		{
			mConnection = connection;
			Db = db;
			Family = family;
			User = user;
			Hasher = hasher;
			mClock = clock;
		}

		public static async Task<Fixture> CreateAsync()
		{
			var connection = new SqliteConnection("Data Source=:memory:");
			await connection.OpenAsync();
			var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
				.UseSqlite(connection)
				.Options;
			var db = new LumaCoreDbContext(options);
			await db.Database.EnsureCreatedAsync();
			var clock = new MutableTimeProvider(DateTimeOffset.UtcNow);
			DateTime now = clock.GetUtcNow().UtcDateTime;

			var family = new FamilyEntity
			{
				PublicId = Guid.NewGuid(),
				Name = "Invitation test family",
				CreatedAtUtc = now
			};
			var participant = new ParticipantEntity
			{
				PublicId = Guid.NewGuid(),
				DisplayName = "Invited member",
				CreatedAtUtc = DateTime.UtcNow
			};
			db.Families.Add(family);
			db.Participants.Add(participant);
			await db.SaveChangesAsync();

			var hasher = new Pbkdf2PasswordHasher(new PasswordHashingOptions
			{
				Iterations = PasswordHashingOptions.MinAllowedIterations
			});
			var user = new UserEntity
			{
				Participant = participant,
				Username = "InvitedMember",
				UsernameNormalized = "INVITEDMEMBER",
				PasswordHash = hasher.Hash("unshared-placeholder-secret".AsSpan()),
				CreatedAtUtc = DateTime.UtcNow
			};
			db.Users.Add(user);
			db.FamilyMemberships.Add(new FamilyMembershipEntity
			{
				Family = family,
				User = user,
				Role = FamilyMembershipRole.Member,
				Status = FamilyMembershipStatus.Invited,
				InvitedAtUtc = now
			});
			await db.SaveChangesAsync();
			return new Fixture(connection, db, family, user, hasher, clock);
		}

		public FamilyInvitationService CreateService(bool allowInvitation = true) => new(
			Db,
			new AllowInvitationAuthorizer(allowInvitation),
			Hasher,
			mClock,
			Options.Create(new FamilyInvitationOptions()));

		public void AdvanceClock(TimeSpan duration) => mClock.Advance(duration);

		public async ValueTask DisposeAsync()
		{
			await Db.DisposeAsync();
			await mConnection.DisposeAsync();
		}
	}

	private sealed class MutableTimeProvider(DateTimeOffset initialTime) : TimeProvider
	{
		private DateTimeOffset mNow = initialTime;
		public override DateTimeOffset GetUtcNow() => mNow;
		public void Advance(TimeSpan duration) => mNow = mNow.Add(duration);
	}
}
