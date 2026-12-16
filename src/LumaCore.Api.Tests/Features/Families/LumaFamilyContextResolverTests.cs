// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Security.Claims;

using LumaCore.Api.Features.Auth;
using LumaCore.Api.Features.Families;
using LumaCore.Data;
using LumaCore.Data.Entities;
using LumaCore.Definitions;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

using Xunit;

namespace LumaCore.Api.Tests.Features.Families;

[Trait("Category", "UserManagement")]
public sealed class LumaFamilyContextResolverTests
{
    private static readonly DateTimeOffset sNow =
        new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ResolveAsync_UsesImmutableUserIdAndReturnsLinkedParticipant()
    {
        await using TestDatabase database = await TestDatabase.CreateAsync();
        var resolver = database.CreateResolver(new FakeTokenRevocationService());

        LumaFamilyContext? context = await resolver.ResolveAsync(
            CreatePrincipal(database.UserId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), sNow.AddMinutes(10), "session-1"),
            database.FamilyPublicId);

        Assert.NotNull(context);
        Assert.Equal(database.UserId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), context.UserId);
        Assert.Equal(database.FamilyPublicId, context.FamilyPublicId);
        Assert.Equal(database.ParticipantPublicId, context.ParticipantPublicId);
        Assert.Equal(FamilyMembershipRole.Adult, context.Role);
    }

    [Fact]
    public async Task ResolveAsync_RejectsUsernameUsedAsSubject()
    {
        await using TestDatabase database = await TestDatabase.CreateAsync();
        var resolver = database.CreateResolver(new FakeTokenRevocationService());

        LumaFamilyContext? context = await resolver.ResolveAsync(
            CreatePrincipal("Family.Member", sNow.AddMinutes(10), "session-1"),
            database.FamilyPublicId);

        Assert.Null(context);
    }

    [Fact]
    public async Task ResolveAsync_DoesNotFallBackToNameIdentifier()
    {
        await using TestDatabase database = await TestDatabase.CreateAsync();
        var resolver = database.CreateResolver(new FakeTokenRevocationService());
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, database.UserId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new Claim("jti", "session-1"),
                new Claim("exp", sNow.AddMinutes(10).ToUnixTimeSeconds().ToString(
                    System.Globalization.CultureInfo.InvariantCulture))
            ],
            "Bearer"));

        LumaFamilyContext? context = await resolver.ResolveAsync(principal, database.FamilyPublicId);

        Assert.Null(context);
    }

    [Fact]
    public async Task ResolveAsync_RejectsInactiveMembership()
    {
        await using TestDatabase database = await TestDatabase.CreateAsync(FamilyMembershipStatus.Suspended);
        var resolver = database.CreateResolver(new FakeTokenRevocationService());

        LumaFamilyContext? context = await resolver.ResolveAsync(
            CreatePrincipal(database.UserId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), sNow.AddMinutes(10), "session-1"),
            database.FamilyPublicId);

        Assert.Null(context);
    }

    [Fact]
    public async Task ResolveAsync_RejectsDifferentFamilySelector()
    {
        await using TestDatabase database = await TestDatabase.CreateAsync();
        var resolver = database.CreateResolver(new FakeTokenRevocationService());

        LumaFamilyContext? context = await resolver.ResolveAsync(
            CreatePrincipal(database.UserId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), sNow.AddMinutes(10), "session-1"),
            Guid.NewGuid());

        Assert.Null(context);
    }

    [Fact]
    public async Task ResolveAsync_RejectsExpiredOrRevokedSession()
    {
        await using TestDatabase database = await TestDatabase.CreateAsync();
        var resolver = database.CreateResolver(new FakeTokenRevocationService());

        LumaFamilyContext? expired = await resolver.ResolveAsync(
            CreatePrincipal(database.UserId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), sNow, "session-expired"),
            database.FamilyPublicId);
        Assert.Null(expired);

        var revocation = new FakeTokenRevocationService();
        revocation.RevokedSessions.Add("session-revoked");
        resolver = database.CreateResolver(revocation);

        LumaFamilyContext? revoked = await resolver.ResolveAsync(
            CreatePrincipal(database.UserId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), sNow.AddMinutes(10), "session-revoked"),
            database.FamilyPublicId);
        Assert.Null(revoked);
    }

    [Fact]
    public async Task IsStillAuthorizedAsync_RejectsMembershipSuspensionAndRoleChange()
    {
        await using TestDatabase database = await TestDatabase.CreateAsync();
        var resolver = database.CreateResolver(new FakeTokenRevocationService());
        LumaFamilyContext context = Assert.IsType<LumaFamilyContext>(
            await resolver.ResolveAsync(
                CreatePrincipal(database.UserId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), sNow.AddMinutes(10), "session-1"),
                database.FamilyPublicId));

        FamilyMembershipEntity membership = await database.Db.FamilyMemberships.SingleAsync();
        membership.Role = FamilyMembershipRole.Member;
        await database.Db.SaveChangesAsync();

        Assert.False(await resolver.IsStillAuthorizedAsync(context));

        membership.Status = FamilyMembershipStatus.Suspended;
        await database.Db.SaveChangesAsync();

        Assert.False(await resolver.IsStillAuthorizedAsync(context));
    }

    [Fact]
    public async Task IsStillAuthorizedAsync_UsernameChangeDoesNotChangeAccountIdentity()
    {
        await using TestDatabase database = await TestDatabase.CreateAsync();
        var resolver = database.CreateResolver(new FakeTokenRevocationService());
        LumaFamilyContext context = Assert.IsType<LumaFamilyContext>(
            await resolver.ResolveAsync(
                CreatePrincipal(database.UserId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), sNow.AddMinutes(10), "session-1"),
                database.FamilyPublicId));

        UserEntity user = await database.Db.Users.SingleAsync();
        user.Username = "Renamed.Member";
        user.UsernameNormalized = "RENAMED.MEMBER";
        await database.Db.SaveChangesAsync();

        Assert.True(await resolver.IsStillAuthorizedAsync(context));
    }

    private static ClaimsPrincipal CreatePrincipal(string subject, DateTimeOffset expiresAt, string sessionId) =>
        new(new ClaimsIdentity(
        [
            new Claim("sub", subject),
            new Claim("jti", sessionId),
            new Claim("exp", expiresAt.ToUnixTimeSeconds().ToString(
                System.Globalization.CultureInfo.InvariantCulture))
        ], "Bearer"));

    private sealed class FakeTokenRevocationService : ITokenRevocationService
    {
        public HashSet<string> RevokedSessions { get; } = new(StringComparer.Ordinal);

        public Task<bool> RevokeAsync(
            string jti,
            DateTime expiresAtUtc,
            string subject,
            string reason,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(RevokedSessions.Add(jti));
        }

        public Task<bool> IsRevokedAsync(string jti, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(RevokedSessions.Contains(jti));
        }
    }

    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection mConnection;

        private TestDatabase(
            SqliteConnection connection,
            LumaCoreDbContext db,
            FakeTimeProvider clock,
            UserId userId,
            Guid familyPublicId,
            Guid participantPublicId)
        {
            mConnection = connection;
            Db = db;
            Clock = clock;
            UserId = userId;
            FamilyPublicId = familyPublicId;
            ParticipantPublicId = participantPublicId;
        }

        public LumaCoreDbContext Db { get; }
        public FakeTimeProvider Clock { get; }
        public UserId UserId { get; }
        public Guid FamilyPublicId { get; }
        public Guid ParticipantPublicId { get; }

        public LumaFamilyContextResolver CreateResolver(FakeTokenRevocationService revocation) =>
            new(Db, revocation, Clock);

        public static async Task<TestDatabase> CreateAsync(
            FamilyMembershipStatus status = FamilyMembershipStatus.Active)
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();

            var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
                .UseSqlite(connection)
                .Options;
            var db = new LumaCoreDbContext(options);
            await db.Database.EnsureCreatedAsync();

            UserId userId = new(21);
            ParticipantId participantId = new(11);
            Guid participantPublicId = Guid.NewGuid();
            Guid familyPublicId = Guid.NewGuid();
            var participant = new ParticipantEntity
            {
                Id = participantId,
                PublicId = participantPublicId,
                DisplayName = "Family Member",
                CreatedAtUtc = sNow.UtcDateTime
            };
            var user = new UserEntity
            {
                Id = userId,
                ParticipantId = participantId,
                Participant = participant,
                Username = "Family.Member",
                UsernameNormalized = "FAMILY.MEMBER",
                PasswordHash = "test-hash",
                CreatedAtUtc = sNow.UtcDateTime
            };
            var family = new FamilyEntity
            {
                PublicId = familyPublicId,
                Name = "Test Family",
                CreatedAtUtc = sNow.UtcDateTime
            };
            var membership = new FamilyMembershipEntity
            {
                Family = family,
                User = user,
                Role = FamilyMembershipRole.Adult,
                Status = status,
                JoinedAtUtc = status == FamilyMembershipStatus.Active ? sNow.UtcDateTime : null
            };

            db.Participants.Add(participant);
            db.Users.Add(user);
            db.Families.Add(family);
            db.FamilyMemberships.Add(membership);
            await db.SaveChangesAsync();

            return new TestDatabase(
                connection,
                db,
                new FakeTimeProvider(sNow),
                userId,
                familyPublicId,
                participantPublicId);
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await mConnection.DisposeAsync();
        }
    }
}
