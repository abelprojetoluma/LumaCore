// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Security.Claims;

using LumaCore.Api.Features.Universe;
using LumaCore.Data;
using LumaCore.Data.Entities;
using LumaCore.Definitions;

using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using Xunit;

namespace LumaCore.Api.Tests.Features.Universe;

[Trait("Category", "Universe")]
public sealed class PersistedObservatoryReadAccessPolicyTests
{
    [Theory]
    [InlineData("admin", false)]
    [InlineData("user", false)]
    [InlineData("multiverse_observer", true)]
    public async Task EnsureReadAccessAsync_RequiresDedicatedPersistedObserverRole(
        string roleName,
        bool expectedAllowed)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new LumaCoreDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var participant = new ParticipantEntity
        {
            PublicId = Guid.NewGuid(),
            DisplayName = "Observatory policy test",
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Participants.Add(participant);
        await db.SaveChangesAsync();

        var user = new UserEntity
        {
            Participant = participant,
            Username = "ObservatoryPolicyUser",
            UsernameNormalized = "OBSERVATORYPOLICYUSER",
            PasswordHash = "not-used-by-this-test",
            CreatedAtUtc = DateTime.UtcNow
        };
        var role = new RoleEntity
        {
            PublicId = Guid.NewGuid(),
            Name = roleName,
            Description = "Test role",
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Users.Add(user);
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        db.UserRoles.Add(new UserRoleEntity
        {
            UserId = user.Id,
            RoleId = role.Id,
            User = user,
            Role = role,
            AssignedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var context = new DefaultHttpContext();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", user.Id.Value.ToString(CultureInfo.InvariantCulture)),
            new Claim("role", "multiverse_observer")],
            "test-authentication"));
        var accessor = new HttpContextAccessor { HttpContext = context };
        var policy = new PersistedObservatoryReadAccessPolicy(accessor, db);

        if (expectedAllowed)
        {
            await policy.EnsureReadAccessAsync();
        }
        else
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => policy.EnsureReadAccessAsync());
        }
    }

    [Fact]
    public async Task EnsureReadAccessAsync_RevokingPersistedRoleDeniesNextRequest()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new LumaCoreDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var participant = new ParticipantEntity
        {
            PublicId = Guid.NewGuid(),
            DisplayName = "Observatory revocation test",
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Participants.Add(participant);
        await db.SaveChangesAsync();

        var user = new UserEntity
        {
            Participant = participant,
            Username = "ObservatoryRevocationUser",
            UsernameNormalized = "OBSERVATORYREVOCATIONUSER",
            PasswordHash = "not-used-by-this-test",
            CreatedAtUtc = DateTime.UtcNow
        };
        var role = new RoleEntity
        {
            PublicId = Guid.NewGuid(),
            Name = RoleDefinitions.MultiverseObserver.Name,
            Description = "Test observer role",
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Users.Add(user);
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        var assignment = new UserRoleEntity
        {
            UserId = user.Id,
            RoleId = role.Id,
            User = user,
            Role = role,
            AssignedAtUtc = DateTime.UtcNow
        };
        db.UserRoles.Add(assignment);
        await db.SaveChangesAsync();

        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("sub", user.Id.Value.ToString(CultureInfo.InvariantCulture))],
                "test-authentication"))
        };
        var policy = new PersistedObservatoryReadAccessPolicy(
            new HttpContextAccessor { HttpContext = context },
            db);

        await policy.EnsureReadAccessAsync();

        db.UserRoles.Remove(assignment);
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => policy.EnsureReadAccessAsync());
    }

    [Fact]
    public async Task EnsureReadAccessAsync_RejectsAnonymousMalformedSubjectAndCanceledRequest()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new LumaCoreDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext()
        };
        var policy = new PersistedObservatoryReadAccessPolicy(accessor, db);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => policy.EnsureReadAccessAsync());

        accessor.HttpContext!.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", "not-a-user-id")],
            "test-authentication"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => policy.EnsureReadAccessAsync());

        accessor.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", "1")],
            "test-authentication"));
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => policy.EnsureReadAccessAsync(canceled.Token));
    }
}
