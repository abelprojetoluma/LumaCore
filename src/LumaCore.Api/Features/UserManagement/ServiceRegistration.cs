// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Configuration;
using LumaCore.Core.Cryptography;

namespace LumaCore.Api.Features.UserManagement;

/// <summary>
/// Registers persistent user authentication services.
/// </summary>
static class ServiceRegistration
{
    public static WebApplicationBuilder AddUserManagementFeature(this WebApplicationBuilder builder)
    {
        builder.Services.AddUserManagementFeatureCore(builder.Configuration);
        return builder;
    }

    public static IServiceCollection AddUserManagementFeatureCore(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddFeatureOptions<PasswordHashingOptions>(
            configuration,
            PasswordHashingOptions.SectionName);

        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddScoped<IUserAuthenticationService, DatabaseUserAuthenticationService>();

        return services;
    }
}
