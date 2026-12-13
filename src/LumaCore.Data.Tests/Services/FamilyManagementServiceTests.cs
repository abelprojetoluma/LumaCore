// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
using LumaCore.Data;
using LumaCore.Data.Entities;
using LumaCore.Data.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace LumaCore.Data.Tests.Services;

public sealed class FamilyManagementServiceTests
{
    [Fact]
    public async Task FamilyLifecycle_CreatesOwner_InvitesAcceptsAndTransfersOwnership()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<LumaCoreDbContext>().UseSqlite(connection).Options;
        await using var db = new LumaCoreDbContext(options);
        await db.Database.EnsureCreatedAsync();

        DateTime now = new(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        var owner = CreateUser("owner-one", now);
        var member = CreateUser("member-two", now);
        db.Users.AddRange(owner, member);
        await db.SaveChangesAsync();

        var clock = new FakeTimeProvider(new DateTimeOffset(now));
        var service = new FamilyManagementService(db, clock);
        Guid familyPublicId = await service.CreateFamilyAsync(owner.PublicId, "Private family");

        Assert.True(await service.InviteMemberAsync(familyPublicId, owner.PublicId, member.PublicId));
        Assert.True(await service.AcceptInvitationAsync(familyPublicId, member.PublicId));
        Assert.True(await service.TransferOwnershipAsync(familyPublicId, owner.PublicId, member.PublicId));

        var memberships = await db.FamilyMemberships
            .Include(m => m.User)
            .Where(m => m.Family.PublicId == familyPublicId)
            .ToListAsync();

        Assert.Equal(2, memberships.Count);
        Assert.Equal(FamilyRole.Administrator, memberships.Single(m => m.User.PublicId == owner.PublicId).Role);
        Assert.Equal(FamilyRole.Owner, memberships.Single(m => m.User.PublicId == member.PublicId).Role);
        Assert.All(memberships, m => Assert.Equal(FamilyMembershipStatus.Active, m.Status));
        Assert.Equal(4, await db.FamilyAuditEvents.CountAsync());
    }

    [Fact]
    public async Task FamilyLifecycle_AdministratorCannotRevokeAnotherAdministrator()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<LumaCoreDbContext>().UseSqlite(connection).Options;
        await using var db = new LumaCoreDbContext(options);
        await db.Database.EnsureCreatedAsync();

        DateTime now = new(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        var owner = CreateUser("owner-one", now);
        var admin = CreateUser("admin-two", now);
        var otherAdmin = CreateUser("admin-three", now);
        db.Users.AddRange(owner, admin, otherAdmin);
        await db.SaveChangesAsync();

        var service = new FamilyManagementService(db, new FakeTimeProvider(new DateTimeOffset(now)));
        Guid familyPublicId = await service.CreateFamilyAsync(owner.PublicId, "Private family");
        Assert.True(await service.InviteMemberAsync(familyPublicId, owner.PublicId, admin.PublicId));
        Assert.True(await service.AcceptInvitationAsync(familyPublicId, admin.PublicId));

        var adminMembership = await db.FamilyMemberships.SingleAsync(m => m.UserId == admin.Id);
        adminMembership.Role = FamilyRole.Administrator;
        await db.SaveChangesAsync();

        Assert.True(await service.InviteMemberAsync(familyPublicId, owner.PublicId, otherAdmin.PublicId));
        Assert.True(await service.AcceptInvitationAsync(familyPublicId, otherAdmin.PublicId));
        var otherMembership = await db.FamilyMemberships.SingleAsync(m => m.UserId == otherAdmin.Id);
        otherMembership.Role = FamilyRole.Administrator;
        await db.SaveChangesAsync();

        Assert.False(await service.RevokeMemberAsync(familyPublicId, admin.PublicId, otherAdmin.PublicId));
        Assert.Equal(FamilyMembershipStatus.Active, otherMembership.Status);
    }

    [Fact]
    public async Task ReinvitingRevokedMember_ReusesTheExistingMembershipRecord()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<LumaCoreDbContext>().UseSqlite(connection).Options;
        await using var db = new LumaCoreDbContext(options);
        await db.Database.EnsureCreatedAsync();

        DateTime now = new(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        var owner = CreateUser("owner-reinvite", now);
        var member = CreateUser("member-reinvite", now);
        db.Users.AddRange(owner, member);
        await db.SaveChangesAsync();

        var service = new FamilyManagementService(db, new FakeTimeProvider(new DateTimeOffset(now)));
        Guid familyId = await service.CreateFamilyAsync(owner.PublicId, "Reinvite family");
        Assert.True(await service.InviteMemberAsync(familyId, owner.PublicId, member.PublicId));
        Assert.True(await service.AcceptInvitationAsync(familyId, member.PublicId));
        Assert.True(await service.RevokeMemberAsync(familyId, owner.PublicId, member.PublicId));

        var original = await db.FamilyMemberships.SingleAsync(m => m.UserId == member.Id);
        long originalId = original.Id;
        Assert.True(await service.InviteMemberAsync(familyId, owner.PublicId, member.PublicId));

        var reinvited = await db.FamilyMemberships.SingleAsync(m => m.UserId == member.Id);
        Assert.Equal(originalId, reinvited.Id);
        Assert.Equal(FamilyMembershipStatus.Invited, reinvited.Status);
        Assert.Null(reinvited.RevokedAtUtc);
    }

    [Fact]
    public async Task FamilyAuditEvents_CannotBeUpdatedOrDeleted()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<LumaCoreDbContext>().UseSqlite(connection).Options;
        await using var db = new LumaCoreDbContext(options);
        await db.Database.EnsureCreatedAsync();

        DateTime now = new(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        var owner = CreateUser("owner-audit", now);
        db.Users.Add(owner);
        await db.SaveChangesAsync();
        var service = new FamilyManagementService(db, new FakeTimeProvider(new DateTimeOffset(now)));
        await service.CreateFamilyAsync(owner.PublicId, "Audit family");

        var audit = await db.FamilyAuditEvents.SingleAsync();
        audit.EventType = "tampered";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());

        db.Entry(audit).State = EntityState.Detached;
        db.FamilyAuditEvents.Attach(audit);
        db.Entry(audit).State = EntityState.Deleted;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    private static UserEntity CreateUser(string username, DateTime now)
    {
        var participant = new ParticipantEntity
        {
            PublicId = Guid.NewGuid(),
            DisplayName = username,
            CreatedAtUtc = now
        };
        return new UserEntity
        {
            PublicId = Guid.NewGuid(),
            Participant = participant,
            CreatedAtUtc = now,
            Username = username,
            UsernameNormalized = username.ToUpperInvariant(),
            PasswordHash = "test-hash"
        };
    }
}
