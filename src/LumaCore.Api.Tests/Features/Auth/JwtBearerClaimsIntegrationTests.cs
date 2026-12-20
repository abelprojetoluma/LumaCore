// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Security.Claims;
using System.Text.Json;

using LumaCore.Api.Features.Auth;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Xunit;

namespace LumaCore.Api.Tests.Features.Auth;

/// <summary>
/// Exercises JWT bearer authentication over an HTTP request, rather than inspecting
/// JwtBearerOptions alone. The family-context resolver consumes these registered
/// JWT claim names from the authenticated principal.
/// </summary>
[Trait("Category", "Auth")]
public sealed class JwtBearerClaimsIntegrationTests
{
    [Fact]
    public async Task AuthenticatedHttpRequest_PreservesSubJtiAndExpClaims()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production
        });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "test-issuer",
            ["Jwt:Audience"] = "test-audience",
            ["Jwt:SigningKey"] = "a-test-signing-key-that-is-at-least-32-characters-long!!!",
            ["Jwt:AccessTokenLifetimeMinutes"] = "30",
            ["Jwt:Cookie:Name"] = "test-cookie",
            ["Jwt:Cookie:Path"] = "/api",
            ["Jwt:TokenRevocation:CacheDurationSeconds"] = "15"
        });

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddAuthFeatureCore(builder.Configuration);
        builder.Services.AddScoped<ITokenRevocationService, NonRevokedTokenService>();

        await using var app = builder.Build();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/claims", (ClaimsPrincipal principal) => Microsoft.AspNetCore.Http.Results.Json(new
        {
            sub = principal.FindFirst("sub")?.Value,
            jti = principal.FindFirst("jti")?.Value,
            exp = principal.FindFirst("exp")?.Value
        })).RequireAuthorization();

        await app.StartAsync();
        try
        {
            string token = app.Services
                .GetRequiredService<IJwtTokenFactory>()
                .CreateToken("123", Array.Empty<Claim>());

            using var request = new HttpRequestMessage(HttpMethod.Get, "/claims");
            request.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

            using HttpResponseMessage response = await app.GetTestClient().SendAsync(request);
            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);

            using JsonDocument payload = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync());

            JsonElement claims = payload.RootElement;
            Assert.Equal("123", claims.GetProperty("sub").GetString());
            Assert.False(string.IsNullOrWhiteSpace(claims.GetProperty("jti").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(claims.GetProperty("exp").GetString()));
        }
        finally
        {
            await app.StopAsync();
        }
    }

    private sealed class NonRevokedTokenService : ITokenRevocationService
    {
        public Task<bool> RevokeAsync(
            string jti,
            DateTime expiresAtUtc,
            string subject,
            string reason,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> IsRevokedAsync(
            string jti,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }
}
