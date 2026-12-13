// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
using Luma.AI.Core.Contracts;
using Luma.AI.Core.Memory;
using Microsoft.Extensions.DependencyInjection;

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
}
