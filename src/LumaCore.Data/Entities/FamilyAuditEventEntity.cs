// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
namespace LumaCore.Data.Entities;

/// <summary>Append-only family audit record with immutable public-identity snapshots.</summary>
public sealed class FamilyAuditEventEntity
{
    /// <summary>Internal database key.</summary>
    public long Id { get; set; }

    /// <summary>Internal family foreign key.</summary>
    public long FamilyId { get; set; }

    /// <summary>Opaque family identifier captured when the event was written.</summary>
    public Guid FamilyPublicId { get; set; }

    /// <summary>Opaque account identifier of the actor, captured at event time.</summary>
    public Guid ActorAccountPublicId { get; set; }

    /// <summary>Optional opaque account identifier of the target, captured at event time.</summary>
    public Guid? TargetAccountPublicId { get; set; }

    /// <summary>Stable machine-readable event name.</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>Optional structured event details; must not contain credentials or tokens.</summary>
    public string? DetailsJson { get; set; }

    /// <summary>UTC event timestamp.</summary>
    public DateTime OccurredAtUtc { get; set; }

    /// <summary>Family navigation.</summary>
    public FamilyEntity Family { get; set; } = null!;
}
