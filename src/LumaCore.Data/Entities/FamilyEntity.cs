// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
namespace LumaCore.Data.Entities;

/// <summary>A private family boundary that groups accounts and their authorized memberships.</summary>
public sealed class FamilyEntity
{
    /// <summary>Internal database key; never expose it to clients.</summary>
    public long Id { get; set; }

    /// <summary>Stable opaque identifier used by trusted server-side integrations.</summary>
    public Guid PublicId { get; set; } = Guid.NewGuid();

    /// <summary>Human-readable family label.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Current lifecycle state.</summary>
    public FamilyStatus Status { get; set; } = FamilyStatus.Active;

    /// <summary>UTC creation timestamp.</summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>UTC timestamp of the most recent lifecycle change.</summary>
    public DateTime UpdatedAtUtc { get; set; }

    /// <summary>Memberships belonging to this family.</summary>
    public ICollection<FamilyMembershipEntity> Memberships { get; set; } = [];

    /// <summary>Append-only audit events for this family.</summary>
    public ICollection<FamilyAuditEventEntity> AuditEvents { get; set; } = [];
}
