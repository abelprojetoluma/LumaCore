// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Definitions;

namespace LumaCore.Data.Entities;

/// <summary>Lifecycle state of a durable, single-use Universe command approval.</summary>
public enum UniverseCommandApprovalStatus
{
	/// <summary>Awaiting a different eligible family member's decision.</summary>
	Pending = 0,
	/// <summary>Approved but not yet executed.</summary>
	Approved = 1,
	/// <summary>Explicitly rejected.</summary>
	Rejected = 2,
	/// <summary>Approval window elapsed before execution.</summary>
	Expired = 3,
	/// <summary>Approval was atomically consumed by one execution attempt.</summary>
	Consumed = 4,
	/// <summary>Approval was explicitly revoked.</summary>
	Revoked = 5
}

/// <summary>
/// Durable approval for one exact command proposal, bound to a family, world, and expected world version.
/// </summary>
public sealed class UniverseCommandApprovalEntity
{
	/// <summary>Database-generated primary key.</summary>
	public long Id { get; set; }

	/// <summary>Family boundary repeated to enforce composite foreign-key consistency.</summary>
	public FamilyId FamilyId { get; set; }

	/// <summary>Family-world binding foreign key.</summary>
	public long FamilyWorldBindingId { get; set; }

	/// <summary>Binding navigation.</summary>
	public FamilyWorldBindingEntity? FamilyWorldBinding { get; set; }

	/// <summary>Stable command identifier used for replay detection.</summary>
	public string CommandId { get; set; } = string.Empty;

	/// <summary>SHA-256 fingerprint of the canonical command proposal.</summary>
	public string CommandFingerprint { get; set; } = string.Empty;

	/// <summary>Trusted family member who requested the command.</summary>
	public UserId RequesterUserId { get; set; }

	/// <summary>Trusted, distinct family member who decided the request.</summary>
	public UserId? ApproverUserId { get; set; }

	/// <summary>World version against which the proposal was reviewed.</summary>
	public long ExpectedWorldVersion { get; set; }

	/// <summary>Current approval lifecycle state.</summary>
	public UniverseCommandApprovalStatus Status { get; set; }

	/// <summary>UTC creation timestamp.</summary>
	public DateTime CreatedAtUtc { get; set; }

	/// <summary>UTC expiry timestamp.</summary>
	public DateTime ExpiresAtUtc { get; set; }

	/// <summary>UTC decision timestamp, if decided.</summary>
	public DateTime? DecidedAtUtc { get; set; }

	/// <summary>UTC consumption timestamp, if consumed.</summary>
	public DateTime? ConsumedAtUtc { get; set; }

	/// <summary>Optional bounded, non-secret decision reason.</summary>
	public string? DecisionReason { get; set; }

	/// <summary>Optimistic concurrency token incremented on every state transition.</summary>
	public long Revision { get; set; }
}
