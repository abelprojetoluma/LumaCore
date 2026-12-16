// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Security.Claims;

using LumaCore.Api.Features.Auth;
using LumaCore.Api.Features.Families;
using LumaCore.Data;
using LumaCore.Data.Entities;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace LumaCore.Api.Tests.Features.Families;

public sealed class LumaFamilyContextResolverTests
{
    private static readonly DateTimeOffset sNow =
        new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ResolveAsync_ReturnsCanonicalParticipantForActiveMembership()
    {
        await using TestDatabase database = await TestDatabase.CreateAsync();
        var revocation = new FakeTokenRevocationService();
        var resolver = new LumaFamilyContextResolver(database.Db, revocation, database.Clock);

        LumaFamilyContext? context = await resolver.ResolveAsync(
            CreatePrincipal("Family.Member"),
            database.FamilyId,
            "session-1",
            sNow.AddMinutes(10));

        Assert.NotNull(context);
        Assert.Equal(database.FamilyId.ToString("N"), context.FamilyId);
        Assert.Equal(database.ParticipantPublicId.ToString("N"), context.PrincipalId);
        Assert.Equal("session-1", context.SessionId);
    }

    [Fact]
    public async Task ResolveAsync_RejectsInactiveMembership()
    {
        await using TestDatabase database = await TestDatabase.CreateAsync(isActive: false);
        var resolver = new LumaFamilyContextResolver(
            database.Db,
            new FakeTokenRevocationService(),
            database.Clock);

        LumaFamilyContext? context = await resolver.ResolveAsync(
            CreatePrincipal("Family.Member"),
            database.FamilyId,
            "session-1",
            sNow.AddMinutes(10));

        Assert.Null(context);
    }

    [Fact]
    public async Task ResolveAsync_RejectsRevokedSession()
    {
        await using TestDatabase database = await TestDatabase.CreateAsync();
        var revocation = new FakeTokenRevocationService();
        revocation.RevokedSessions.Add("session-1");
        var resolver = new LumaFamilyContextResolver(database.Db, revocation, database.Clock);

        LumaFamilyContext? context = await resolver.ResolveAsync(
            CreatePrincipal("Family.Member"),
            database.FamilyId,
            "session-1",
            sNow.AddMinutes(10));

        Assert.Null(context);
    }

    [Fact]
    public async Task ResolveAsync_RejectsExpiredSession()
    {
        await using TestDatabase database = await TestDatabase.CreateAsync();
        var resolver = new LumaFamilyContextResolver(
            database.Db,
            new FakeTokenRevocationService(),
            database.Clock);

        LumaFamilyContext? context = await resolver.ResolveAsync(
            CreatePrincipal("Family.Member"),
            database.FamilyId,
            "session-1",
            sNow);

        Assert.Null(context);
    }

    [Fact]
    public async Task IsStillAuthorizedAsync_RejectsMembershipRevokedAfterResolution()
    {
        await using TestDatabase database = await TestDatabase.CreateAsync();
        var revocation = new FakeTokenRevocationService();
        var resolver = new LumaFamilyContextResolver(database.Db, revocation, database.Clock);

        LumaFamilyContext context = Assert.IsType<LumaFamilyContext>(
            await resolver.ResolveAsync(
                CreatePrincipal("Family.Member"),
                database.FamilyId,
                "session-1",
                sNow.AddMinutes(10)));

        FamilyMembershipEntity membership = await database.Db.FamilyMemberships.SingleAsync();
        membership.IsActive = false;
        membership.RevokedAtUtc = sNow.UtcDateTime;
        await database.Db.SaveChangesAsync();

        Assert.False(await resolver.IsStillAuthorizedAsync(context));
    }

    [Fact]
    public async Task IsStillAuthorizedAsync_RejectsSessionRevokedAfterResolution()
    {
        await using TestDatabase database = await TestDatabase.CreateAsync();
        var revocation = new FakeTokenRevocationService();
        var resolver = new LumaFamilyContextResolver(database.Db, revocation, database.Clock);

        LumaFamilyContext context = Assert.IsType<LumaFamilyContext>(
            await resolver.ResolveAsync(
                CreatePrincipal("Family.Member"),
                database.FamilyId,
                "session-1",
                sNow.AddMinutes(10)));

        revocation.RevokedSessions.Add("session-1");

        Assert.False(await resolver.IsStillAuthorizedAsync(context));
    }

    [Fact]
    public async Task IsStillAuthorizedAsync_RejectsExpiredContext()
    {
        await using TestDatabase database = await TestDatabase.CreateAsync();
        var resolver = new LumaFamilyContextResolver(
            database.Db,
            new FakeTokenRevocationService(),
            database.Clock);

        LumaFamilyContext context = Assert.IsType<LumaFamilyContext>(
            await resolver.ResolveAsync(
                CreatePrincipal("Family.Member"),
                database.FamilyId,
                "session-1",
                sNow.AddMinutes(1)));

        database.Clock.Advance(TimeSpan.FromMinutes(1));

        Assert.False(await resolver.IsStillAuthorizedAsync(context));
    }

    private static ClaimsPrincipal CreatePrincipal(string subject) =>
        new(new ClaimsIdentity([new Claim("sub", subject)], "Bearer"));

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

        public Task<bool> IsRevokedAsync(
            string jti,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(RevokedSessions.Contains(jti));
        }
    }

    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection mConnection;

        private TestDatabase(SqliteConnection connection, LumaCoreDbContext db, FakeTimeProvider clock,
            Guid familyId, Guid participantPublicId)
        {
            mConnection = connection;
            Db = db;
            Clock = clock;
            FamilyId = familyId;
            ParticipantPublicId = participantPublicId;
        }

        public LumaCoreDbContext Db { get; }
        public FakeTimeProvider Clock { get; }
        public Guid FamilyId { get; }
        public Guid ParticipantPublicId { get; }

        public static async Task<TestDatabase> CreateAsync(bool isActive = true)
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();

            var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
                .UseSqlite(connection)
                .Options;
            var db = new LumaCoreDbContext(options);
            await db.Database.EnsureCreatedAsync();

            Guid familyId = Guid.NewGuid();
            Guid participantPublicId = Guid.NewGuid();
            var participant = new ParticipantEntity
            {
                Id = new ParticipantId(11),
                PublicId = participantPublicId,
                DisplayName = "Family Member",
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
                Id = familyId,
                Name = "Test Family",
                CreatedAtUtc = sNow.UtcDateTime
            };
            var membership = new FamilyMembershipEntity
            {
                FamilyId = familyId,
                Family = family,
                UserId = user.Id,
                User = user,
                IsActive = isActive,
                JoinedAtUtc = sNow.UtcDateTime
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
                familyId,
                participantPublicId);
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await mConnection.DisposeAsync();
        }
    }
}
