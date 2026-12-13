// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/abelprojetoluma/LumaCore

using System.Globalization;
using System.Security.Claims;
using LumaCore.Api.Contracts.Auth;

namespace LumaCore.Api.Features.Auth;

/// <summary>
/// HTTP implementation of <see cref="ILumaAuthenticatedSessionAccessor"/>.
/// </summary>
internal sealed class LumaAuthenticatedSessionAccessor : ILumaAuthenticatedSessionAccessor
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ITokenRevocationService _revocationService;
    private readonly TimeProvider _timeProvider;

    public LumaAuthenticatedSessionAccessor(
        IHttpContextAccessor httpContextAccessor,
        ITokenRevocationService revocationService,
        TimeProvider timeProvider)
    {
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
        _revocationService = revocationService ?? throw new ArgumentNullException(nameof(revocationService));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async ValueTask<LumaAuthenticatedSession?> GetCurrentAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ClaimsPrincipal? principal = _httpContextAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
            return null;

        // A display name is not a durable identity. Accept only the JWT subject
        // (or its validated inbound-mapped equivalent), never Identity.Name.
        string? subject = principal.FindFirst("sub")?.Value
            ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        string? tokenId = principal.FindFirst("jti")?.Value;
        string? expiryClaim = principal.FindFirst("exp")?.Value
            ?? principal.FindFirst(ClaimTypes.Expiration)?.Value;

        if (string.IsNullOrWhiteSpace(subject) ||
            string.IsNullOrWhiteSpace(tokenId) ||
            !long.TryParse(expiryClaim, NumberStyles.None, CultureInfo.InvariantCulture, out long expiryUnix))
            return null;

        DateTimeOffset expiresAtUtc;
        try
        {
            expiresAtUtc = DateTimeOffset.FromUnixTimeSeconds(expiryUnix);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }

        if (expiresAtUtc <= _timeProvider.GetUtcNow())
            return null;

        // Re-check revocation at the point the trusted host asks for the session.
        // Any storage failure propagates; callers must fail closed rather than trust stale identity.
        if (await _revocationService.IsRevokedAsync(tokenId, cancellationToken).ConfigureAwait(false))
            return null;

        string[] roles = principal.FindAll(ClaimTypes.Role)
            .Concat(principal.FindAll("role"))
            .Select(claim => claim.Value)
            .Where(role => !string.IsNullOrWhiteSpace(role))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return new LumaAuthenticatedSession(
            subject,
            tokenId,
            expiresAtUtc,
            Array.AsReadOnly(roles));
    }
}
