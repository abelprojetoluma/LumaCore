// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
using LumaCore.Data;
using LumaCore.Data.Entities;
using LumaCore.Data.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LumaCore.Data.Tests.Services;

public sealed class FamilyMembershipResolverTests
{
    [Fact]
    public async Task ResolveActiveMembershipAsync_ReturnsServerResolvedMembership()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<LumaCoreDbContext>().UseSqlite(connection).Options;
        await using var db = new LumaCoreDbContext(options);
        await db.Database.EnsureCreatedAsync();

        Guid accountPublicId = Guid.NewGuid();
        Guid familyPublicId = Guid.NewGuid();
        DateTime now = new(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        var participant = new ParticipantEntity
        {
            PublicId = Guid.NewGuid(),
            DisplayName = "Account",
            CreatedAtUtc = now
        };
        var user = new UserEntity
        {
            PublicId = accountPublicId,
            Participant = participant,
            CreatedAtUtc = now,
            Username = "family-test",
            UsernameNormalized = "FAMILY-TEST",
            PasswordHash = "test-hash"
        };
        var family = new FamilyEntity
        {
            PublicId = familyPublicId,
            Name = "Private family",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        db.Users.Add(user);
        db.Families.Add(family);
        await db.SaveChangesAsync();
        db.FamilyMemberships.Add(new FamilyMembershipEntity
        {
            FamilyId = family.Id,
            UserId = user.Id,
            Role = FamilyRole.Owner,
            Status = FamilyMembershipStatus.Active,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            ActivatedAtUtc = now
        });
        await db.SaveChangesAsync();

        var resolver = new FamilyMembershipResolver(db);
        FamilyMembershipContext? result = await resolver.ResolveActiveMembershipAsync(accountPublicId, familyPublicId);

        Assert.NotNull(result);
        Assert.Equal(accountPublicId, result.AccountPublicId);
        Assert.Equal(familyPublicId, result.FamilyPublicId);
        Assert.Equal(FamilyRole.Owner, result.Role);
        Assert.Equal(family.Id, result.InternalFamilyId);
    }

    [Fact]
    public async Task ResolveActiveMembershipAsync_DeniesSuspendedMembership()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<LumaCoreDbContext>().UseSqlite(connection).Options;
        await using var db = new LumaCoreDbContext(options);
        await db.Database.EnsureCreatedAsync();

        DateTime now = new(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        var participant = new ParticipantEntity { PublicId = Guid.NewGuid(), DisplayName = "Account", CreatedAtUtc = now };
        var user = new UserEntity
        {
            PublicId = Guid.NewGuid(), Participant = participant, CreatedAtUtc = now,
            Username = "suspended-test", UsernameNormalized = "SUSPENDED-TEST", PasswordHash = "test-hash"
        };
        var family = new FamilyEntity { PublicId = Guid.NewGuid(), Name = "Private family", CreatedAtUtc = now, UpdatedAtUtc = now };
        db.Users.Add(user);
        db.Families.Add(family);
        await db.SaveChangesAsync();
        db.FamilyMemberships.Add(new FamilyMembershipEntity
        {
            FamilyId = family.Id, UserId = user.Id, Role = FamilyRole.Member,
            Status = FamilyMembershipStatus.Suspended, CreatedAtUtc = now, UpdatedAtUtc = now
        });
        await db.SaveChangesAsync();

        var resolver = new FamilyMembershipResolver(db);
        FamilyMembershipContext? result = await resolver.ResolveActiveMembershipAsync(user.PublicId, family.PublicId);

        Assert.Null(result);
    }
}
