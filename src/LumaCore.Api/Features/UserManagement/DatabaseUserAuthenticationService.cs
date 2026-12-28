// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Globalization;

using LumaCore.Core.Cryptography;
using LumaCore.Data.Services;

namespace LumaCore.Api.Features.UserManagement;

/// <summary>
/// Authenticates accounts against the persistent LumaCore user store.
/// </summary>
/// <remarks>
/// Usernames are lookup/display attributes. The returned token subject is the immutable database UserId,
/// not the mutable username. Roles are resolved from the persistent role assignments on every login.
/// </remarks>
sealed class DatabaseUserAuthenticationService(
    IUserDataService userDataService,
    IRoleDataService roleDataService,
    IPasswordHasher passwordHasher) : IUserAuthenticationService
{
    public async Task<AuthenticatedUser?> AuthenticateAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            return null;

        var user = await userDataService
            .GetUserByUsernameAsync(username, cancellationToken)
            .ConfigureAwait(false);

        if (user is null || string.IsNullOrEmpty(user.PasswordHash))
            return null;

        bool verified;
        try
        {
            verified = passwordHasher.Verify(password.AsSpan(), user.PasswordHash.AsSpan());
        }
        catch (FormatException)
        {
            // A malformed persisted hash must never authenticate an account.
            return null;
        }
        catch (NotSupportedException)
        {
            // An unsupported hash algorithm must never authenticate an account.
            return null;
        }

        if (!verified)
            return null;

        IReadOnlyList<string> roles = await roleDataService
            .GetRoleNamesByUserIdAsync(user.Id, cancellationToken)
            .ConfigureAwait(false);

        string subject = user.Id.Value.ToString(CultureInfo.InvariantCulture);
        return new AuthenticatedUser(subject, user.Username, roles);
    }
}
