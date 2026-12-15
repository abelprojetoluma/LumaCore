// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

namespace LumaCore.Data.Entities;

/// <summary>
/// Represents a family tenant. Its public GUID is safe to use as a resource selector,
/// but never grants access without an active FamilyMembershipEntity.
/// </summary>
public sealed class FamilyEntity
{
    /// <summary>Stable public family identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>Human-readable family name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>UTC creation timestamp.</summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>Membership records belonging to this family.</summary>
    public ICollection<FamilyMembershipEntity> Memberships { get; set; } = [];
}
