// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Definitions;

namespace LumaCore.Data.Entities;

/// <summary>
/// Explicit, revocable association between one family and its authoritative Universe world.
/// </summary>
public sealed class FamilyWorldBindingEntity
{
	/// <summary>Database-generated primary key.</summary>
	public long Id { get; set; }

	/// <summary>Family that owns this binding.</summary>
	public FamilyId FamilyId { get; set; }

	/// <summary>Family navigation.</summary>
	public FamilyEntity? Family { get; set; }

	/// <summary>Canonical world identifier understood by the Luma.AI world store.</summary>
	public string WorldId { get; set; } = string.Empty;

	/// <summary>UTC creation timestamp.</summary>
	public DateTime CreatedAtUtc { get; set; }

	/// <summary>UTC revocation timestamp; null while the binding is active.</summary>
	public DateTime? RevokedAtUtc { get; set; }

	/// <summary>Approval audit records retained for this binding.</summary>
	public ICollection<UniverseCommandApprovalEntity> Approvals { get; set; } = [];
}
