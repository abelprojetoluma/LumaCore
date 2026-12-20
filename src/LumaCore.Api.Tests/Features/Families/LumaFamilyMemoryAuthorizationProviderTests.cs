// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Security.Claims;
using Luma.AI.Core.Contracts;
using Luma.AI.Core.Models;
using LumaCore.Api.Features.Families;
using LumaCore.LumaAIAdapter;
using Xunit;

namespace LumaCore.Api.Tests.Features.Families;

/// <summary>Validates family-scoped authorization for Luma.AI conversation memory.</summary>
public sealed class LumaFamilyMemoryAuthorizationProviderTests
{
    private static DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    /// <summary>Ensures memory is bound to the host-resolved family and participant.</summary>
    [Fact]
    public async Task Factory_BindsMemoryToHostResolvedFamilyAndParticipant()
    {
        var now = UtcNow;
        var context = CreateContext(now.AddMinutes(10));
        var resolver = new FakeResolver { IsAuthorized = true };
        var store = new FakeStore();
        var memory = new LumaFamilyConversationMemoryFactory(store, resolver, new FixedTimeProvider(now))
            .Create(context, "server-conversation-1");

        await memory.AppendAsync(new LumaMessage("user", "hello", now));

        Assert.Equal(1, resolver.AuthorizationChecks);
        Assert.Equal(1, store.AddCalls);
        Assert.Equal(context.FamilyId.ToString("D"), store.LastScope!.FamilyId);
        Assert.Equal(context.ParticipantId.ToString("D"), store.LastScope.PrincipalId);
        Assert.Equal("server-conversation-1", store.LastScope.ResourceId);
        Assert.Equal(LumaMemoryScopeKind.PrivateConversation, store.LastScope.Kind);
    }

    /// <summary>Ensures persisted membership revocation denies subsequent reads.</summary>
    [Fact]
    public async Task ReadAsync_DeniesAccessAfterPersistedMembershipIsRevoked()
    {
        var now = UtcNow;
        var context = CreateContext(now.AddMinutes(10));
        var resolver = new FakeResolver { IsAuthorized = false };
        var store = new FakeStore();
        var memory = new LumaFamilyConversationMemoryFactory(store, resolver, new FixedTimeProvider(now))
            .Create(context, "server-conversation-2");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => memory.ReadAsync());

        Assert.Equal(1, resolver.AuthorizationChecks);
        Assert.Equal(0, store.GetCalls);
    }

    /// <summary>Ensures membership is rechecked when authorization changes between operations.</summary>
    [Fact]
    public async Task ReadAsync_RechecksMembershipAfterEarlierAuthorizedAppend()
    {
        var now = UtcNow;
        var context = CreateContext(now.AddMinutes(10));
        var resolver = new FakeResolver { IsAuthorized = true };
        var store = new FakeStore();
        var memory = new LumaFamilyConversationMemoryFactory(store, resolver, new FixedTimeProvider(now))
            .Create(context, "server-conversation-revocation");

        await memory.AppendAsync(new LumaMessage("user", "before revocation", now));
        resolver.IsAuthorized = false;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => memory.ReadAsync());

        Assert.Equal(2, resolver.AuthorizationChecks);
        Assert.Equal(0, store.GetCalls);
        Assert.Equal(1, store.AddCalls);
    }

    /// <summary>Ensures unsupported deletion is denied before persisted authorization or storage.</summary>
    [Fact]
    public async Task IsAuthorizedAsync_DeniesDeleteUntilMemoryContractExposesIt()
    {
        var now = UtcNow;
        var context = CreateContext(now.AddMinutes(10));
        var resolver = new FakeResolver { IsAuthorized = true };
        var store = new FakeStore();
        var memory = new LumaFamilyConversationMemoryFactory(store, resolver, new FixedTimeProvider(now))
            .Create(context, "server-conversation-delete");
        await memory.AppendAsync(new LumaMessage("user", "seed scope", now));

        var provider = new LumaFamilyMemoryAuthorizationProvider(context, resolver, new FixedTimeProvider(now));
        var allowed = await provider.IsAuthorizedAsync(
            provider.ExecutionContext,
            store.LastScope!,
            LumaMemoryOperation.Delete);

        Assert.False(allowed);
        Assert.Equal(1, resolver.AuthorizationChecks);
    }

    /// <summary>Ensures expired contexts are rejected before resolver or store access.</summary>
    [Fact]
    public async Task AppendAsync_DeniesExpiredContextBeforeCallingResolverOrStore()
    {
        var clock = new AdjustableTimeProvider(UtcNow);
        var context = CreateContext(clock.GetUtcNow().AddMinutes(10));
        var resolver = new FakeResolver { IsAuthorized = true };
        var store = new FakeStore();
        var memory = new LumaFamilyConversationMemoryFactory(store, resolver, clock)
            .Create(context, "server-conversation-3");

        clock.Advance(TimeSpan.FromMinutes(11));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => memory.AppendAsync(new LumaMessage("user", "too late", clock.GetUtcNow())));

        Assert.Equal(0, resolver.AuthorizationChecks);
        Assert.Equal(0, store.AddCalls);
    }

    /// <summary>Rejects conversation identifiers that are empty or not normalized.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" conversation-with-leading-space")]
    public void Factory_RejectsInvalidConversationIdentifiers(string conversationId)
    {
        var now = UtcNow;
        var factory = new LumaFamilyConversationMemoryFactory(
            new FakeStore(),
            new FakeResolver(),
            new FixedTimeProvider(now));

        Assert.Throws<ArgumentException>(() => factory.Create(
            CreateContext(now.AddMinutes(10)),
            conversationId));
    }

    private static LumaFamilyContext CreateContext(DateTimeOffset expiresAt) =>
        new(Guid.NewGuid(), Guid.NewGuid(), 21, "session-1", expiresAt);

    private sealed class FakeResolver : ILumaFamilyContextResolver
    {
        public bool IsAuthorized { get; set; }
        public int AuthorizationChecks { get; private set; }

        public Task<LumaFamilyContext?> ResolveAsync(
            ClaimsPrincipal principal,
            Guid selectedFamilyPublicId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<LumaFamilyContext?>(null);

        public Task<bool> IsStillAuthorizedAsync(
            LumaFamilyContext context,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AuthorizationChecks++;
            return Task.FromResult(IsAuthorized);
        }
    }

    private sealed class FakeStore : ILumaScopedMemoryStore
    {
        private readonly List<LumaMessage> _messages = [];

        public int AddCalls { get; private set; }
        public int GetCalls { get; private set; }
        public LumaMemoryScope? LastScope { get; private set; }

        public Task AddAsync(
            LumaMemoryScope scope,
            LumaMessage message,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastScope = scope;
            AddCalls++;
            _messages.Add(message);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<LumaMessage>> GetAsync(
            LumaMemoryScope scope,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastScope = scope;
            GetCalls++;
            return Task.FromResult<IReadOnlyList<LumaMessage>>(_messages.ToArray());
        }

        public Task DeleteAsync(
            LumaMemoryScope scope,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastScope = scope;
            _messages.Clear();
            return Task.CompletedTask;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class AdjustableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan duration) => _now = _now.Add(duration);
    }
}
