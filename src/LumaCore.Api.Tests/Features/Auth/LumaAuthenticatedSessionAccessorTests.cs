// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/abelprojetoluma/LumaCore

using System.Security.Claims;
using LumaCore.Api.Features.Auth;
using LumaCore.Api.Contracts.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace LumaCore.Api.Tests.Features.Auth;

public sealed class LumaAuthenticatedSessionAccessorTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ReturnsValidatedSessionMetadataWhenTokenIsCurrentAndNotRevoked()
    {
        var time = new FakeTimeProvider(Now);
        var revocation = new RecordingRevocationService();
        var contextAccessor = CreateContextAccessor(
            authenticated: true,
            ("sub", "family-owner"),
            ("jti", "token-123"),
            ("exp", Now.AddMinutes(10).ToUnixTimeSeconds().ToString()),
            (ClaimTypes.Role, "Owner"));

        var sut = new LumaAuthenticatedSessionAccessor(contextAccessor, revocation, time);

        LumaAuthenticatedSession? session = await sut.GetCurrentAsync();

        Assert.NotNull(session);
        Assert.Equal("family-owner", session.Subject);
        Assert.Equal("token-123", session.TokenId);
        Assert.Equal(Now.AddMinutes(10), session.ExpiresAtUtc);
        Assert.Contains("Owner", session.Roles);
        Assert.Equal("token-123", revocation.LastCheckedTokenId);
    }

    [Fact]
    public async Task ReturnsNullWhenRequestIsUnauthenticated()
    {
        var revocation = new RecordingRevocationService();
        var sut = new LumaAuthenticatedSessionAccessor(
            CreateContextAccessor(authenticated: false),
            revocation,
            new FakeTimeProvider(Now));

        Assert.Null(await sut.GetCurrentAsync());
        Assert.Null(revocation.LastCheckedTokenId);
    }

    [Fact]
    public async Task ReturnsNullWhenRequiredTokenClaimsAreMissing()
    {
        var revocation = new RecordingRevocationService();
        var sut = new LumaAuthenticatedSessionAccessor(
            CreateContextAccessor(authenticated: true, ("sub", "user-only")),
            revocation,
            new FakeTimeProvider(Now));

        Assert.Null(await sut.GetCurrentAsync());
        Assert.Null(revocation.LastCheckedTokenId);
    }

    [Fact]
    public async Task DoesNotTreatDisplayNameAsAuthenticatedSubject()
    {
        var revocation = new RecordingRevocationService();
        var sut = new LumaAuthenticatedSessionAccessor(
            CreateContextAccessor(
                authenticated: true,
                (ClaimTypes.Name, "display-name-only"),
                ("jti", "missing-subject-token"),
                ("exp", Now.AddMinutes(10).ToUnixTimeSeconds().ToString())),
            revocation,
            new FakeTimeProvider(Now));

        Assert.Null(await sut.GetCurrentAsync());
        Assert.Null(revocation.LastCheckedTokenId);
    }

    [Fact]
    public async Task ReturnsNullWhenTokenHasExpired()
    {
        var revocation = new RecordingRevocationService();
        var sut = new LumaAuthenticatedSessionAccessor(
            CreateContextAccessor(
                authenticated: true,
                ("sub", "user"),
                ("jti", "expired-token"),
                ("exp", Now.AddSeconds(-1).ToUnixTimeSeconds().ToString())),
            revocation,
            new FakeTimeProvider(Now));

        Assert.Null(await sut.GetCurrentAsync());
        Assert.Null(revocation.LastCheckedTokenId);
    }

    [Fact]
    public async Task ReturnsNullWhenExpirationClaimIsMalformed()
    {
        var revocation = new RecordingRevocationService();
        var sut = new LumaAuthenticatedSessionAccessor(
            CreateContextAccessor(
                authenticated: true,
                ("sub", "user"),
                ("jti", "malformed-exp-token"),
                ("exp", "not-a-unix-timestamp")),
            revocation,
            new FakeTimeProvider(Now));

        Assert.Null(await sut.GetCurrentAsync());
        Assert.Null(revocation.LastCheckedTokenId);
    }

    [Fact]
    public async Task PropagatesRevocationStoreFailureInsteadOfTrustingTheSession()
    {
        var failure = new InvalidOperationException("Revocation storage unavailable.");
        var revocation = new RecordingRevocationService { Failure = failure };
        var sut = new LumaAuthenticatedSessionAccessor(
            CreateContextAccessor(
                authenticated: true,
                ("sub", "user"),
                ("jti", "storage-failure-token"),
                ("exp", Now.AddMinutes(10).ToUnixTimeSeconds().ToString())),
            revocation,
            new FakeTimeProvider(Now));

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await sut.GetCurrentAsync());

        Assert.Same(failure, thrown);
        Assert.Equal("storage-failure-token", revocation.LastCheckedTokenId);
    }

    [Fact]
    public async Task ReturnsNullWhenTokenHasBeenRevoked()
    {
        var revocation = new RecordingRevocationService { IsRevoked = true };
        var sut = new LumaAuthenticatedSessionAccessor(
            CreateContextAccessor(
                authenticated: true,
                ("sub", "user"),
                ("jti", "revoked-token"),
                ("exp", Now.AddMinutes(10).ToUnixTimeSeconds().ToString())),
            revocation,
            new FakeTimeProvider(Now));

        Assert.Null(await sut.GetCurrentAsync());
        Assert.Equal("revoked-token", revocation.LastCheckedTokenId);
    }

    private static IHttpContextAccessor CreateContextAccessor(
        bool authenticated,
        params (string Type, string Value)[] claims)
    {
        var identity = new ClaimsIdentity(
            claims.Select(claim => new Claim(claim.Type, claim.Value)),
            authenticated ? "test" : null);
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        return new HttpContextAccessor { HttpContext = context };
    }

    private sealed class RecordingRevocationService : ITokenRevocationService
    {
        public bool IsRevoked { get; init; }
        public Exception? Failure { get; init; }
        public string? LastCheckedTokenId { get; private set; }

        public Task<bool> IsRevokedAsync(string jti, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastCheckedTokenId = jti;
            return Failure is null
                ? Task.FromResult(IsRevoked)
                : Task.FromException<bool>(Failure);
        }

        public Task<bool> RevokeAsync(
            string jti,
            DateTime expiresAtUtc,
            string subject,
            string reason,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
