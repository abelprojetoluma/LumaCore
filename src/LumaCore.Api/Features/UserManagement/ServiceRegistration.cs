// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Api.Features.Auth;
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
		services.AddOptions<PasswordHashingOptions>()
			.Bind(configuration.GetSection(PasswordHashingOptions.SectionName))
			.Validate(options =>
			{
				try
				{
					options.ThrowIfInvalid();
					return true;
				}
				catch (global::System.ComponentModel.DataAnnotations.ValidationException)
				{
					return false;
				}
			})
			.ValidateOnStart();

		services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
		services.AddScoped<IUserAuthenticationService, PersistentUserAuthenticationService>();
		services.AddScoped<IFamilyAccountProvisioningAuthorizer, PersistedFamilyAccountProvisioningAuthorizer>();
		services.AddScoped<IFamilyAccountProvisioningService, FamilyAccountProvisioningService>();
		services.AddOptions<FamilyInvitationOptions>()
			.Bind(configuration.GetSection(FamilyInvitationOptions.SectionName))
			.Validate(options => options.IsValid(), "Family invitation lifetime must be positive and no greater than seven days.")
			.ValidateOnStart();
		services.AddScoped<FamilyInvitationService>();
		return services;
	}
}
