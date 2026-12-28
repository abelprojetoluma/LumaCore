// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Reflection;

using LumaCore.Api.Features.UserManagement;
using LumaCore.Core.Cryptography;
using LumaCore.Data.Entities;
using LumaCore.Data.Services;

using Xunit;

namespace LumaCore.Api.Tests.Features.UserManagement;

/// <summary>
/// Verifies credential checks and stable identity mapping in the database-backed
/// authentication service, independently from the legacy in-memory HTTP test harness.
/// </summary>
public sealed class DatabaseUserAuthenticationServiceTests
{
    [Fact]
    public async Task AuthenticateAsync_ValidCredentials_ReturnsStableDatabaseSubjectAndRoles()
    {
        // Arrange
        const string password = "correct-test-password";
        var hasher = new Pbkdf2PasswordHasher(new PasswordHashingOptions
        {
            Iterations = PasswordHashingOptions.MinAllowedIterations
        });

        var user = new UserEntity
        {
            Id = new UserId(42),
            Username = "family-member",
            PasswordHash = hasher.Hash(password.AsSpan())
        };

        IUserDataService users = DispatchProxy.Create<IUserDataService, UserDataServiceStub>();
        ((UserDataServiceStub)(object)users).User = user;

        IRoleDataService roles = DispatchProxy.Create<IRoleDataService, RoleDataServiceStub>();
        ((RoleDataServiceStub)(object)roles).RoleNames = ["user", "family-member"];

        var service = new DatabaseUserAuthenticationService(
            users,
            roles,
            hasher);

        // Act
        AuthenticatedUser? authenticated = await service.AuthenticateAsync(
            "family-member",
            password);

        // Assert
        Assert.NotNull(authenticated);
        Assert.Equal("42", authenticated.Subject);
        Assert.Equal("family-member", authenticated.Username);
        Assert.Equal(new[] { "user", "family-member" }, authenticated.Roles);
    }

    [Fact]
    public async Task AuthenticateAsync_WrongPassword_ReturnsNullWithoutResolvingRoles()
    {
        // Arrange
        var hasher = new Pbkdf2PasswordHasher(new PasswordHashingOptions
        {
            Iterations = PasswordHashingOptions.MinAllowedIterations
        });

        IUserDataService users = DispatchProxy.Create<IUserDataService, UserDataServiceStub>();
        ((UserDataServiceStub)(object)users).User = new UserEntity
        {
            Id = new UserId(42),
            Username = "family-member",
            PasswordHash = hasher.Hash("correct-test-password".AsSpan())
        };

        IRoleDataService roles = DispatchProxy.Create<IRoleDataService, RoleDataServiceStub>();
        var roleStub = (RoleDataServiceStub)(object)roles;

        var service = new DatabaseUserAuthenticationService(users, roles, hasher);

        // Act
        AuthenticatedUser? authenticated = await service.AuthenticateAsync(
            "family-member",
            "incorrect-test-password");

        // Assert
        Assert.Null(authenticated);
        Assert.False(roleStub.WasCalled);
    }

    public class UserDataServiceStub : DispatchProxy
    {
        public UserEntity? User { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(IUserDataService.GetUserByUsernameAsync))
                return Task.FromResult(User);

            throw new NotSupportedException($"Unexpected user data call: {targetMethod?.Name}");
        }
    }

    public class RoleDataServiceStub : DispatchProxy
    {
        public IReadOnlyList<string> RoleNames { get; set; } = [];
        public bool WasCalled { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(IRoleDataService.GetRoleNamesByUserIdAsync))
            {
                WasCalled = true;
                return Task.FromResult(RoleNames);
            }

            throw new NotSupportedException($"Unexpected role data call: {targetMethod?.Name}");
        }
    }
}
