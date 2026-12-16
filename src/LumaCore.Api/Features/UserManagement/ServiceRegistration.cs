// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Configuration;
using LumaCore.Core.Cryptography;
using LumaCore.Data;

using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LumaCore.Api.Features.UserManagement;

/// <summary>
/// Provides extension methods for registering user management services.
/// </summary>
static class ServiceRegistration
{
    /// <summary>
    /// Registers persistent user authentication using the application's configuration.
    /// </summary>
    public static WebApplicationBuilder AddUserManagementFeature(this WebApplicationBuilder builder)
    {
        builder.Services.AddUserManagementFeatureCore(builder.Configuration);
        return builder;
    }

    /// <summary>
    /// Registers the database-backed credential service and password hasher.
    /// No bootstrap account or plaintext credential is created.
    /// </summary>
    public static IServiceCollection AddUserManagementFeatureCore(
        this IServiceCollection services,
        IConfiguration? configuration = null)
    {
        if (configuration is null)
            services.AddOptions<PasswordHashingOptions>();
        else
            services.AddFeatureOptions<PasswordHashingOptions>(
                configuration,
                PasswordHashingOptions.SectionName);

        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddScoped<IUserAuthenticationService, DatabaseUserAuthenticationService>();

        return services;
    }
}
