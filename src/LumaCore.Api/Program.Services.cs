// Copyright (c) 2025-2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Api.Features.ApiVersioning;
using LumaCore.Api.Features.Auth;
using LumaCore.Api.Features.Cors;
using LumaCore.Api.Features.Data;
using LumaCore.Api.Features.ErrorHandling;
using LumaCore.Api.Features.Health;
using LumaCore.Api.Features.HttpsRedirection;
using LumaCore.Api.Features.OpenApi;
using LumaCore.Api.Features.ProxyHeaders;
using LumaCore.Api.Features.SecurityHeaders;
using LumaCore.Api.Features.StreamBufferPool;
using LumaCore.Api.Features.System;
using LumaCore.Api.Features.UserManagement;
using LumaCore.Api.Features.Families;
using LumaCore.Api.Features.Universe;
using LumaCore.BackgroundProcessing;
using Luma.AI.Core.Contracts;
using Luma.AI.Core.Memory;

using LumaCore.Configuration;

namespace LumaCore.Api;

public static partial class Program
{
	/// <summary>
	/// Registers all services, options, and health checks used by the LumaCore API.
	/// </summary>
	/// <param name="builder">The <see cref="WebApplicationBuilder"/> used to register services.</param>
	private static void ConfigureServices(WebApplicationBuilder builder)
	{
		builder.AddStreamBufferPoolFeature();
		builder.Services.AddProblemDetails();
		builder.AddErrorHandlingFeature();
		builder.Services.AddResponseCompression(options => options.EnableForHttps = true);
		builder.AddProxyHeadersFeature();
		builder.AddCorsFeature();
		builder.AddSecurityHeadersFeature();
		builder.AddDataFeature();
		builder.AddUserManagementFeature();
		builder.AddAuthFeature();

		// Both authorization policies are host-owned and request-scoped.
		builder.Services.AddHttpContextAccessor();
		builder.Services.AddScoped<LumaCore.FamilyContracts.ILumaFamilyContextResolver, LumaFamilyContextResolver>();
		builder.Services.AddScoped<ILumaObservatoryReadAccessPolicy, PersistedObservatoryReadAccessPolicy>();

		// The durable Universe store is process-wide; request authorization is not.
		string universeDatabasePath = builder.Configuration["Universe:DatabasePath"]
			?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "universe.db");
		builder.Services.AddSingleton<IUniverseWorldStore>(
			_ => new SqliteUniverseWorldStore(universeDatabasePath));

		builder.AddOpenApiFeature();
		builder.AddApiVersioningFeature();
		builder.AddHealthFeature();
		builder.AddHttpsRedirectionFeature();
		builder.AddSystemFeature();
		builder.Services.AddWorkQueueProcessor(builder.Configuration);
		builder.Services.ValidateOptionsRegistrations();
	}
}
