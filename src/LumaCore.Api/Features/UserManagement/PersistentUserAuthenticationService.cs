// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Globalization;

using LumaCore.Core.Cryptography;
using LumaCore.Data.Services;

namespace LumaCore.Api.Features.UserManagement;

/// <summary>
/// Validates credentials against the persistent LumaCore account store.
/// </summary>
sealed class PersistentUserAuthenticationService(
    IUserDataService userData,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider) : IUserAuthenticationService
{
    public async Task<AuthenticatedUser?> AuthenticateAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            return null;

        var user = await userData
            .GetUserForAuthenticationAsync(username, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
            return null;

        bool needsRehash;
        bool verified;
        try
        {
            verified = passwordHasher.Verify(password.AsSpan(), user.PasswordHash.AsSpan(), out needsRehash);
        }
        catch (ArgumentException)
        {
            // An empty or invalid stored hash must never authenticate an account.
            return null;
        }
        catch (FormatException)
        {
            // Corrupt legacy hash: deny access and require a controlled credential reset.
            return null;
        }
        catch (NotSupportedException)
        {
            // Unknown hash algorithm: deny access rather than silently downgrade.
            return null;
        }

        if (!verified)
            return null;

        string? replacementHash = needsRehash
            ? passwordHasher.Hash(password.AsSpan())
            : null;

        bool recorded = await userData
            .RecordSuccessfulLoginAsync(
                user.Id,
                timeProvider.GetUtcNow().UtcDateTime,
                replacementHash,
                cancellationToken)
            .ConfigureAwait(false);

        if (!recorded)
            return null;

        string[] roles = user.UserRoles
            .Select(userRole => userRole.Role?.Name)
            .Where(role => !string.IsNullOrWhiteSpace(role))
            .Select(role => role!)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return new AuthenticatedUser(
            user.Id.Value.ToString(CultureInfo.InvariantCulture),
            user.Username,
            Array.AsReadOnly(roles));
    }
}
