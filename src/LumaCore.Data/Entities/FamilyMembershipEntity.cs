// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Definitions;

namespace LumaCore.Data.Entities;

/// <summary>
/// Records a user's explicit membership in a family. A family identifier is only a selector;
/// authorization requires a matching active membership row.
/// </summary>
public sealed class FamilyMembershipEntity
{
    /// <summary>Family tenant identifier.</summary>
    public Guid FamilyId { get; set; }

    /// <summary>Family navigation.</summary>
    public FamilyEntity? Family { get; set; }

    /// <summary>Authenticated account identifier.</summary>
    public UserId UserId { get; set; }

    /// <summary>User navigation.</summary>
    public UserEntity? User { get; set; }

    /// <summary>Whether this membership currently grants access.</summary>
    public bool IsActive { get; set; }

    /// <summary>UTC timestamp when membership was created.</summary>
    public DateTime JoinedAtUtc { get; set; }

    /// <summary>UTC timestamp when membership was revoked, if applicable.</summary>
    public DateTime? RevokedAtUtc { get; set; }
}
