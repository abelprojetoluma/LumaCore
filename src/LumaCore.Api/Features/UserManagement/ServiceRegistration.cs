// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Core.Cryptography;

using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration;

namespace LumaCore.Api.Features.UserManagement;

/// <summary>Registers persistent account authentication services.</summary>
static class ServiceRegistration
{
    public static WebApplicationBuilder AddUserManagementFeature(this WebApplicationBuilder builder)
    {
        builder.Services.AddUserManagementFeatureCore(builder.Configuration);
        return builder;
    }

    public static IServiceCollection AddUserManagementFeatureCore(this IServiceCollection services) =>
        AddUserManagementFeatureCore(services, new ConfigurationBuilder().Build());

    public static IServiceCollection AddUserManagementFeatureCore(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<PasswordHashingOptions>()
            .BindConfiguration(PasswordHashingOptions.SectionName)
            .Validate(
                options => options.Iterations >= PasswordHashingOptions.MinAllowedIterations &&
                           options.Iterations <= PasswordHashingOptions.MaxAllowedIterations,
                $"Password hashing iterations must be between {PasswordHashingOptions.MinAllowedIterations} and {PasswordHashingOptions.MaxAllowedIterations}.")
            .ValidateOnStart();

        services.TryAddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.TryAddSingleton<TimeProvider>(_ => TimeProvider.System);

        // The persistent data feature is registered before user management in Program.Services.
        // There is deliberately no built-in account or default password.
        services.AddScoped<IUserAuthenticationService, PersistentUserAuthenticationService>();
        return services;
    }
}
