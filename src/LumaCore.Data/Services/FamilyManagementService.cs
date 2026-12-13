// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
using LumaCore.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace LumaCore.Data.Services;

/// <summary>Transactional family lifecycle service with server-side authorization and audit writes.</summary>
public sealed class FamilyManagementService : IFamilyManagementService
{
    private readonly LumaCoreDbContext mDbContext;
    private readonly TimeProvider mTimeProvider;

    /// <summary>Creates the service.</summary>
    public FamilyManagementService(LumaCoreDbContext dbContext, TimeProvider timeProvider)
    {
        mDbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        mTimeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <inheritdoc/>
    public async Task<Guid> CreateFamilyAsync(Guid ownerAccountPublicId, string name, CancellationToken cancellationToken = default)
    {
        if (ownerAccountPublicId == Guid.Empty) throw new ArgumentException("A valid account identity is required.", nameof(ownerAccountPublicId));
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > LumaCore.Definitions.EntityLimits.FamilyNameMaxLength) throw new ArgumentException("Family name must contain 1–120 characters.", nameof(name));

        await using IDbContextTransaction tx = await mDbContext.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var owner = await mDbContext.Users.SingleOrDefaultAsync(u => u.PublicId == ownerAccountPublicId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The authenticated account does not exist.");
        DateTime now = mTimeProvider.GetUtcNow().UtcDateTime;
        var family = new FamilyEntity { PublicId = Guid.NewGuid(), Name = name.Trim(), CreatedAtUtc = now, UpdatedAtUtc = now };
        mDbContext.Families.Add(family);
        await mDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        mDbContext.FamilyMemberships.Add(new FamilyMembershipEntity
        {
            FamilyId = family.Id,
            UserId = owner.Id,
            Role = FamilyRole.Owner,
            Status = FamilyMembershipStatus.Active,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            ActivatedAtUtc = now
        });
        AddAudit(family, ownerAccountPublicId, ownerAccountPublicId, "family.created", now);
        await mDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
        return family.PublicId;
    }

    /// <inheritdoc/>
    public async Task<bool> InviteMemberAsync(Guid familyPublicId, Guid actorAccountPublicId, Guid targetAccountPublicId, CancellationToken cancellationToken = default)
    {
        if (familyPublicId == Guid.Empty || actorAccountPublicId == Guid.Empty || targetAccountPublicId == Guid.Empty || actorAccountPublicId == targetAccountPublicId)
            return false;

        await using IDbContextTransaction tx = await mDbContext.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var family = await mDbContext.Families.SingleOrDefaultAsync(f => f.PublicId == familyPublicId && f.Status == FamilyStatus.Active, cancellationToken).ConfigureAwait(false);
        var actor = family is null ? null : await ActiveMembershipAsync(family.Id, actorAccountPublicId, cancellationToken).ConfigureAwait(false);
        if (family is null || actor is null || (actor.Role != FamilyRole.Owner && actor.Role != FamilyRole.Administrator))
            return false;

        var target = await mDbContext.Users.SingleOrDefaultAsync(u => u.PublicId == targetAccountPublicId, cancellationToken).ConfigureAwait(false);
        if (target is null) return false;

        var membership = await mDbContext.FamilyMemberships.SingleOrDefaultAsync(m => m.FamilyId == family.Id && m.UserId == target.Id, cancellationToken).ConfigureAwait(false);
        DateTime now = mTimeProvider.GetUtcNow().UtcDateTime;
        if (membership is null)
        {
            membership = new FamilyMembershipEntity { FamilyId = family.Id, UserId = target.Id, CreatedAtUtc = now };
            mDbContext.FamilyMemberships.Add(membership);
        }
        else if (membership.Status != FamilyMembershipStatus.Revoked)
        {
            return false;
        }

        membership.Role = FamilyRole.Member;
        membership.Status = FamilyMembershipStatus.Invited;
        membership.InvitedAtUtc = now;
        membership.ActivatedAtUtc = null;
        membership.RevokedAtUtc = null;
        membership.InvitedByAccountPublicId = actorAccountPublicId;
        membership.UpdatedAtUtc = now;
        family.UpdatedAtUtc = now;
        AddAudit(family, actorAccountPublicId, targetAccountPublicId, "membership.invited", now);
        await mDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> AcceptInvitationAsync(Guid familyPublicId, Guid accountPublicId, CancellationToken cancellationToken = default)
    {
        if (familyPublicId == Guid.Empty || accountPublicId == Guid.Empty) return false;
        await using IDbContextTransaction tx = await mDbContext.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var family = await mDbContext.Families.SingleOrDefaultAsync(f => f.PublicId == familyPublicId && f.Status == FamilyStatus.Active, cancellationToken).ConfigureAwait(false);
        var user = await mDbContext.Users.SingleOrDefaultAsync(u => u.PublicId == accountPublicId, cancellationToken).ConfigureAwait(false);
        if (family is null || user is null) return false;
        var membership = await mDbContext.FamilyMemberships.SingleOrDefaultAsync(m => m.FamilyId == family.Id && m.UserId == user.Id, cancellationToken).ConfigureAwait(false);
        if (membership is null || membership.Status != FamilyMembershipStatus.Invited) return false;

        DateTime now = mTimeProvider.GetUtcNow().UtcDateTime;
        membership.Status = FamilyMembershipStatus.Active;
        membership.ActivatedAtUtc = now;
        membership.UpdatedAtUtc = now;
        family.UpdatedAtUtc = now;
        AddAudit(family, accountPublicId, accountPublicId, "membership.activated", now);
        await mDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> RevokeMemberAsync(Guid familyPublicId, Guid actorAccountPublicId, Guid targetAccountPublicId, CancellationToken cancellationToken = default)
    {
        if (familyPublicId == Guid.Empty || actorAccountPublicId == Guid.Empty || targetAccountPublicId == Guid.Empty || actorAccountPublicId == targetAccountPublicId)
            return false;
        await using IDbContextTransaction tx = await mDbContext.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var family = await mDbContext.Families.SingleOrDefaultAsync(f => f.PublicId == familyPublicId && f.Status == FamilyStatus.Active, cancellationToken).ConfigureAwait(false);
        var actor = family is null ? null : await ActiveMembershipAsync(family.Id, actorAccountPublicId, cancellationToken).ConfigureAwait(false);
        var target = family is null ? null : await (
            from membership in mDbContext.FamilyMemberships
            join user in mDbContext.Users on membership.UserId equals user.Id
            where membership.FamilyId == family.Id && user.PublicId == targetAccountPublicId
                && membership.Status != FamilyMembershipStatus.Revoked
            select membership).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (family is null || actor is null || target is null || actor.Role == FamilyRole.Member || target.Role == FamilyRole.Owner ||
            (actor.Role == FamilyRole.Administrator && target.Role != FamilyRole.Member))
            return false;

        DateTime now = mTimeProvider.GetUtcNow().UtcDateTime;
        target.Status = FamilyMembershipStatus.Revoked;
        target.RevokedAtUtc = now;
        target.UpdatedAtUtc = now;
        family.UpdatedAtUtc = now;
        AddAudit(family, actorAccountPublicId, targetAccountPublicId, "membership.revoked", now);
        await mDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> SuspendMemberAsync(Guid familyPublicId, Guid actorAccountPublicId, Guid targetAccountPublicId, CancellationToken cancellationToken = default)
    {
        if (familyPublicId == Guid.Empty || actorAccountPublicId == Guid.Empty || targetAccountPublicId == Guid.Empty || actorAccountPublicId == targetAccountPublicId)
            return false;
        await using IDbContextTransaction tx = await mDbContext.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var family = await mDbContext.Families.SingleOrDefaultAsync(f => f.PublicId == familyPublicId && f.Status == FamilyStatus.Active, cancellationToken).ConfigureAwait(false);
        var actor = family is null ? null : await ActiveMembershipAsync(family.Id, actorAccountPublicId, cancellationToken).ConfigureAwait(false);
        var target = family is null ? null : await ActiveMembershipAsync(family.Id, targetAccountPublicId, cancellationToken).ConfigureAwait(false);
        if (family is null || actor is null || target is null || actor.Role == FamilyRole.Member || target.Role == FamilyRole.Owner ||
            (actor.Role == FamilyRole.Administrator && target.Role != FamilyRole.Member))
            return false;

        DateTime now = mTimeProvider.GetUtcNow().UtcDateTime;
        target.Status = FamilyMembershipStatus.Suspended;
        target.UpdatedAtUtc = now;
        family.UpdatedAtUtc = now;
        AddAudit(family, actorAccountPublicId, targetAccountPublicId, "membership.suspended", now);
        await mDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> RestoreMemberAsync(Guid familyPublicId, Guid actorAccountPublicId, Guid targetAccountPublicId, CancellationToken cancellationToken = default)
    {
        if (familyPublicId == Guid.Empty || actorAccountPublicId == Guid.Empty || targetAccountPublicId == Guid.Empty || actorAccountPublicId == targetAccountPublicId)
            return false;
        await using IDbContextTransaction tx = await mDbContext.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var family = await mDbContext.Families.SingleOrDefaultAsync(f => f.PublicId == familyPublicId && f.Status == FamilyStatus.Active, cancellationToken).ConfigureAwait(false);
        var actor = family is null ? null : await ActiveMembershipAsync(family.Id, actorAccountPublicId, cancellationToken).ConfigureAwait(false);
        if (family is null || actor is null || actor.Role == FamilyRole.Member)
            return false;

        var target = await (from membership in mDbContext.FamilyMemberships
                            join user in mDbContext.Users on membership.UserId equals user.Id
                            where membership.FamilyId == family.Id && user.PublicId == targetAccountPublicId
                                && membership.Status == FamilyMembershipStatus.Suspended
                            select membership).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (target is null || (actor.Role == FamilyRole.Administrator && target.Role != FamilyRole.Member))
            return false;

        DateTime now = mTimeProvider.GetUtcNow().UtcDateTime;
        target.Status = FamilyMembershipStatus.Active;
        target.UpdatedAtUtc = now;
        family.UpdatedAtUtc = now;
        AddAudit(family, actorAccountPublicId, targetAccountPublicId, "membership.restored", now);
        await mDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> SetMemberRoleAsync(
        Guid familyPublicId,
        Guid ownerAccountPublicId,
        Guid targetAccountPublicId,
        FamilyRole newRole,
        CancellationToken cancellationToken = default)
    {
        if (familyPublicId == Guid.Empty || ownerAccountPublicId == Guid.Empty || targetAccountPublicId == Guid.Empty ||
            ownerAccountPublicId == targetAccountPublicId || newRole is not (FamilyRole.Administrator or FamilyRole.Member))
            return false;

        await using IDbContextTransaction tx = await mDbContext.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var family = await mDbContext.Families.SingleOrDefaultAsync(f => f.PublicId == familyPublicId && f.Status == FamilyStatus.Active, cancellationToken).ConfigureAwait(false);
        var owner = family is null ? null : await ActiveMembershipAsync(family.Id, ownerAccountPublicId, cancellationToken).ConfigureAwait(false);
        var target = family is null ? null : await ActiveMembershipAsync(family.Id, targetAccountPublicId, cancellationToken).ConfigureAwait(false);
        if (family is null || owner?.Role != FamilyRole.Owner || target is null || target.Role == FamilyRole.Owner || target.Role == newRole)
            return false;

        DateTime now = mTimeProvider.GetUtcNow().UtcDateTime;
        target.Role = newRole;
        target.UpdatedAtUtc = now;
        family.UpdatedAtUtc = now;
        AddAudit(family, ownerAccountPublicId, targetAccountPublicId, "membership.role_changed", now);
        await mDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> TransferOwnershipAsync(Guid familyPublicId, Guid currentOwnerAccountPublicId, Guid newOwnerAccountPublicId, CancellationToken cancellationToken = default)
    {
        if (familyPublicId == Guid.Empty || currentOwnerAccountPublicId == Guid.Empty || newOwnerAccountPublicId == Guid.Empty || currentOwnerAccountPublicId == newOwnerAccountPublicId)
            return false;
        await using IDbContextTransaction tx = await mDbContext.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var family = await mDbContext.Families.SingleOrDefaultAsync(f => f.PublicId == familyPublicId && f.Status == FamilyStatus.Active, cancellationToken).ConfigureAwait(false);
        var oldOwner = family is null ? null : await ActiveMembershipAsync(family.Id, currentOwnerAccountPublicId, cancellationToken).ConfigureAwait(false);
        var newOwner = family is null ? null : await ActiveMembershipAsync(family.Id, newOwnerAccountPublicId, cancellationToken).ConfigureAwait(false);
        if (family is null || oldOwner?.Role != FamilyRole.Owner || newOwner is null || newOwner.Role == FamilyRole.Owner)
            return false;

        DateTime now = mTimeProvider.GetUtcNow().UtcDateTime;
        // Free the filtered unique owner index before assigning the new owner, in one transaction.
        oldOwner.Role = FamilyRole.Administrator;
        oldOwner.UpdatedAtUtc = now;
        newOwner.Role = FamilyRole.Owner;
        newOwner.UpdatedAtUtc = now;
        family.UpdatedAtUtc = now;
        AddAudit(family, currentOwnerAccountPublicId, newOwnerAccountPublicId, "ownership.transferred", now);
        await mDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    private Task<FamilyMembershipEntity?> ActiveMembershipAsync(long familyId, Guid accountPublicId, CancellationToken cancellationToken) =>
        (from membership in mDbContext.FamilyMemberships
         join user in mDbContext.Users on membership.UserId equals user.Id
         where membership.FamilyId == familyId && user.PublicId == accountPublicId
             && membership.Status == FamilyMembershipStatus.Active
         select membership).SingleOrDefaultAsync(cancellationToken);

    private void AddAudit(FamilyEntity family, Guid actor, Guid? target, string eventType, DateTime now) =>
        mDbContext.FamilyAuditEvents.Add(new FamilyAuditEventEntity
        {
            FamilyId = family.Id,
            FamilyPublicId = family.PublicId,
            ActorAccountPublicId = actor,
            TargetAccountPublicId = target,
            EventType = eventType,
            OccurredAtUtc = now
        });
}
