// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
using Luma.AI.Core.Context;
using Luma.AI.Core.Contracts;
using Luma.AI.Core.Memory;
using Luma.AI.Core.Models;
using LumaCore.Api.Contracts.Auth;
using LumaCore.Data.Services;

namespace LumaCore.LumaAIAdapter;

/// <summary>
/// Creates request-scoped Luma.AI memory access only after resolving the current
/// authenticated account and its active membership in the requested family.
/// The family identifier is a resource selector, never an authorization credential.
/// </summary>
public sealed class LumaMemoryAccessFactory
{
    private readonly ILumaAuthenticatedSessionAccessor _sessions;
    private readonly IFamilyMembershipResolver _memberships;
    private readonly ILumaScopedMemoryStore _store;
    private readonly ILumaMemoryAuthorizationProvider _authorization;

    public LumaMemoryAccessFactory(
        ILumaAuthenticatedSessionAccessor sessions,
        IFamilyMembershipResolver memberships,
        ILumaScopedMemoryStore store,
        ILumaMemoryAuthorizationProvider authorization)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _memberships = memberships ?? throw new ArgumentNullException(nameof(memberships));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
    }

    /// <summary>
    /// Creates access to one private conversation. Account identity comes exclusively
    /// from the validated server-side session; callers cannot choose another principal.
    /// </summary>
    public async Task<LumaPrivateConversationMemory> CreatePrivateConversationAsync(
        Guid requestedFamilyPublicId,
        string conversationId,
        CancellationToken cancellationToken = default)
    {
        if (requestedFamilyPublicId == Guid.Empty)
            throw new ArgumentException("A family identifier is required.", nameof(requestedFamilyPublicId));
        if (string.IsNullOrWhiteSpace(conversationId) ||
            conversationId.Length > 128 ||
            !string.Equals(conversationId, conversationId.Trim(), StringComparison.Ordinal))
            throw new ArgumentException("The conversation identifier is invalid.", nameof(conversationId));

        var session = await _sessions.GetCurrentAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new UnauthorizedAccessException("No valid authenticated session is available.");

        if (!Guid.TryParseExact(session.Subject, "D", out var accountPublicId) ||
            accountPublicId == Guid.Empty)
            throw new UnauthorizedAccessException("The authenticated subject is not a valid public account identifier.");

        var membership = await _memberships.ResolveActiveMembershipAsync(
            accountPublicId, requestedFamilyPublicId, cancellationToken).ConfigureAwait(false);

        if (membership is null ||
            membership.AccountPublicId != accountPublicId ||
            membership.FamilyPublicId != requestedFamilyPublicId)
            throw new UnauthorizedAccessException("An active family membership is required.");

        var context = LumaExecutionContext.CreateAfterHostAuthorization(
            membership.FamilyPublicId.ToString("D"),
            membership.AccountPublicId.ToString("D"),
            session.TokenId,
            session.ExpiresAtUtc);

        var scope = LumaMemoryScope.PrivateConversation(context, conversationId);
        var access = new AuthorizedLumaMemoryAccess(_store, context, _authorization);
        return new LumaPrivateConversationMemory(access, scope);
    }
}

/// <summary>
/// Revalidates the authenticated session and active family membership for every
/// read, append, and delete. Shared-family memory remains denied until explicit
/// share-grant records and their lifecycle are implemented.
/// </summary>
public sealed class LumaMemoryAuthorizationProvider : ILumaMemoryAuthorizationProvider
{
    private readonly ILumaAuthenticatedSessionAccessor _sessions;
    private readonly IFamilyMembershipResolver _memberships;
    private readonly TimeProvider _timeProvider;

    public LumaMemoryAuthorizationProvider(
        ILumaAuthenticatedSessionAccessor sessions,
        IFamilyMembershipResolver memberships,
        TimeProvider timeProvider)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _memberships = memberships ?? throw new ArgumentNullException(nameof(memberships));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async ValueTask<bool> IsAuthorizedAsync(
        LumaExecutionContext context,
        LumaMemoryScope scope,
        LumaMemoryOperation operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(scope);
        cancellationToken.ThrowIfCancellationRequested();

        var now = _timeProvider.GetUtcNow();
        if (!context.IsValidAt(now) || !scope.BelongsTo(context, now))
            return false;

        // This adapter currently supports private conversation memory only.
        // Family-shared resources require explicit grants and are denied by default.
        if (scope.Kind != LumaMemoryScopeKind.PrivateConversation ||
            operation is not (LumaMemoryOperation.Read or LumaMemoryOperation.Append or LumaMemoryOperation.Delete))
            return false;

        if (!Guid.TryParseExact(context.FamilyId, "D", out var familyPublicId) ||
            !Guid.TryParseExact(context.PrincipalId, "D", out var accountPublicId) ||
            familyPublicId == Guid.Empty || accountPublicId == Guid.Empty)
            return false;

        // Session accessor re-checks authentication, expiry and revocation on each call.
        var session = await _sessions.GetCurrentAsync(cancellationToken).ConfigureAwait(false);
        if (session is null ||
            !string.Equals(session.Subject, context.PrincipalId, StringComparison.Ordinal) ||
            !string.Equals(session.TokenId, context.SessionId, StringComparison.Ordinal) ||
            session.ExpiresAtUtc <= now)
            return false;

        // Membership is resolved from the database on every operation. No client-supplied
        // account ID, family role, membership ID, or status is accepted as authority.
        var membership = await _memberships.ResolveActiveMembershipAsync(
            accountPublicId, familyPublicId, cancellationToken).ConfigureAwait(false);

        return membership is not null &&
            membership.AccountPublicId == accountPublicId &&
            membership.FamilyPublicId == familyPublicId;
    }
}


/// <summary>
/// Conversation-bound facade. The caller receives operations for exactly the
/// conversation selected by the trusted factory, not a caller-constructed scope.
/// </summary>
public sealed class LumaPrivateConversationMemory : ILumaConversationMemory
{
    private readonly AuthorizedLumaMemoryAccess _access;
    private readonly LumaMemoryScope _scope;

    internal LumaPrivateConversationMemory(
        AuthorizedLumaMemoryAccess access,
        LumaMemoryScope scope)
    {
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _scope = scope ?? throw new ArgumentNullException(nameof(scope));
    }

    public Task<IReadOnlyList<LumaMessage>> ReadAsync(CancellationToken cancellationToken = default) =>
        _access.ReadAsync(_scope, cancellationToken);

    public Task AppendAsync(LumaMessage message, CancellationToken cancellationToken = default) =>
        _access.AppendAsync(_scope, message, cancellationToken);

    public Task DeleteAsync(CancellationToken cancellationToken = default) =>
        _access.DeleteAsync(_scope, cancellationToken);
}
