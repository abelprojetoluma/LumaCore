// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

namespace LumaCore.Data.Entities;

/// <summary>Represents a persistent family boundary for identity and authorization.</summary>
public class FamilyEntity
{
	/// <summary>Internal database identifier.</summary>
	public FamilyId Id { get; set; }

	/// <summary>Stable public identifier; never used as proof of authorization.</summary>
	public Guid PublicId { get; set; }

	/// <summary>Human-readable family name.</summary>
	public string Name { get; set; } = string.Empty;

	/// <summary>UTC creation timestamp.</summary>
	public DateTime CreatedAtUtc { get; set; }

	/// <summary>Memberships belonging to this family.</summary>
	public ICollection<FamilyMembershipEntity> Memberships { get; set; } = [];
}
