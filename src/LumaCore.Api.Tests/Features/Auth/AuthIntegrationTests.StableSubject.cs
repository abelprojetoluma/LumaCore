// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;

using LumaCore.Api.Features.UserManagement;

using Xunit;

using V1 = LumaCore.Api.Contracts.V1.Auth;

namespace LumaCore.Api.Tests.Features.Auth;

public sealed partial class AuthIntegrationTests
{
    [Fact]
    public async Task Login_WithStableSubject_KeepsUsernameAsDisplayNameClaim()
    {
        // Arrange
        const string username = "family-member";
        const string password = "family-member-password";
        const string stableSubject = "8b1b2a7e-5f8d-4f27-9a31-4a4e62f4c1d9";

        var authentication = new FixedSubjectAuthenticationService(
            stableSubject,
            username,
            password);

        var harness = await TestHarness.CreateAsync(authenticationService: authentication);

        try
        {
            var request = new V1.LoginRequest
            {
                Username = username,
                Password = password
            };

            // Act
            HttpResponseMessage response = await harness.Client.PostAsJsonAsync(
                "/api/v1/auth/login",
                request);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            V1.LoginResponse? body = await response.Content
                .ReadFromJsonAsync<V1.LoginResponse>()
                .ConfigureAwait(false);

            Assert.NotNull(body);

            JwtSecurityToken token = new JwtSecurityTokenHandler().ReadJwtToken(body.AccessToken);
            Assert.Equal(stableSubject, token.Subject);

            Claim nameClaim = Assert.Single(
                token.Claims,
                claim => claim.Type == ClaimTypes.Name);

            Assert.Equal(username, nameClaim.Value);
            Assert.NotEqual(token.Subject, nameClaim.Value);
        }
        finally
        {
            await harness.DisposeAsync().ConfigureAwait(false);
        }
    }

    private sealed class FixedSubjectAuthenticationService(
        string subject,
        string expectedUsername,
        string expectedPassword) : IUserAuthenticationService
    {
        public Task<AuthenticatedUser?> AuthenticateAsync(
            string username,
            string password,
            CancellationToken cancellationToken = default)
        {
            AuthenticatedUser? result =
                username == expectedUsername && password == expectedPassword
                    ? new AuthenticatedUser(subject, expectedUsername, [])
                    : null;

            return Task.FromResult(result);
        }
    }
}
