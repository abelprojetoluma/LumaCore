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
using Luma.AI.Core.Runtime;

using LumaCore.Configuration;

namespace LumaCore.Api;

public static partial class Program
{
	/// <summary>
	/// Registers all services, options, and health checks used by the LumaCore API.
	/// </summary>
	/// <param name="builder">The <see cref="WebApplicationBuilder"/> used to register services.</param>
	/// <remarks>
	///     <para>
	///     This method configures:
	///     <list type="bullet">
	///         <item>ProblemDetails for RFC 7807 compliant error responses</item>
	///         <item>Response compression for HTTPS</item>
	///         <item>CORS policy for development</item>
	///         <item>Swagger/OpenAPI documentation</item>
	///         <item>Configuration options with validation</item>
	///         <item>Health check infrastructure for all subsystems</item>
	///     </list>
	///     </para>
	/// </remarks>
	private static void ConfigureServices(WebApplicationBuilder builder)
	{
		// Register the Stream Buffer Pool feature for efficient memory management for streaming responses.
		// This provides a shared pool of reusable buffers for streaming large responses without excessive
		// allocations. Used in conjunction with MemoryBlockStream for streaming model responses and file
		// downloads.
		builder.AddStreamBufferPoolFeature();

		// Register ProblemDetails services for RFC 7807 compliant error responses.
		// This enables consistent, machine-readable error payloads across all endpoints.
		// Unhandled exceptions, validation errors, and status codes are automatically
		// transformed into structured JSON responses with type, title, status, detail.
		builder.Services.AddProblemDetails();

		// Register the Error Handling feature for centralized exception handling.
		// This adds LumaCoreExceptionHandler which converts unhandled exceptions into
		// ProblemDetails with LumaCore-specific URN error types and trace IDs.
		builder.AddErrorHandlingFeature();

		// Enable HTTP response compression for HTTPS traffic.
		builder.Services.AddResponseCompression(options =>
		{
			options.EnableForHttps = true;
		});

		// Register proxy headers, CORS and security headers.
		builder.AddProxyHeadersFeature();
		builder.AddCorsFeature();
		builder.AddSecurityHeadersFeature();

		// Register database services with Entity Framework Core.
		builder.AddDataFeature();

		// Register persistent user management before authentication.
		builder.AddUserManagementFeature();

		// Register authentication and authorization services and configure JWT bearer.
		builder.AddAuthFeature();

		// Both authorization policies are host-owned and request-scoped.
		builder.Services.AddHttpContextAccessor();
		builder.Services.AddScoped<LumaCore.FamilyContracts.ILumaFamilyContextResolver, LumaFamilyContextResolver>();
		builder.Services.AddScoped<ILumaObservatoryReadAccessPolicy, PersistedObservatoryReadAccessPolicy>();

		// The Observatório Vivo catalog is durable and read-only at this API boundary.
		// Its writer port is registered for trusted runtime workflows, never exposed as an HTTP endpoint.
		string observatoryDatabasePath = builder.Configuration["Universe:ObservatoryDatabasePath"]
			?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "observatory.db");
		builder.Services.AddSingleton<SqliteLumaDimensionCatalog>(
			_ => new SqliteLumaDimensionCatalog(observatoryDatabasePath));
		builder.Services.AddSingleton<ILumaDimensionCatalog>(
			serviceProvider => serviceProvider.GetRequiredService<SqliteLumaDimensionCatalog>());
		builder.Services.AddSingleton<ILumaDimensionCatalogWriter>(
			serviceProvider => serviceProvider.GetRequiredService<SqliteLumaDimensionCatalog>());
		builder.Services.AddScoped<LumaObservatoryQueryService>();

		// Register the durable Universe store as a process-wide, thread-safe SQLite service.
		// World/family authorization is deliberately NOT handled by this singleton: it remains
		// request-scoped and must be resolved from the authenticated family context.
		string universeDatabasePath = builder.Configuration["Universe:DatabasePath"]
			?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "universe.db");
		builder.Services.AddSingleton<IUniverseWorldStore>(
			_ => new SqliteUniverseWorldStore(universeDatabasePath));

		// Native OpenAPI document generation (.NET 10).
		builder.AddOpenApiFeature();

		// Register API versioning services.
		builder.AddApiVersioningFeature();

		// Register health checks infrastructure.
		builder.AddHealthFeature();

		// Register HTTPS redirection feature.
		builder.AddHttpsRedirectionFeature();

		// Register the System feature for diagnostic endpoints.
		builder.AddSystemFeature();

		// Register the WorkQueueProcessor background processing service.
		builder.Services.AddWorkQueueProcessor(builder.Configuration);

		// Validate all LumaCore Options registrations.
		builder.Services.ValidateOptionsRegistrations();
	}
}
