// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
using LumaCore.Data.Tests.Infrastructure;
using Xunit;

namespace LumaCore.Data.Tests.Migrations;

/// <summary>Verifies creation and rollback of the private family membership schema.</summary>
public sealed partial class MigrationIntegrationTests
{
    private const string AddFamilyMembershipMigrationId = "20261213172534_AddFamilyMembership";

    [Fact]
    public async Task AddFamilyMembership_Up_CreatesFamilyMembershipAndAuditTablesAndIndexes()
    {
        IntegrationTestHarness harness = await CreateHarnessAsync();
        try
        {
            await harness.Migrator.MigrateAsync(AddFamilyMembershipMigrationId);

            string[] tables = await harness.GetUserTableNamesAsync();
            Assert.Contains("Families", tables);
            Assert.Contains("FamilyMemberships", tables);
            Assert.Contains("FamilyAuditEvents", tables);

            string[] indexes = await harness.GetExplicitIndexNamesAsync();
            Assert.Contains("IX_Families_PublicId", indexes);
            Assert.Contains("IX_FamilyMemberships_FamilyId_UserId", indexes);
            Assert.Contains("IX_FamilyMemberships_OneActiveOwner", indexes);
            Assert.Contains("IX_FamilyAuditEvents_FamilyId_OccurredAtUtc", indexes);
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
            await harness.Migrator.MigrateAsync(AddUserPublicIdMigrationId);

            string[] tables = await harness.GetUserTableNamesAsync();
            Assert.DoesNotContain("Families", tables);
            Assert.DoesNotContain("FamilyMemberships", tables);
            Assert.DoesNotContain("FamilyAuditEvents", tables);
        }
        finally
        {
            await harness.DisposeAsync();
        }
    }
}
