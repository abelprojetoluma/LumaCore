// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
using Luma.AI.Core.Contracts;
using Luma.AI.Core.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LumaCore.LumaAIAdapter;

/// <summary>Dependency-injection registration for the trusted Luma.AI adapter.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the host authorization provider and memory access factory.
    /// The host must register a persistent ILumaScopedMemoryStore implementation separately.
    /// </summary>
    public static IServiceCollection AddLumaAIAdapter(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<ILumaMemoryAuthorizationProvider, LumaMemoryAuthorizationProvider>();
        services.AddScoped<LumaMemoryAccessFactory>();
        return services;
    }

    /// <summary>
    /// Registers the adapter with the Luma.AI SQLite store for a single application host.
    /// The database path is mandatory; no ephemeral or default production path is selected.
    /// </summary>
    public static IServiceCollection AddLumaAIAdapter(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var databasePath = configuration["LumaAI:Memory:DatabasePath"];
        if (string.IsNullOrWhiteSpace(databasePath))
            throw new InvalidOperationException(
                "Configuration 'LumaAI:Memory:DatabasePath' is required to enable persistent Luma.AI memory.");

        services.TryAddSingleton<ILumaScopedMemoryStore>(
            _ => new SqliteLumaMemoryStore(databasePath));

        return services.AddLumaAIAdapter();
    }
}
