// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
using Luma.AI.Core.Context;
using Luma.AI.Core.Contracts;
using Luma.AI.Core.Memory;
using Luma.AI.Core.Models;
// Contract-only dependency: this adapter does not reference the HTTP/API host.
using LumaCore.FamilyContracts;

namespace LumaCore.LumaAIAdapter;

/// <summary>
/// Bridges a context issued by LumaCore's persisted family resolver to Luma.AI.
/// Keep one instance per authenticated request/conversation; never register it as singleton.
/// </summary>
public sealed class LumaFamilyMemoryAuthorizationProvider : ILumaMemoryAuthorizationProvider
{
    private readonly LumaFamilyContext _familyContext;
    private readonly ILumaFamilyContextResolver _resolver;
    private readonly LumaExecutionContext _executionContext;
    private readonly TimeProvider _clock;

    public LumaFamilyMemoryAuthorizationProvider(
        LumaFamilyContext familyContext,
        ILumaFamilyContextResolver resolver,
        TimeProvider? timeProvider = null)
    {
        _familyContext = familyContext ?? throw new ArgumentNullException(nameof(familyContext));
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        _clock = timeProvider ?? TimeProvider.System;

        _executionContext = LumaExecutionContext.CreateAfterHostAuthorization(
            familyContext.FamilyId.ToString("D"),
            familyContext.ParticipantId.ToString("D"),
            familyContext.TokenId,
            familyContext.ExpiresAtUtc,
            deviceId: null);
    }

    public LumaExecutionContext ExecutionContext => _executionContext;

    public async ValueTask<bool> IsAuthorizedAsync(
        LumaExecutionContext context,
        LumaMemoryScope scope,
        LumaMemoryOperation operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(scope);
        cancellationToken.ThrowIfCancellationRequested();

        // The caller cannot substitute another family, participant, or JWT session.
        // Delete is deliberately excluded until the private-memory contract exposes a
        // corresponding deletion operation; authorization must match the public surface.
        if (!SameIdentity(context, _executionContext) ||
            !string.Equals(scope.FamilyId, _executionContext.FamilyId, StringComparison.Ordinal) ||
            scope.Kind != LumaMemoryScopeKind.PrivateConversation ||
            !string.Equals(scope.PrincipalId, _executionContext.PrincipalId, StringComparison.Ordinal) ||
            operation is not (LumaMemoryOperation.Read or LumaMemoryOperation.Append) ||
            !_executionContext.IsValidAt(_clock.GetUtcNow()))
        {
            return false;
        }

        // Re-check persisted membership and token revocation for every memory operation.
        return await _resolver.IsStillAuthorizedAsync(_familyContext, cancellationToken)
            .ConfigureAwait(false);
    }

    private static bool SameIdentity(LumaExecutionContext left, LumaExecutionContext right) =>
        string.Equals(left.FamilyId, right.FamilyId, StringComparison.Ordinal) &&
        string.Equals(left.PrincipalId, right.PrincipalId, StringComparison.Ordinal) &&
        string.Equals(left.SessionId, right.SessionId, StringComparison.Ordinal) &&
        string.Equals(left.DeviceId, right.DeviceId, StringComparison.Ordinal) &&
        left.ExpiresAt == right.ExpiresAt;
}

/// <summary>
/// Creates request-bound Luma.AI memory for a new server-selected conversation.
/// The identifier is generated inside this trusted host-side factory, never supplied by a client.
/// </summary>
public sealed class LumaFamilyConversationMemoryFactory
{
    private readonly ILumaScopedMemoryStore _store;
    private readonly ILumaFamilyContextResolver _resolver;
    private readonly TimeProvider _clock;

    public LumaFamilyConversationMemoryFactory(
        ILumaScopedMemoryStore store,
        ILumaFamilyContextResolver resolver,
        TimeProvider? timeProvider = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        _clock = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Creates private conversation memory with a fresh host-generated identifier.</summary>
    public ILumaConversationMemory Create(LumaFamilyContext familyContext)
    {
        ArgumentNullException.ThrowIfNull(familyContext);

        // Never accept a conversation identifier from the request/client.
        string serverGeneratedConversationId = Guid.NewGuid().ToString("N");
        var authorization = new LumaFamilyMemoryAuthorizationProvider(familyContext, _resolver, _clock);
        var scope = LumaMemoryScope.PrivateConversation(
            authorization.ExecutionContext,
            serverGeneratedConversationId);
        var access = new AuthorizedLumaMemoryAccess(
            _store,
            authorization.ExecutionContext,
            authorization,
            _clock);
        return new PrivateConversationMemory(access, scope);
    }

    private sealed class PrivateConversationMemory : ILumaConversationMemory
    {
        private readonly AuthorizedLumaMemoryAccess _access;
        private readonly LumaMemoryScope _scope;

        public PrivateConversationMemory(AuthorizedLumaMemoryAccess access, LumaMemoryScope scope)
        {
            _access = access;
            _scope = scope;
        }

        public Task AppendAsync(LumaMessage message, CancellationToken cancellationToken = default) =>
            _access.AppendAsync(_scope, message, cancellationToken);

        public Task<IReadOnlyList<LumaMessage>> ReadAsync(CancellationToken cancellationToken = default) =>
            _access.ReadAsync(_scope, cancellationToken);
    }
}
