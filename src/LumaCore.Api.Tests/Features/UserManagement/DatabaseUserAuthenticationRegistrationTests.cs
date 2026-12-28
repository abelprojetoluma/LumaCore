// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Api.Features.UserManagement;
using LumaCore.Core.Cryptography;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace LumaCore.Api.Tests.Features.UserManagement;

/// <summary>
/// Regression tests for the database-backed user-management dependency registrations.
/// These tests verify service lifetimes and implementation selection; they do not
/// execute a database login or claim that the authentication flow is integration-tested.
/// </summary>
public sealed class DatabaseUserAuthenticationRegistrationTests
{
    [Fact]
    public void AddUserManagementFeatureCore_RegistersDatabaseAuthenticationAsScoped()
    {
        // Arrange
        IServiceCollection services = new ServiceCollection();
        IConfiguration configuration = new ConfigurationBuilder().Build();

        // Act
        services.AddUserManagementFeatureCore(configuration);

        // Assert
        ServiceDescriptor authentication = Assert.Single(
            services,
            descriptor => descriptor.ServiceType == typeof(IUserAuthenticationService));

        Assert.Equal(ServiceLifetime.Scoped, authentication.Lifetime);
        Assert.Equal(typeof(DatabaseUserAuthenticationService), authentication.ImplementationType);
    }

    [Fact]
    public void AddUserManagementFeatureCore_RegistersPasswordHasherAsSingleton()
    {
        // Arrange
        IServiceCollection services = new ServiceCollection();
        IConfiguration configuration = new ConfigurationBuilder().Build();

        // Act
        services.AddUserManagementFeatureCore(configuration);

        // Assert
        ServiceDescriptor hasher = Assert.Single(
            services,
            descriptor => descriptor.ServiceType == typeof(IPasswordHasher));

        Assert.Equal(ServiceLifetime.Singleton, hasher.Lifetime);
        Assert.Equal(typeof(Pbkdf2PasswordHasher), hasher.ImplementationType);
    }
}
