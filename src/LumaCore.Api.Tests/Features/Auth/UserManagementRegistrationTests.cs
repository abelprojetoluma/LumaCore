// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Api.Features.UserManagement;
using LumaCore.Core.Cryptography;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace LumaCore.Api.Tests.Features.Auth;

/// <summary>
/// Verifies that production user-management registration uses persistent authentication.
/// </summary>
public sealed class UserManagementRegistrationTests
{
    [Fact]
    public void AddUserManagementFeatureCore_RegistersPersistentAuthenticationWithoutBootstrapAccount()
    {
        var services = new ServiceCollection();
        IConfiguration configuration = new ConfigurationBuilder().Build();

        services.AddUserManagementFeatureCore(configuration);

        ServiceDescriptor descriptor = Assert.Single(
            services.Where(item => item.ServiceType == typeof(IUserAuthenticationService)));

        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
        Assert.Equal(typeof(PersistentUserAuthenticationService), descriptor.ImplementationType);
        Assert.DoesNotContain(
            services,
            item => item.ServiceType == typeof(InMemoryUserAuthenticationService));

        Assert.Contains(
            services,
            item => item.ServiceType == typeof(IPasswordHasher) &&
                    item.ImplementationType == typeof(Pbkdf2PasswordHasher));
        Assert.Contains(
            services,
            item => item.ServiceType == typeof(TimeProvider));
    }
}
