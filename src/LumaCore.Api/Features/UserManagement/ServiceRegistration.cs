// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Core.Cryptography;

namespace LumaCore.Api.Features.UserManagement;

/// <summary>
/// Registers persistent user authentication services.
/// </summary>
static class ServiceRegistration
{
	public static WebApplicationBuilder AddUserManagementFeature(this WebApplicationBuilder builder)
	{
		builder.Services.AddUserManagementFeatureCore();
		return builder;
	}

	public static IServiceCollection AddUserManagementFeatureCore(this IServiceCollection services)
	{
		services.AddOptions<PasswordHashingOptions>()
			.Validate(options =>
			{
				try
				{
					options.ThrowIfInvalid();
					return true;
				}
				catch (System.ComponentModel.DataAnnotations.ValidationException)
				{
					return false;
				}
			})
			.ValidateOnStart();

		services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
		services.AddScoped<IUserAuthenticationService, PersistentUserAuthenticationService>();
		return services;
	}
}
