// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Security.Claims;

using Luma.AI.Core.Runtime;
using Luma.AI.Core.Models.Universe;
using LumaCore.Api.Features.ApiVersioning;
using LumaCore.Data;
using LumaCore.FamilyContracts;

using Microsoft.EntityFrameworkCore;

namespace LumaCore.Api.Features.Universe;

/// <summary>
/// Maps authenticated read-only Universe discovery endpoints.
/// Mutating commands remain unavailable until durable approval and single-use execution are implemented.
/// </summary>
static class EndpointMapping
{
    /// <summary>Maps authenticated family-scoped and global Observatory read endpoints.</summary>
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
                    LumaFamilyContext? familyContext = await familyContextResolver
                        .ResolveAsync(principal, familyId, cancellationToken)
                        .ConfigureAwait(false);

                    if (familyContext is null)
                        return Results.Forbid();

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
                "The family identifier in the route is only a selector. Membership is resolved from the authenticated principal. " +
                "Returns no world data and exposes no mutation operation.")
            .WithName("GetFamilyUniverseBinding");

        RouteGroupBuilder observatory = endpoints
            .MapGroup("/universe/observatory")
            .WithTags("Universe Observatory")
            .RequireAuthorization();

        observatory.MapGet(
                "/dimensions",
                async Task<IResult> (
                    string? continuationToken,
                    int? pageSize,
                    LumaObservatoryQueryService queryService,
                    CancellationToken cancellationToken) =>
                {
                    int requestedPageSize = pageSize ?? 50;
                    if (requestedPageSize is < 1 or > 200)
                        return Results.BadRequest(new { error = "pageSize must be between 1 and 200." });

                    try
                    {
                        LumaDimensionCatalogPage page = await queryService
                            .ListDimensionsAsync(continuationToken, requestedPageSize, cancellationToken)
                            .ConfigureAwait(false);
                        return Results.Ok(page);
                    }
                    catch (UnauthorizedAccessException)
                    {
                        return Results.Forbid();
                    }
                    catch (ArgumentException)
                    {
                        return Results.BadRequest(new { error = "Invalid continuation token." });
                    }
                })
            .MapToApiVersion(ApiVersions.V1)
            .Produces<LumaDimensionCatalogPage>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .WithSummary("Lists persisted dimensions in the Multiverse Observatório Vivo.")
            .WithDescription(
                "Requires an authenticated principal with the persisted multiverse_observer role. " +
                "Pagination uses an opaque continuation token. This endpoint is read-only.")
            .WithName("ListObservatoryDimensions");

        observatory.MapGet(
                "/dimensions/{dimensionId}",
                async Task<IResult> (
                    string dimensionId,
                    LumaObservatoryQueryService queryService,
                    CancellationToken cancellationToken) =>
                {
                    try
                    {
                        LumaDimensionObservation? observation = await queryService
                            .GetDimensionAsync(dimensionId, cancellationToken)
                            .ConfigureAwait(false);
                        return observation is null
                            ? Results.NotFound()
                            : Results.Ok(observation);
                    }
                    catch (UnauthorizedAccessException)
                    {
                        return Results.Forbid();
                    }
                    catch (ArgumentException)
                    {
                        return Results.BadRequest(new { error = "Invalid dimension identifier." });
                    }
                })
            .MapToApiVersion(ApiVersions.V1)
            .Produces<LumaDimensionObservation>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .WithSummary("Gets one dimension and its portal observations.")
            .WithDescription(
                "Requires the persisted multiverse_observer role. Returns immutable dimension metadata and portal lifecycle observations. " +
                "It does not open, close, create, or modify portals or dimensions.")
            .WithName("GetObservatoryDimension");

        return universe;
    }

    /// <summary>Public, non-sensitive representation of the active family-to-world binding.</summary>
    public sealed record FamilyUniverseBindingResponse(Guid FamilyId, string WorldId);
}
