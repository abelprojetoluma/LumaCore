// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Security.Claims;

using LumaCore.Api.Features.ApiVersioning;
using LumaCore.Data;
using LumaCore.FamilyContracts;

using Microsoft.EntityFrameworkCore;

namespace LumaCore.Api.Features.Universe;

/// <summary>
/// Maps read-only family-scoped Universe discovery endpoints.
/// Mutating commands remain unavailable until durable approval and single-use execution are implemented.
/// </summary>
static class EndpointMapping
{
    /// <summary>Maps authenticated family-scoped Universe endpoints.</summary>
    public static RouteGroupBuilder MapUniverseFamilyFeature(this RouteGroupBuilder endpoints)
    {
        RouteGroupBuilder universe = endpoints
            .MapGroup("/families/{familyId:guid}/universe")
            .WithTags("Universe")
            .RequireAuthorization();

        universe.MapGet(
                "/binding",
                async (
                    Guid familyId,
                    ClaimsPrincipal principal,
                    ILumaFamilyContextResolver familyContextResolver,
                    LumaCoreDbContext dbContext,
                    CancellationToken cancellationToken) =>
                {
                    // The route family ID selects a context; it is never proof of membership.
                    LumaFamilyContext? familyContext = await familyContextResolver
                        .ResolveAsync(principal, familyId, cancellationToken)
                        .ConfigureAwait(false);

                    if (familyContext is null)
                    {
                        return Results.Forbid();
                    }

                    string? worldId = await dbContext.FamilyWorldBindings
                        .AsNoTracking()
                        .Where(binding =>
                            binding.Family != null &&
                            binding.Family.PublicId == familyContext.FamilyId &&
                            binding.RevokedAtUtc == null)
                        .Select(binding => binding.WorldId)
                        .SingleOrDefaultAsync(cancellationToken)
                        .ConfigureAwait(false);

                    return worldId is null
                        ? Results.NotFound()
                        : Results.Ok(new FamilyUniverseBindingResponse(familyContext.FamilyId, worldId));
                })
            .MapToApiVersion(ApiVersions.V1)
            .Produces<FamilyUniverseBindingResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .WithSummary("Gets the authenticated family's active Universe world binding.")
            .WithDescription(
                "Resolves the family from the authenticated principal and persisted active membership. " +
                "The family identifier in the route is only a selector; it grants no authority by itself. " +
                "Returns no world data and exposes no mutation operation.")
            .WithName("GetFamilyUniverseBinding");

        return universe;
    }

    /// <summary>Public, non-sensitive representation of the active family-to-world binding.</summary>
    public sealed record FamilyUniverseBindingResponse(Guid FamilyId, string WorldId);
}
