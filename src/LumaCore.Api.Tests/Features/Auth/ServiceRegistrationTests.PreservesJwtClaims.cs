// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Api.Features.Auth;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Xunit;

namespace LumaCore.Api.Tests.Features.Auth;

public sealed partial class ServiceRegistrationTests
{
    [Fact]
    public void AddAuthFeatureCore_PreservesLiteralJwtClaimNames()
    {
        WebApplicationBuilder builder = CreateTestBuilder();
        builder.Configuration.AddInMemoryCollection(CreateValidJwtConfiguration());
        builder.Services.AddAuthFeatureCore(builder.Configuration);
        using WebApplication app = builder.Build();

        JwtBearerOptions options = app.Services
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);

        Assert.False(options.MapInboundClaims);
    }
}
