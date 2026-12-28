// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using System.Reflection;

using LumaCore.Api.Features.UserManagement;
using LumaCore.Core.Cryptography;
using LumaCore.Data;
using LumaCore.Data.Entities;
using LumaCore.Data.Security;
using LumaCore.Data.Services;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Xunit;

namespace LumaCore.Api.Tests.Features.UserManagement;

/// <summary>
/// Exercises persistent credential lookup and stable subject creation against a real SQLite database.
/// </summary>
public sealed class DatabaseUserAuthenticationSqliteTests
{
    [Fact]
    public async Task AuthenticateAsync_UsesPersistedUserAndReturnsDatabaseIdAsSubject()
    {
        // Arrange
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync().ConfigureAwait(false);

        var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
            .UseSqlite(connection)
            .Options;

        var db = new LumaCoreDbContext(options);

        try
        {
            await db.Database.EnsureCreatedAsync().ConfigureAwait(false);

            var hasher = new Pbkdf2PasswordHasher(new PasswordHashingOptions
            {
                Iterations = PasswordHashingOptions.MinAllowedIterations
            });

            var dataService = new LumaCoreDataService(
                db,
                Options.Create(new DatabaseOptions()),
                DispatchProxy.Create<IResourceService, UnusedDependencyProxy>(),
                DispatchProxy.Create<ISecretProtector, UnusedDependencyProxy>(),
                TimeProvider.System);

            const string username = "sqlite-family-member";
            const string password = "correct-sqlite-password";

            UserEntity persistedUser = await dataService.CreateUserWithParticipantAsync(
                "SQLite Family Member",
                username,
                null,
                hasher.Hash(password.AsSpan()),
                assignDefaultUserRole: false).ConfigureAwait(false);

            var authentication = new DatabaseUserAuthenticationService(
                dataService,
                dataService,
                hasher);

            // Act
            AuthenticatedUser? authenticated = await authentication.AuthenticateAsync(
                username,
                password).ConfigureAwait(false);

            // Assert
            Assert.NotNull(authenticated);
            Assert.Equal(
                persistedUser.Id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                authenticated.Subject);
            Assert.Equal(username, authenticated.Username);
            Assert.Empty(authenticated.Roles);
        }
        finally
        {
            await db.DisposeAsync().ConfigureAwait(false);
            await connection.DisposeAsync().ConfigureAwait(false);
        }
    }

    [Fact]
    public async Task AuthenticateAsync_WrongPasswordAgainstSqlite_ReturnsNull()
    {
        // Arrange
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync().ConfigureAwait(false);

        var options = new DbContextOptionsBuilder<LumaCoreDbContext>()
            .UseSqlite(connection)
            .Options;

        var db = new LumaCoreDbContext(options);

        try
        {
            await db.Database.EnsureCreatedAsync().ConfigureAwait(false);

            var hasher = new Pbkdf2PasswordHasher(new PasswordHashingOptions
            {
                Iterations = PasswordHashingOptions.MinAllowedIterations
            });

            var dataService = new LumaCoreDataService(
                db,
                Options.Create(new DatabaseOptions()),
                DispatchProxy.Create<IResourceService, UnusedDependencyProxy>(),
                DispatchProxy.Create<ISecretProtector, UnusedDependencyProxy>(),
                TimeProvider.System);

            await dataService.CreateUserWithParticipantAsync(
                "SQLite Family Member",
                "sqlite-family-member",
                null,
                hasher.Hash("correct-sqlite-password".AsSpan()),
                assignDefaultUserRole: false).ConfigureAwait(false);

            var authentication = new DatabaseUserAuthenticationService(
                dataService,
                dataService,
                hasher);

            // Act
            AuthenticatedUser? authenticated = await authentication.AuthenticateAsync(
                "sqlite-family-member",
                "wrong-sqlite-password").ConfigureAwait(false);

            // Assert
            Assert.Null(authenticated);
        }
        finally
        {
            await db.DisposeAsync().ConfigureAwait(false);
            await connection.DisposeAsync().ConfigureAwait(false);
        }
    }

    public class UnusedDependencyProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            throw new NotSupportedException(
                $"This dependency is not expected to be called by the authentication test: {targetMethod?.Name}");
        }
    }
}
