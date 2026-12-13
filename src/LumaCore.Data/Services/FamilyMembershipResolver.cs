// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
using Microsoft.EntityFrameworkCore;

namespace LumaCore.Data.Services;

/// <summary>Database-backed resolver. All authorization data is obtained server-side.</summary>
public sealed class FamilyMembershipResolver : IFamilyMembershipResolver
{
    private readonly LumaCoreDbContext mDbContext;

    /// <summary>Creates the resolver.</summary>
    public FamilyMembershipResolver(LumaCoreDbContext dbContext) =>
        mDbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));

    /// <inheritdoc/>
    public async Task<FamilyMembershipContext?> ResolveActiveMembershipAsync(
        Guid accountPublicId,
        Guid familyPublicId,
        CancellationToken cancellationToken = default)
    {
        if (accountPublicId == Guid.Empty || familyPublicId == Guid.Empty)
            return null;

        var matches = await (
            from membership in mDbContext.FamilyMemberships.AsNoTracking()
            join family in mDbContext.Families.AsNoTracking()
                on membership.FamilyId equals family.Id
            join user in mDbContext.Users.AsNoTracking()
                on membership.UserId equals user.Id
            where user.PublicId == accountPublicId
                && family.PublicId == familyPublicId
                && family.Status == Entities.FamilyStatus.Active
                && membership.Status == Entities.FamilyMembershipStatus.Active
            select new FamilyMembershipContext(
                membership.Id,
                family.Id,
                family.PublicId,
                user.PublicId,
                membership.Role))
            .Take(2)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Even with database uniqueness constraints, ambiguity must fail closed.
        return matches.Count == 1 ? matches[0] : null;
    }
}
