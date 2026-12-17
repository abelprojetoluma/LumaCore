using Luma.AI.Core.Contracts;
using Luma.AI.Core.Memory;
using Luma.AI.Core.Models;
using LumaCore.Api.Contracts.Auth;
using LumaCore.Data.Entities;
using LumaCore.Data.Services;
using Xunit;

namespace LumaCore.LumaAIAdapter.Tests;

public sealed class LumaMemoryAccessFactoryTests
{
    [Fact]
    public async Task CreatesPrivateConversationAndAuthorizesEveryMemoryOperation()
    {
        var accountId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var session = CreateSession(accountId);
        var membership = CreateMembership(accountId, familyId);
        var sessions = new SequenceSessionAccessor(_ => session);
        var memberships = new SequenceMembershipResolver(_ => membership);
        var store = new RecordingMemoryStore();
        var authorization = new LumaMemoryAuthorizationProvider(sessions, memberships, TimeProvider.System);
        var factory = new LumaMemoryAccessFactory(sessions, memberships, store, authorization);

        var memory = await factory.CreatePrivateConversationAsync(familyId, "conversation-1");
        await memory.AppendAsync(new LumaMessage("user", "private message", DateTimeOffset.UtcNow));
        var messages = await memory.ReadAsync();

        Assert.Single(messages);
        Assert.Equal("private message", messages[0].Content);
        // One initial resolution plus one revalidation for Append and one for Read.
        Assert.Equal(3, sessions.CallCount);
        Assert.Equal(3, memberships.CallCount);
        Assert.Equal(accountId.ToString("D"), store.LastScope?.PrincipalId);
        Assert.Equal(familyId.ToString("D"), store.LastScope?.FamilyId);
    }

    [Fact]
    public async Task RejectsMissingAuthenticatedSessionBeforeResolvingMembership()
    {
        var sessions = new SequenceSessionAccessor(_ => null);
        var memberships = new SequenceMembershipResolver(_ => null);
        var factory = CreateFactory(sessions, memberships, new RecordingMemoryStore());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => factory.CreatePrivateConversationAsync(Guid.NewGuid(), "conversation-1"));

