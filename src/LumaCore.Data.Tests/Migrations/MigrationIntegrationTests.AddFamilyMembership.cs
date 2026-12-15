// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Data.Tests.Infrastructure;

using Xunit;

namespace LumaCore.Data.Tests.Migrations;

/// <summary>Migration coverage for persisted family tenants and account memberships.</summary>
public sealed partial class MigrationIntegrationTests
{
    private const string AddFamilyMembershipMigrationId = "20261216000100_AddFamilyMembership";

    [Fact]
    public async Task AddFamilyMembership_Up_CreatesFamilyTablesAndIndex()
    {
        IntegrationTestHarness harness = await CreateHarnessAsync();
        try
        {
            await harness.Migrator.MigrateAsync(AddFamilyMembershipMigrationId);

            string[] tables = await harness.GetUserTableNamesAsync();
            string[] expectedTables = sAddResourcesExpectedTables
                .Append("Families")
                .Append("FamilyMemberships")
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();

            Assert.Equal(expectedTables, tables);

            string[] indexes = await harness.GetExplicitIndexNamesAsync();
            string[] expectedIndexes = sAddResourcesExpectedIndexes
                .Append("IX_FamilyMemberships_UserId_IsActive")
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();

            Assert.Equal(expectedIndexes, indexes);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }

    [Fact]
    public async Task AddFamilyMembership_Down_RemovesFamilyTables()
    {
        IntegrationTestHarness harness = await CreateHarnessAsync();
        try
        {
            await harness.Migrator.MigrateAsync(AddFamilyMembershipMigrationId);
            await harness.Migrator.MigrateAsync(AddResourcesMigrationId);

            string[] tables = await harness.GetUserTableNamesAsync();
            Assert.Equal(sAddResourcesExpectedTables, tables);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }
}
