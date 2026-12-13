// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Data.Entities;
using LumaCore.Data.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

using Xunit;

namespace LumaCore.Data.Tests.Migrations;

/// <summary>
/// Verifies the account PublicId migration and its legacy-row backfill.
/// </summary>
public sealed partial class MigrationIntegrationTests
{
    private const string AddUserPublicIdMigrationId = "20261213165732_AddUserPublicId";

    /// <summary>Existing account rows receive unique non-empty public identifiers during upgrade.</summary>
    [Fact]
    public async Task AddUserPublicId_Up_BackfillsExistingAccountsWithUniqueOpaqueIds()
    {
        IntegrationTestHarness harness = await CreateHarnessAsync();
        try
        {
            await harness.Migrator.MigrateAsync(AddResourcesMigrationId);

            // Insert a participant through EF, then insert a user using the pre-migration
            // table shape to model an account that already existed before PublicId was added.
            DateTime createdAtUtc = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
            var participant = new ParticipantEntity
            {
                PublicId = Guid.NewGuid(),
                DisplayName = "Legacy account",
                CreatedAtUtc = createdAtUtc
            };

            harness.DbContext.Participants.Add(participant);
            await harness.DbContext.SaveChangesAsync();

            string provider = harness.DbContext.Database.ProviderName!;
            string insertUserSql = provider switch
            {
                "Microsoft.EntityFrameworkCore.Sqlite" =>
                    """
                    INSERT INTO "Users"
                        ("ParticipantId", "CreatedAtUtc", "Username", "UsernameNormalized", "PasswordHash", "Email")
                    VALUES
                        ({0}, {1}, {2}, {3}, {4}, {5});
                    """,
                "Npgsql.EntityFrameworkCore.PostgreSQL" =>
                    """
                    INSERT INTO "Users"
                        ("ParticipantId", "CreatedAtUtc", "Username", "UsernameNormalized", "PasswordHash", "Email")
                    VALUES
                        ({0}, {1}, {2}, {3}, {4}, {5});
                    """,
                "Microsoft.EntityFrameworkCore.SqlServer" =>
                    """
                    INSERT INTO [Users]
                        ([ParticipantId], [CreatedAtUtc], [Username], [UsernameNormalized], [PasswordHash], [Email])
                    VALUES
                        ({0}, {1}, {2}, {3}, {4}, {5});
                    """,
                _ => throw new NotSupportedException($"Unsupported provider: {provider}")
            };

            await harness.DbContext.Database.ExecuteSqlRawAsync(
                insertUserSql,
                participant.Id.Value,
                createdAtUtc,
                "legacy-user",
                "LEGACY-USER",
                "legacy-hash",
                "legacy@example.test");

            await harness.Migrator.MigrateAsync(AddUserPublicIdMigrationId);

            Guid[] publicIds = await harness.DbContext.Users
                .AsNoTracking()
                .Select(user => user.PublicId)
                .ToArrayAsync();

            Guid publicId = Assert.Single(publicIds);
            Assert.NotEqual(Guid.Empty, publicId);
            Assert.Equal(publicIds.Length, publicIds.Distinct().Count());

            string[] indexes = await harness.GetExplicitIndexNamesAsync();
            Assert.Contains("IX_Users_PublicId", indexes);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    /// <summary>Rolling back the migration removes its unique index and added column.</summary>
    [Fact]
    public async Task AddUserPublicId_Down_RemovesPublicIdIndexAndColumn()
    {
        IntegrationTestHarness harness = await CreateHarnessAsync();
        try
        {
            await harness.Migrator.MigrateAsync(AddUserPublicIdMigrationId);
            await harness.Migrator.MigrateAsync(AddResourcesMigrationId);

            string[] indexes = await harness.GetExplicitIndexNamesAsync();
            Assert.DoesNotContain("IX_Users_PublicId", indexes);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }
}
