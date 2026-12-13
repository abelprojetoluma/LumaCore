// Copyright (c) 2025 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Globalization;
using System.Reflection;

using LumaCore.Core;

using Serilog;

namespace LumaCore.Api;

/// <summary>
/// Entry point of the LumaCore API application.
/// Wires up logging, services, HTTP pipeline and starts the server.
/// </summary>
public static partial class Program
{
	/// <summary>
	/// Application entry method. Builds and starts the ASP.NET Core web host.
	/// </summary>
	/// <param name="args">Optional command-line arguments.</param>
	public static async Task Main(string[] args)
	{
		// -------------------------------------------------------
		// 0. Build-time OpenAPI document generation detection
		// -------------------------------------------------------
		// During build-time document generation, use safe development defaults.
		bool isDocumentGeneration =
				Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider" ||
				string.Equals(
					Environment.GetEnvironmentVariable("DOTNET_GENERATE_ASPNETCORE_OPENAPI"),
					"true",
					StringComparison.OrdinalIgnoreCase);
		if (isDocumentGeneration)
		{
			Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
			Environment.SetEnvironmentVariable("Database__ConnectionString", "Data Source=:memory:");
		}

		Log.Logger = new LoggerConfiguration()
			.MinimumLevel.Information()
			.WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
			.CreateBootstrapLogger();

		FailFast.TerminationRequested += (message, exception) =>
		{
			if (exception != null)
				Log.Fatal(exception, "Application terminating due to fatal error: {Message}", message);
			else
				Log.Fatal("Application terminating: {Message}", message);
			Log.CloseAndFlush();
		};

		try
		{
			Log.Information("Starting LumaCore.Api...");
			WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
			ConfigureSerilog(builder);
			ConfigureServices(builder);
			WebApplication app = builder.Build();
			ConfigurePipeline(app);

			if (!isDocumentGeneration)
			{
				Log.Information(
					"LumaCore API ready to accept requests on {Url}",
					app.Urls.FirstOrDefault() ?? "http://localhost:5080");
			}

			await app.RunAsync();
		}
		catch (Exception ex)
		{
			Log.Fatal(ex, "LumaCore.Api terminated unexpectedly");

			// Do not swallow startup exceptions during OpenAPI discovery. The
			// hosting resolver must see the original exception instead of the
			// misleading "entry point exited without ever building an IHost".
			if (isDocumentGeneration)
				throw;
		}
		finally
		{
			await Log.CloseAndFlushAsync().ConfigureAwait(false);
		}
	}
}
