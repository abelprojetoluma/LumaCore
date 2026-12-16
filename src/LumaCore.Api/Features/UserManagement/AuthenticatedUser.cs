// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

namespace LumaCore.Api.Features.UserManagement;

/// <summary>
/// Represents a successfully authenticated account. The stable subject is used for JWT identity;
/// the username is display and lookup data and may change independently.
/// </summary>
sealed record AuthenticatedUser(string Subject, string Username, IReadOnlyList<string> Roles)
{
	/// <summary>Compatibility constructor for isolated bootstrap/test identities.</summary>
	public AuthenticatedUser(string username, IReadOnlyList<string> roles)
		: this(username, username, roles)
	{
	}
}
