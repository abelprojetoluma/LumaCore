// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
using LumaCore.Data.Entities;

namespace LumaCore.Data.Services;

/// <summary>Trusted server-side family lifecycle operations. Caller identity must come from a validated session.</summary>
public interface IFamilyManagementService
{
    /// <summary>Creates a family and its initial active owner atomically.</summary>
    Task<Guid> CreateFamilyAsync(Guid ownerAccountPublicId, string name, CancellationToken cancellationToken = default);

    /// <summary>Invites an account, reusing a revoked membership row when one exists.</summary>
    Task<bool> InviteMemberAsync(Guid familyPublicId, Guid actorAccountPublicId, Guid targetAccountPublicId, CancellationToken cancellationToken = default);

    /// <summary>Accepts the target account's own pending invitation.</summary>
    Task<bool> AcceptInvitationAsync(Guid familyPublicId, Guid accountPublicId, CancellationToken cancellationToken = default);

    /// <summary>Revokes a member while preserving the single active owner invariant.</summary>
    Task<bool> RevokeMemberAsync(Guid familyPublicId, Guid actorAccountPublicId, Guid targetAccountPublicId, CancellationToken cancellationToken = default);

    /// <summary>Suspends an active member without deleting its membership history.</summary>
    Task<bool> SuspendMemberAsync(Guid familyPublicId, Guid actorAccountPublicId, Guid targetAccountPublicId, CancellationToken cancellationToken = default);

    /// <summary>Reactivates a suspended member through an audited transition.</summary>
    Task<bool> RestoreMemberAsync(Guid familyPublicId, Guid actorAccountPublicId, Guid targetAccountPublicId, CancellationToken cancellationToken = default);

    /// <summary>Changes an active member between Member and Administrator; only the active owner may do this.</summary>
    Task<bool> SetMemberRoleAsync(Guid familyPublicId, Guid ownerAccountPublicId, Guid targetAccountPublicId, FamilyRole newRole, CancellationToken cancellationToken = default);

    /// <summary>Transfers ownership atomically to another active member.</summary>
    Task<bool> TransferOwnershipAsync(Guid familyPublicId, Guid currentOwnerAccountPublicId, Guid newOwnerAccountPublicId, CancellationToken cancellationToken = default);
}
