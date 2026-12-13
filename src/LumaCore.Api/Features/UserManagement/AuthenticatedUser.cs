// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

namespace LumaCore.Api.Features.UserManagement;

/// <summary>Identity data returned after persistent credential verification.</summary>
/// <param name="Subject">Stable account identifier used as JWT sub.</param>
/// <param name="Username">Canonical display/login name; mutable and never used as the subject.</param>
/// <param name="Roles">Current persistent application roles.</param>
sealed record AuthenticatedUser(string Subject, string Username, IReadOnlyList<string> Roles);