        Assert.Equal(0, memberships.CallCount);
    }

    [Fact]
    public async Task RejectsMembershipThatDoesNotMatchAuthenticatedAccountAndRequestedFamily()
    {
        var accountId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var sessions = new SequenceSessionAccessor(_ => CreateSession(accountId));
        var memberships = new SequenceMembershipResolver(
            _ => CreateMembership(Guid.NewGuid(), familyId));
        var factory = CreateFactory(sessions, memberships, new RecordingMemoryStore());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => factory.CreatePrivateConversationAsync(familyId, "conversation-1"));
    }

    [Fact]
    public async Task DeniesAppendWhenSessionIsRevokedAfterFactoryCreation()
    {
        var accountId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var session = CreateSession(accountId);
        var sessions = new SequenceSessionAccessor(index => index == 0 ? session : null);
        var memberships = new SequenceMembershipResolver(_ => CreateMembership(accountId, familyId));
        var store = new RecordingMemoryStore();
        var factory = CreateFactory(sessions, memberships, store);

        var memory = await factory.CreatePrivateConversationAsync(familyId, "conversation-1");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => memory.AppendAsync(new LumaMessage("user", "must not persist", DateTimeOffset.UtcNow)));

        Assert.Empty(store.Messages);
    }

    [Fact]
    public async Task DeniesAppendWhenFamilyMembershipIsRevokedAfterFactoryCreation()
    {
        var accountId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var membership = CreateMembership(accountId, familyId);
        var sessions = new SequenceSessionAccessor(_ => CreateSession(accountId));
        var memberships = new SequenceMembershipResolver(index => index == 0 ? membership : null);
        var store = new RecordingMemoryStore();
        var factory = CreateFactory(sessions, memberships, store);

        var memory = await factory.CreatePrivateConversationAsync(familyId, "conversation-1");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => memory.AppendAsync(new LumaMessage("user", "must not persist", DateTimeOffset.UtcNow)));

        Assert.Empty(store.Messages);
    }

    [Fact]
    public async Task KeepsSameConversationIdIsolatedBetweenDifferentFamilyMembers()
    {
        var familyId = Guid.NewGuid();
        var firstAccount = Guid.NewGuid();
        var secondAccount = Guid.NewGuid();
        var store = new RecordingMemoryStore();

        var firstSession = CreateSession(firstAccount);
        var firstSessions = new SequenceSessionAccessor(_ => firstSession);
        var firstMemberships = new SequenceMembershipResolver(_ => CreateMembership(firstAccount, familyId));
        var firstFactory = CreateFactory(firstSessions, firstMemberships, store);

        var secondSession = CreateSession(secondAccount);
        var secondSessions = new SequenceSessionAccessor(_ => secondSession);
        var secondMemberships = new SequenceMembershipResolver(_ => CreateMembership(secondAccount, familyId));
        var secondFactory = CreateFactory(secondSessions, secondMemberships, store);

        var firstMemory = await firstFactory.CreatePrivateConversationAsync(familyId, "same-conversation-id");
        var secondMemory = await secondFactory.CreatePrivateConversationAsync(familyId, "same-conversation-id");

        await firstMemory.AppendAsync(new LumaMessage("user", "first member", DateTimeOffset.UtcNow));
        await secondMemory.AppendAsync(new LumaMessage("user", "second member", DateTimeOffset.UtcNow));

        Assert.Equal("first member", Assert.Single(await firstMemory.ReadAsync()).Content);
        Assert.Equal("second member", Assert.Single(await secondMemory.ReadAsync()).Content);
    }

    [Fact]
    public async Task RejectsEmptyFamilyAndInvalidConversationIdentifiers()
    {
        var accountId = Guid.NewGuid();
        var sessions = new SequenceSessionAccessor(_ => CreateSession(accountId));
        var memberships = new SequenceMembershipResolver(_ => null);
        var factory = CreateFactory(sessions, memberships, new RecordingMemoryStore());

        await Assert.ThrowsAsync<ArgumentException>(
            () => factory.CreatePrivateConversationAsync(Guid.Empty, "conversation-1"));
        await Assert.ThrowsAsync<ArgumentException>(
            () => factory.CreatePrivateConversationAsync(Guid.NewGuid(), "  "));
        Assert.Equal(0, sessions.CallCount);
    }

    private static LumaMemoryAccessFactory CreateFactory(
        ILumaAuthenticatedSessionAccessor sessions,
        IFamilyMembershipResolver memberships,
        ILumaScopedMemoryStore store)
    {
        var authorization = new LumaMemoryAuthorizationProvider(sessions, memberships, TimeProvider.System);
        return new LumaMemoryAccessFactory(sessions, memberships, store, authorization);
    }

    private static LumaAuthenticatedSession CreateSession(Guid accountId) =>
        new(accountId.ToString("D"), Guid.NewGuid().ToString("D"), DateTimeOffset.UtcNow.AddMinutes(5), []);

    private static FamilyMembershipContext CreateMembership(Guid accountId, Guid familyId) =>
        new(1, 1, familyId, accountId, FamilyRole.Member);

    private sealed class SequenceSessionAccessor(
        Func<int, LumaAuthenticatedSession?> response) : ILumaAuthenticatedSessionAccessor
    {
        public int CallCount { get; private set; }

        public ValueTask<LumaAuthenticatedSession?> GetCurrentAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var index = CallCount++;
            return ValueTask.FromResult(response(index));
        }
    }

    private sealed class SequenceMembershipResolver(
        Func<int, FamilyMembershipContext?> response) : IFamilyMembershipResolver
    {
        public int CallCount { get; private set; }

        public Task<FamilyMembershipContext?> ResolveActiveMembershipAsync(
            Guid accountPublicId,
            Guid familyPublicId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var index = CallCount++;
            return Task.FromResult(response(index));
        }
    }

    private sealed class RecordingMemoryStore : ILumaScopedMemoryStore
    {
        private readonly Dictionary<string, List<LumaMessage>> _messages = new(StringComparer.Ordinal);

        public LumaMemoryScope? LastScope { get; private set; }

        public IReadOnlyList<LumaMessage> Messages =>
            _messages.Values.SelectMany(messages => messages).ToArray();

        public Task AddAsync(LumaMemoryScope scope, LumaMessage message, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastScope = scope;
            var key = Key(scope);
            if (!_messages.TryGetValue(key, out var messages))
                _messages[key] = messages = [];
            messages.Add(message);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<LumaMessage>> GetAsync(LumaMemoryScope scope, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastScope = scope;
            IReadOnlyList<LumaMessage> snapshot = _messages.TryGetValue(Key(scope), out var messages)
                ? messages.ToArray()
                : Array.Empty<LumaMessage>();
            return Task.FromResult(snapshot);
        }

        public Task DeleteAsync(LumaMemoryScope scope, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastScope = scope;
            _messages.Remove(Key(scope));
            return Task.CompletedTask;
        }

        private static string Key(LumaMemoryScope scope) =>
            $"{scope.FamilyId}|{scope.PrincipalId}|{scope.ResourceId}";
    }
}
