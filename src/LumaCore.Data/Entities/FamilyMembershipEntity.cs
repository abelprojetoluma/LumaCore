// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
using LumaCore.Definitions;

namespace LumaCore.Data.Entities;

/// <summary>One account's membership record in one family.</summary>
public sealed class FamilyMembershipEntity
{
    /// <summary>Internal database key.</summary>
    public long Id { get; set; }

    /// <summary>Internal family foreign key.</summary>
    public long FamilyId { get; set; }

    /// <summary>Internal account foreign key.</summary>
    public UserId UserId { get; set; }

    /// <summary>Current family role.</summary>
    public FamilyRole Role { get; set; } = FamilyRole.Member;

    /// <summary>Current membership lifecycle state.</summary>
    public FamilyMembershipStatus Status { get; set; } = FamilyMembershipStatus.Invited;

    /// <summary>UTC creation timestamp.</summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>UTC timestamp of the latest state or role change.</summary>
    public DateTime UpdatedAtUtc { get; set; }

    /// <summary>UTC invitation timestamp, when applicable.</summary>
    public DateTime? InvitedAtUtc { get; set; }

    /// <summary>UTC activation timestamp, when applicable.</summary>
    public DateTime? ActivatedAtUtc { get; set; }

    /// <summary>UTC revocation timestamp, when applicable.</summary>
    public DateTime? RevokedAtUtc { get; set; }

    /// <summary>Opaque account identifier snapshot of the inviter; not an authorization source.</summary>
    public Guid? InvitedByAccountPublicId { get; set; }

    /// <summary>Family navigation.</summary>
    public FamilyEntity Family { get; set; } = null!;

    /// <summary>Account navigation.</summary>
    public UserEntity User { get; set; } = null!;
}
