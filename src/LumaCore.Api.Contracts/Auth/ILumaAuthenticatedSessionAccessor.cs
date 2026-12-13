// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
namespace LumaCore.Api.Contracts.Auth;

/// <summary>Validated server-side session contract shared with trusted host adapters.</summary>
public interface ILumaAuthenticatedSessionAccessor
{
    /// <summary>Gets the current validated session, or null when no valid session exists.</summary>
    ValueTask<LumaAuthenticatedSession?> GetCurrentAsync(CancellationToken cancellationToken = default);
}
