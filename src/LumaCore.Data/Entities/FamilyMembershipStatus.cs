// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
namespace LumaCore.Data.Entities;

/// <summary>Lifecycle state of a family membership.</summary>
public enum FamilyMembershipStatus
{
    Invited = 1,
    Active = 2,
    Suspended = 3,
    Revoked = 4
}
