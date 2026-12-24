// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
using System.Security.Claims;
using Luma.AI.Core.Contracts;
using Luma.AI.Core.Models.Universe;
using LumaCore.FamilyContracts;
using LumaCore.LumaAIAdapter;
using Xunit;

namespace LumaCore.Api.Tests.Features.Families;

public sealed class LumaUniverseFamilyCommandPolicyTests
{
    [Fact]
    public async Task EvaluateAsync_AuthorizedMemberRequiresApprovalAndNeverAppliesMutation()
    {
        var now = DateTimeOffset.Parse("2026-12-20T12:00:00Z");
        var context = CreateContext(now.AddMinutes(10));
        var resolver = new FakeResolver { IsAuthorized = true };
        var policy = CreatePolicy(context, resolver, now);

        var decision = await policy.EvaluateAsync(Snapshot(), Command(context));

        Assert.Equal(LumaWorldCommandStatus.PendingApproval, decision.Status);
        Assert.Equal("family_approval_required", decision.ReasonCode);
        Assert.Null(decision.NextStateJson);
        Assert.Equal(1, resolver.AuthorizationChecks);
    }

    [Fact]
    public async Task EvaluateAsync_RejectsActorFromAnotherParticipantBeforeResolver()
    {
        var now = DateTimeOffset.Parse("2026-12-20T12:00:00Z");
        var context = CreateContext(now.AddMinutes(10));
        var resolver = new FakeResolver { IsAuthorized = true };
        var policy = CreatePolicy(context, resolver, now);
        var command = new LumaWorldCommand(
            "command-1",
            BoundWorldId,
            Guid.NewGuid().ToString("D"),
            "world.decorate",
            0,
            "{}",
            now);

        var decision = await policy.EvaluateAsync(Snapshot(), command);

        Assert.Equal(LumaWorldCommandStatus.Rejected, decision.Status);
        Assert.Equal("family_scope_mismatch", decision.ReasonCode);
        Assert.Equal(0, resolver.AuthorizationChecks);
    }

    [Fact]
    public async Task EvaluateAsync_RejectsWorldOutsideResolvedFamilyBinding()
    {
        var now = DateTimeOffset.Parse("2026-12-20T12:00:00Z");
        var context = CreateContext(now.AddMinutes(10));
        var resolver = new FakeResolver { IsAuthorized = true };
        var policy = CreatePolicy(context, resolver, now);
        var command = new LumaWorldCommand(
            "command-2",
            "another-world",
            context.ParticipantId.ToString("D"),
            "world.decorate",
            0,
            "{}",
            now);

        var decision = await policy.EvaluateAsync(
            new LumaWorldSnapshot(command.WorldId, 0, now, "{}"),
            command);

        Assert.Equal(LumaWorldCommandStatus.Rejected, decision.Status);
        Assert.Equal("family_scope_mismatch", decision.ReasonCode);
        Assert.Equal(0, resolver.AuthorizationChecks);
    }

    [Fact]
    public async Task EvaluateAsync_RejectsCommandWhenExpectedWorldVersionDoesNotMatchSnapshot()
    {
        var now = DateTimeOffset.Parse("2026-12-20T12:00:00Z");
        var context = CreateContext(now.AddMinutes(10));
        var resolver = new FakeResolver { IsAuthorized = true };
        var policy = CreatePolicy(context, resolver, now);
        var command = new LumaWorldCommand(
            "command-stale",
            BoundWorldId,
            context.ParticipantId.ToString("D"),
            "world.decorate",
            1,
            "{}",
            now);

        var decision = await policy.EvaluateAsync(Snapshot(), command);

        Assert.Equal(LumaWorldCommandStatus.Rejected, decision.Status);
        Assert.Equal("world_version_mismatch", decision.ReasonCode);
        Assert.Equal(0, resolver.AuthorizationChecks);
        Assert.Null(decision.NextStateJson);
    }

    [Fact]
    public async Task EvaluateAsync_RejectsExpiredFamilyContextBeforeResolver()
    {
        var now = DateTimeOffset.Parse("2026-12-20T12:00:00Z");
        var context = CreateContext(now);
        var resolver = new FakeResolver { IsAuthorized = true };
        var policy = CreatePolicy(context, resolver, now);

        var decision = await policy.EvaluateAsync(Snapshot(), Command(context));

        Assert.Equal(LumaWorldCommandStatus.Rejected, decision.Status);
        Assert.Equal("family_context_expired", decision.ReasonCode);
        Assert.Equal(0, resolver.AuthorizationChecks);
    }

    [Fact]
    public async Task EvaluateAsync_RejectsRevokedMembership()
    {
        var now = DateTimeOffset.Parse("2026-12-20T12:00:00Z");
        var context = CreateContext(now.AddMinutes(10));
        var resolver = new FakeResolver { IsAuthorized = false };
        var policy = CreatePolicy(context, resolver, now);

        var decision = await policy.EvaluateAsync(Snapshot(), Command(context));

        Assert.Equal(LumaWorldCommandStatus.Rejected, decision.Status);
        Assert.Equal("family_membership_revoked", decision.ReasonCode);
        Assert.Equal(1, resolver.AuthorizationChecks);
    }

    [Fact]
    public void Constructor_RejectsMissingResolvedWorldBinding()
    {
        var context = CreateContext(DateTimeOffset.UtcNow.AddMinutes(10));
        var resolver = new FakeResolver();

        Assert.Throws<ArgumentException>(() =>
            new LumaUniverseFamilyCommandPolicy(context, " ", resolver));
    }

    private const string BoundWorldId = "family-world-alpha";

    private static LumaFamilyContext CreateContext(DateTimeOffset expiresAt) =>
        new(Guid.NewGuid(), Guid.NewGuid(), 21, "session-universe-1", expiresAt);

    private static LumaUniverseFamilyCommandPolicy CreatePolicy(
        LumaFamilyContext context,
        FakeResolver resolver,
        DateTimeOffset now) =>
        new(context, BoundWorldId, resolver, new FixedTimeProvider(now));

    private static LumaWorldSnapshot Snapshot() =>
        new(BoundWorldId, 0, DateTimeOffset.Parse("2026-12-20T12:00:00Z"), "{}");

    private static LumaWorldCommand Command(LumaFamilyContext context) =>
        new(
            "command-1",
            BoundWorldId,
            context.ParticipantId.ToString("D"),
            "world.decorate",
            0,
            "{}",
            DateTimeOffset.Parse("2026-12-20T12:00:00Z"));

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

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}