// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Api.Features.UserManagement;
using LumaCore.Core.Cryptography;
using LumaCore.Data;
using LumaCore.Data.Entities;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using Xunit;

namespace LumaCore.Api.Tests.Features.UserManagement;

public sealed class DatabaseUserAuthenticationServiceTests
{
    [Fact]
    public async Task AuthenticateAsync_ValidCredentials_ReturnsPersistedIdentityAndUpdatesLastLogin()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
            .UseSqlite(connection)
            .Options;

        var hasher = new Pbkdf2PasswordHasher(new PasswordHashingOptions { Iterations = 100_000 });
        var now = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

        await using (var setup = new LumaCoreDbContext(options))
        {
            await setup.Database.EnsureCreatedAsync();

            var participant = new ParticipantEntity
            {
                PublicId = Guid.NewGuid(),
                DisplayName = "Family member",
                CreatedAtUtc = now.UtcDateTime
            };
            var user = new UserEntity
            {
                Participant = participant,
                Username = "FamilyUser",
                UsernameNormalized = "FAMILYUSER",
                PasswordHash = hasher.Hash("correct horse battery staple".AsSpan()),
                CreatedAtUtc = now.UtcDateTime
            };
            var role = new RoleEntity
            {
                PublicId = Guid.NewGuid(),
                Name = "user",
                CreatedAtUtc = now.UtcDateTime
            };

            setup.Participants.Add(participant);
            setup.Users.Add(user);
            setup.Roles.Add(role);
            setup.UserRoles.Add(new UserRoleEntity
            {
                User = user,
                Role = role,
                AssignedAtUtc = now.UtcDateTime
            });
            await setup.SaveChangesAsync();
        }

        var timeProvider = new FixedTimeProvider(now);
        await using (var db = new LumaCoreDbContext(options))
        {
            var service = new DatabaseUserAuthenticationService(db, hasher, timeProvider);

            AuthenticatedUser? authenticated = await service.AuthenticateAsync(
                "  familyuser  ",
                "correct horse battery staple");

            Assert.NotNull(authenticated);
            Assert.Equal("FamilyUser", authenticated.Username);
            Assert.Equal(new[] { "user" }, authenticated.Roles);

            var persisted = await db.Users.SingleAsync();
            Assert.Equal(now.UtcDateTime, persisted.LastLoginAtUtc);
        }
    }

    [Fact]
    public async Task AuthenticateAsync_InvalidPassword_ReturnsNullAndDoesNotUpdateLastLogin()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
            .UseSqlite(connection)
            .Options;

        var hasher = new Pbkdf2PasswordHasher(new PasswordHashingOptions { Iterations = 100_000 });
        var now = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

        await using (var setup = new LumaCoreDbContext(options))
        {
            await setup.Database.EnsureCreatedAsync();
            setup.Participants.Add(new ParticipantEntity
            {
                PublicId = Guid.NewGuid(),
                DisplayName = "Family member",
                CreatedAtUtc = now.UtcDateTime,
                User = new UserEntity
                {
                    Username = "FamilyUser",
                    UsernameNormalized = "FAMILYUSER",
                    PasswordHash = hasher.Hash("correct password".AsSpan()),
                    CreatedAtUtc = now.UtcDateTime
                }
            });
            await setup.SaveChangesAsync();
        }

        await using var db = new LumaCoreDbContext(options);
        var service = new DatabaseUserAuthenticationService(db, hasher, new FixedTimeProvider(now));

        AuthenticatedUser? authenticated = await service.AuthenticateAsync("familyuser", "wrong password");

        Assert.Null(authenticated);
        Assert.Null(await db.Users.Select(user => user.LastLoginAtUtc).SingleAsync());
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
