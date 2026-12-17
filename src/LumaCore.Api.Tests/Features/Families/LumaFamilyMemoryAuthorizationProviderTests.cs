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

public sealed class LumaFamilyMemoryAuthorizationProviderTests
{
    private static readonly DateTimeOffset sNow =
        new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Factory_BindsMemoryToHostResolvedFamilyAndParticipant()
    {
        var context = CreateContext(sNow.AddMinutes(10));
        var resolver = new FakeResolver { IsAuthorized = true };
        var store = new FakeStore();
        var memory = new LumaFamilyConversationMemoryFactory(store, resolver, new FixedTimeProvider(sNow))
            .Create(context, "server-conversation-1");

        await memory.AppendAsync(new LumaMessage("user", "hello", sNow));

        Assert.Equal(1, resolver.AuthorizationChecks);
        Assert.Equal(1, store.AddCalls);
        Assert.Equal(context.FamilyId.ToString("D"), store.LastScope!.FamilyId);
        Assert.Equal(context.ParticipantId.ToString("D"), store.LastScope.PrincipalId);
        Assert.Equal("server-conversation-1", store.LastScope.ResourceId);
        Assert.Equal(LumaMemoryScopeKind.PrivateConversation, store.LastScope.Kind);
    }

    [Fact]
    public async Task ReadAsync_DeniesAccessAfterPersistedMembershipIsRevoked()
    {
        var context = CreateContext(sNow.AddMinutes(10));
        var resolver = new FakeResolver { IsAuthorized = false };
        var store = new FakeStore();
        var memory = new LumaFamilyConversationMemoryFactory(store, resolver, new FixedTimeProvider(sNow))
            .Create(context, "server-conversation-2");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => memory.ReadAsync());

        Assert.Equal(1, resolver.AuthorizationChecks);
        Assert.Equal(0, store.GetCalls);
    }

    [Fact]
    public async Task AppendAsync_DeniesExpiredContextBeforeCallingResolverOrStore()
    {
        var context = CreateContext(sNow.AddSeconds(-1));
        var resolver = new FakeResolver { IsAuthorized = true };
        var store = new FakeStore();
        var memory = new LumaFamilyConversationMemoryFactory(store, resolver, new FixedTimeProvider(sNow))
            .Create(context, "server-conversation-3");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => memory.AppendAsync(new LumaMessage("user", "too late", sNow)));

        Assert.Equal(0, resolver.AuthorizationChecks);
        Assert.Equal(0, store.AddCalls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" conversation-with-leading-space")]
    public void Factory_RejectsInvalidConversationIdentifiers(string conversationId)
    {
        var factory = new LumaFamilyConversationMemoryFactory(
            new FakeStore(),
            new FakeResolver(),
            new FixedTimeProvider(sNow));

        Assert.Throws<ArgumentException>(() => factory.Create(
            CreateContext(sNow.AddMinutes(10)),
            conversationId));
    }

    private static LumaFamilyContext CreateContext(DateTimeOffset expiresAt) =>
        new(Guid.NewGuid(), Guid.NewGuid(), 21, "session-1", expiresAt);

    private sealed class FakeResolver : ILumaFamilyContextResolver
    {
        public bool IsAuthorized { get; init; }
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
}
