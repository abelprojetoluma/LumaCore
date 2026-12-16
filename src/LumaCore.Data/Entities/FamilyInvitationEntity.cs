// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Definitions;

namespace LumaCore.Data.Entities;

/// <summary>
/// A single-use invitation bound to one persisted user and one family membership.
/// Only the SHA-256 digest of the bearer token is persisted.
/// </summary>
public sealed class FamilyInvitationEntity
{
	/// <summary>Database-generated primary key.</summary>
	public long Id { get; set; }

	/// <summary>Family whose membership is being activated.</summary>
	public FamilyId FamilyId { get; set; }

	/// <summary>Invited account.</summary>
	public UserId UserId { get; set; }

	/// <summary>Persisted identity subject of the host who issued the invitation.</summary>
	public string IssuedBySubject { get; set; } = string.Empty;

	/// <summary>Canonical uppercase hexadecimal SHA-256 digest of the invitation token.</summary>
	public string TokenDigest { get; set; } = string.Empty;

	/// <summary>UTC creation time.</summary>
	public DateTime CreatedAtUtc { get; set; }

	/// <summary>UTC expiry time.</summary>
	public DateTime ExpiresAtUtc { get; set; }

	/// <summary>UTC consumption time; null until a successful acceptance.</summary>
	public DateTime? ConsumedAtUtc { get; set; }

	/// <summary>UTC revocation time; null while the invitation remains eligible.</summary>
	public DateTime? RevokedAtUtc { get; set; }
}
