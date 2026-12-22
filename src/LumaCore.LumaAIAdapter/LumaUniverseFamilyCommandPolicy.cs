// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
using Luma.AI.Core.Contracts;
using Luma.AI.Core.Models.Universe;
using LumaCore.FamilyContracts;

namespace LumaCore.LumaAIAdapter;

/// <summary>
/// Request-scoped safety boundary between persisted LumaCore family membership and
/// Luma.AI Universe commands. This initial policy never commits a world mutation:
/// authorized requests are held for explicit family approval until an approval workflow exists.
/// </summary>
/// <remarks>
/// The host must authenticate the request, resolve the active persisted family-world binding,
/// and pass its canonical WorldId before constructing this policy. Register it per request/operation,
/// never as a singleton. ActorId is the canonical ParticipantId from trusted family context.
/// </remarks>
public sealed class LumaUniverseFamilyCommandPolicy : IUniverseCommandPolicy
{
    private readonly LumaFamilyContext _familyContext;
    private readonly string _worldId;
    private readonly ILumaFamilyContextResolver _resolver;
    private readonly TimeProvider _clock;

    public LumaUniverseFamilyCommandPolicy(
        LumaFamilyContext familyContext,
        string worldId,
        ILumaFamilyContextResolver resolver,
        TimeProvider? timeProvider = null)
    {
        _familyContext = familyContext ?? throw new ArgumentNullException(nameof(familyContext));
        _worldId = string.IsNullOrWhiteSpace(worldId)
            ? throw new ArgumentException("A resolved family world identifier is required.", nameof(worldId))
            : worldId.Trim();
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        _clock = timeProvider ?? TimeProvider.System;
    }

    public async Task<LumaWorldCommandDecision> EvaluateAsync(
        LumaWorldSnapshot currentSnapshot,
        LumaWorldCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(currentSnapshot);
        ArgumentNullException.ThrowIfNull(command);
        cancellationToken.ThrowIfCancellationRequested();

        if (!string.Equals(currentSnapshot.WorldId, _worldId, StringComparison.Ordinal) ||
            !string.Equals(command.WorldId, _worldId, StringComparison.Ordinal) ||
            !string.Equals(
                command.ActorId,
                _familyContext.ParticipantId.ToString("D"),
                StringComparison.OrdinalIgnoreCase))
        {
            return new LumaWorldCommandDecision(
                LumaWorldCommandStatus.Rejected,
                ReasonCode: "family_scope_mismatch");
        }

        // A command proposed against an older/newer snapshot must not be approved.
        if (command.ExpectedWorldVersion != currentSnapshot.Version)
        {
            return new LumaWorldCommandDecision(
                LumaWorldCommandStatus.Rejected,
                ReasonCode: "world_version_mismatch");
        }

        if (_clock.GetUtcNow() >= _familyContext.ExpiresAtUtc)
        {
            return new LumaWorldCommandDecision(
                LumaWorldCommandStatus.Rejected,
                ReasonCode: "family_context_expired");
        }

        var stillAuthorized = await _resolver.IsStillAuthorizedAsync(
            _familyContext,
            cancellationToken).ConfigureAwait(false);

        if (!stillAuthorized)
        {
            return new LumaWorldCommandDecision(
                LumaWorldCommandStatus.Rejected,
                ReasonCode: "family_membership_revoked");
        }

        // No role/approval workflow exists yet. Fail closed: do not return Applied
        // and do not provide a next state until an explicit approval service is integrated.
        return new LumaWorldCommandDecision(
            LumaWorldCommandStatus.PendingApproval,
            ReasonCode: "family_approval_required");
    }
}