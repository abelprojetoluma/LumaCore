// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Globalization;
using System.Security.Claims;

using LumaCore.Api.Features.Auth;
using LumaCore.Api.Features.Families;
using LumaCore.Api.Features.UserManagement;
using LumaCore.Core.Cryptography;
using LumaCore.Data;
using LumaCore.Data.Entities;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using Xunit;

namespace LumaCore.Api.Tests.Features.Families;

/// <summary>
/// Exercises persisted credential identity through the family-context boundary.
/// </summary>
public sealed class PersistentLoginFamilyContextIntegrationTests
{
    private static readonly DateTimeOffset sNow =
        new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task PersistentLogin_SubjectResolvesToCanonicalActiveFamilyParticipant()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new LumaCoreDbContext(options);
        await db.Database.EnsureCreatedAsync();

        Guid familyPublicId = Guid.NewGuid();
        Guid participantPublicId = Guid.NewGuid();

        var participant = new ParticipantEntity
        {
            Id = new ParticipantId(11),
            PublicId = participantPublicId,
            DisplayName = "Persisted member",
            CreatedAtUtc = sNow.UtcDateTime
        };

        var passwordHasher = new Pbkdf2PasswordHasher(
            new PasswordHashingOptions { Iterations = PasswordHashingOptions.MinAllowedIterations });

        var user = new UserEntity
        {
            Id = new UserId(21),
            ParticipantId = participant.Id,
            Participant = participant,
            Username = "Family.Member",
            UsernameNormalized = "FAMILY.MEMBER",
            PasswordHash = passwordHasher.Hash("correct horse battery staple"),
            CreatedAtUtc = sNow.UtcDateTime
        };

        var family = new FamilyEntity
        {
            Id = new FamilyId(31),
            PublicId = familyPublicId,
            Name = "Integration Test Family",
            CreatedAtUtc = sNow.UtcDateTime
        };

        var membership = new FamilyMembershipEntity
        {
            FamilyId = family.Id,
            Family = family,
            UserId = user.Id,
            User = user,
            Role = FamilyMembershipRole.Member,
            Status = FamilyMembershipStatus.Active,
            JoinedAtUtc = sNow.UtcDateTime
        };

        db.Participants.Add(participant);
        db.Users.Add(user);
        db.Families.Add(family);
        db.FamilyMemberships.Add(membership);
        await db.SaveChangesAsync();

        var timeProvider = new FixedTimeProvider(sNow);
        var authentication = new PersistentUserAuthenticationService(db, passwordHasher, timeProvider);

        AuthenticatedUser? rejected = await authentication.AuthenticateAsync(
            "family.member",
            "incorrect password");

        Assert.Null(rejected);
        Assert.Null((await db.Users.SingleAsync()).LastLoginAtUtc);

        AuthenticatedUser? authenticated = await authentication.AuthenticateAsync(
            "family.member",
            "correct horse battery staple");

        Assert.NotNull(authenticated);
        Assert.Equal("21", authenticated.Subject);
        Assert.Equal("Family.Member", authenticated.Username);
        Assert.Equal(sNow.UtcDateTime, (await db.Users.SingleAsync()).LastLoginAtUtc);

        // The login endpoint places AuthenticatedUser.Subject into JWT sub.
        // Feed that exact subject into the same resolver used by authenticated API requests.
        string tokenId = Guid.NewGuid().ToString("N");
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("sub", authenticated.Subject),
            new Claim("jti", tokenId),
            new Claim("exp", sNow.AddMinutes(30).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture))
        ], "Bearer"));

        var resolver = new LumaFamilyContextResolver(
            db,
            new NonRevokedTokenService(),
            timeProvider);

        LumaFamilyContext? context = await resolver.ResolveAsync(principal, familyPublicId);

        Assert.NotNull(context);
        Assert.Equal(familyPublicId, context.FamilyId);
        Assert.Equal(participantPublicId, context.ParticipantId);
        Assert.Equal(tokenId, context.TokenId);
        Assert.Equal(sNow.AddMinutes(30), context.ExpiresAtUtc);
        Assert.True(await resolver.IsStillAuthorizedAsync(context));

        // Deactivating membership must invalidate an already-issued conversation context.
        membership.Status = FamilyMembershipStatus.Suspended;
        await db.SaveChangesAsync();

        Assert.False(await resolver.IsStillAuthorizedAsync(context));
    }

    private sealed class NonRevokedTokenService : ITokenRevocationService
    {
        public Task<bool> RevokeAsync(
            string jti,
            DateTime expiresAtUtc,
            string subject,
            string reason,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(true);
        }

        public Task<bool> IsRevokedAsync(
            string jti,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(false);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
