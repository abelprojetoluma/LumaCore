// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

namespace LumaCore.Api.Features.UserManagement;

/// <summary>
/// Represents a successfully authenticated account.
/// </summary>
/// <param name="Subject">Stable identity used as the JWT subject. For database accounts this is the immutable UserId.</param>
/// <param name="Username">Canonical username used for display and the name claim.</param>
/// <param name="Roles">Roles resolved from the account's persistent assignments.</param>
sealed record AuthenticatedUser(string Subject, string Username, IReadOnlyList<string> Roles);
