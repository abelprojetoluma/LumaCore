// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Core.Cryptography;
using LumaCore.Data;

using Microsoft.EntityFrameworkCore;

namespace LumaCore.Api.Features.UserManagement;

/// <summary>
/// Authenticates persisted user accounts using the canonical normalized username and password hashes.
/// </summary>
/// <remarks>
/// The service deliberately does not create accounts or grant roles. Account provisioning and family
/// membership assignment remain separate, explicitly authorized workflows.
/// </remarks>
sealed class DatabaseUserAuthenticationService : IUserAuthenticationService
{
    private readonly LumaCoreDbContext mDbContext;
    private readonly IPasswordHasher mPasswordHasher;
    private readonly TimeProvider mTimeProvider;

    public DatabaseUserAuthenticationService(
        LumaCoreDbContext dbContext,
        IPasswordHasher passwordHasher,
        TimeProvider timeProvider)
    {
        mDbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        mPasswordHasher = passwordHasher ?? throw new ArgumentNullException(nameof(passwordHasher));
        mTimeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<AuthenticatedUser?> AuthenticateAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            return null;

        string normalizedUsername = username.Trim().ToUpperInvariant();

        var user = await mDbContext.Users
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
            .SingleOrDefaultAsync(
                u => u.UsernameNormalized == normalizedUsername,
                cancellationToken)
            .ConfigureAwait(false);

        if (user is null || string.IsNullOrEmpty(user.PasswordHash))
            return null;

        bool valid;
        bool needsRehash;
        try
        {
            valid = mPasswordHasher.Verify(password.AsSpan(), user.PasswordHash.AsSpan(), out needsRehash);
        }
        catch (FormatException)
        {
            // A corrupt or legacy unsupported credential must never authenticate.
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }

        if (!valid)
            return null;

        if (needsRehash)
            user.PasswordHash = mPasswordHasher.Hash(password.AsSpan());

        user.LastLoginAtUtc = mTimeProvider.GetUtcNow().UtcDateTime;
        await mDbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        string[] roles = user.UserRoles
            .Where(assignment => assignment.Role is not null)
            .Select(assignment => assignment.Role!.Name)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return new AuthenticatedUser(user.Username, roles);
    }
}
