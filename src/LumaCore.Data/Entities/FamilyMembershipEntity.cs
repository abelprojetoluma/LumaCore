// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

namespace LumaCore.Data.Entities;

/// <summary>Role granted to a user within one family.</summary>
public enum FamilyMembershipRole
{
	/// <summary>Owns and administers the family.</summary>
	Owner = 0,
	/// <summary>Adult member with delegated family permissions.</summary>
	Adult = 1,
	/// <summary>Standard family member.</summary>
	Member = 2
}

/// <summary>Lifecycle state of a family membership.</summary>
public enum FamilyMembershipStatus
{
	/// <summary>Invitation exists but has not been accepted.</summary>
	Invited = 0,
	/// <summary>Membership is active.</summary>
	Active = 1,
	/// <summary>Membership is temporarily disabled.</summary>
	Suspended = 2,
	/// <summary>Membership has been removed.</summary>
	Removed = 3
}

/// <summary>
/// Represents a user's authorization-bearing membership in a family.
/// Membership state and role must always be resolved by the server from the database.
/// </summary>
public class FamilyMembershipEntity
{
	/// <summary>Family foreign key and first part of the composite key.</summary>
	public FamilyId FamilyId { get; set; }

	/// <summary>Family navigation.</summary>
	public FamilyEntity? Family { get; set; }

	/// <summary>User foreign key and second part of the composite key.</summary>
	public UserId UserId { get; set; }

	/// <summary>User navigation.</summary>
	public UserEntity? User { get; set; }

	/// <summary>Authorization role inside this family.</summary>
	public FamilyMembershipRole Role { get; set; }

	/// <summary>Current membership lifecycle state.</summary>
	public FamilyMembershipStatus Status { get; set; }

	/// <summary>UTC timestamp when the invitation was created, if applicable.</summary>
	public DateTime? InvitedAtUtc { get; set; }

	/// <summary>UTC timestamp when membership became active, if applicable.</summary>
	public DateTime? JoinedAtUtc { get; set; }

	/// <summary>UTC timestamp when membership was suspended or removed, if applicable.</summary>
	public DateTime? EndedAtUtc { get; set; }
}
