// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Data.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Xunit;

namespace LumaCore.Data.Tests;

public sealed partial class LumaCoreDbContextTests
{
	[Fact]
	public void Model_WhenInspectingFamily_UsesPersistentPublicIdentity()
	{
		IEntityType family = mFixture.DbContext.Model.FindEntityType(typeof(FamilyEntity))!;

		Assert.Equal("Families", family.GetTableName());
		Assert.NotNull(family.FindProperty(nameof(FamilyEntity.Id))!.GetValueConverter());
		Assert.Equal(typeof(long), family.FindProperty(nameof(FamilyEntity.Id))!.GetValueConverter()!.ProviderClrType);
		Assert.Equal(100, family.FindProperty(nameof(FamilyEntity.Name))!.GetMaxLength());

		IReadOnlyIndex publicIdIndex = family.GetIndexes()
			.Single(index => index.GetDatabaseName() == "IX_Families_PublicId");
		Assert.True(publicIdIndex.IsUnique);
	}

	[Fact]
	public void Model_WhenInspectingFamilyMembership_UsesCompositeFamilyUserKey()
	{
		IEntityType membership = mFixture.DbContext.Model.FindEntityType(typeof(FamilyMembershipEntity))!;

		Assert.Equal("FamilyMemberships", membership.GetTableName());
		IKey primaryKey = membership.FindPrimaryKey()!;
		Assert.Equal(
			new[] { nameof(FamilyMembershipEntity.FamilyId), nameof(FamilyMembershipEntity.UserId) },
			primaryKey.Properties.Select(property => property.Name).ToArray());

		IReadOnlyIndex lookupIndex = membership.GetIndexes()
			.Single(index => index.GetDatabaseName() == "IX_FamilyMemberships_UserId_Status");
		Assert.Equal(
			new[] { nameof(FamilyMembershipEntity.UserId), nameof(FamilyMembershipEntity.Status) },
			lookupIndex.Properties.Select(property => property.Name).ToArray());
	}

	[Fact]
	public void Model_WhenInspectingFamilyMembership_RestrictsUserDeletion()
	{
		IEntityType membership = mFixture.DbContext.Model.FindEntityType(typeof(FamilyMembershipEntity))!;

		IForeignKey familyForeignKey = membership.GetForeignKeys()
			.Single(foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(FamilyEntity));
		IForeignKey userForeignKey = membership.GetForeignKeys()
			.Single(foreignKey => foreignKey.PrincipalEntityType.ClrType == typeof(UserEntity));

		Assert.Equal(DeleteBehavior.Cascade, familyForeignKey.DeleteBehavior);
		Assert.Equal(DeleteBehavior.Restrict, userForeignKey.DeleteBehavior);
	}
}
