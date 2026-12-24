// Copyright (c) 2026 LumaCoreTech
// SPDX-License-Identifier: MIT
// Project: https://github.com/LumaCoreTech/LumaCore

using LumaCore.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace LumaCore.Data;

/// <summary>Universe family-binding and approval persistence mappings.</summary>
public sealed partial class LumaCoreDbContext
{
	/// <summary>Configures the explicit family-to-world binding table.</summary>
	private static void ConfigureFamilyWorldBinding(ModelBuilder modelBuilder)
	{
		modelBuilder.Entity<FamilyWorldBindingEntity>(entity =>
		{
			entity.ToTable("FamilyWorldBindings", table =>
			{
				table.HasCheckConstraint(
					"CK_FamilyWorldBindings_Revocation",
					"\"RevokedAtUtc\" IS NULL OR \"RevokedAtUtc\" >= \"CreatedAtUtc\"");
			});

			entity.HasKey(e => e.Id);
			entity.Property(e => e.Id).ValueGeneratedOnAdd();
			entity.Property(e => e.WorldId).HasMaxLength(128).IsRequired();
			entity.Property(e => e.CreatedAtUtc).IsRequired();
			entity.Property(e => e.RevokedAtUtc);

			entity.HasAlternateKey(e => new { e.Id, e.FamilyId })
				.HasName("AK_FamilyWorldBindings_Id_FamilyId");

			entity.HasIndex(e => e.FamilyId)
				.IsUnique()
				.HasDatabaseName("IX_FamilyWorldBindings_FamilyId");
			entity.HasIndex(e => e.WorldId)
				.IsUnique()
				.HasDatabaseName("IX_FamilyWorldBindings_WorldId");

			entity.HasOne(e => e.Family)
				.WithMany()
				.HasForeignKey(e => e.FamilyId)
				.OnDelete(DeleteBehavior.Restrict);
		});
	}

	/// <summary>Configures durable, family-scoped, single-use command approvals.</summary>
	private static void ConfigureUniverseCommandApproval(ModelBuilder modelBuilder)
	{
		modelBuilder.Entity<UniverseCommandApprovalEntity>(entity =>
		{
			entity.ToTable("UniverseCommandApprovals", table =>
			{
				table.HasCheckConstraint(
					"CK_UniverseCommandApprovals_DistinctActors",
					"\"ApproverUserId\" IS NULL OR \"ApproverUserId\" <> \"RequesterUserId\"");
				table.HasCheckConstraint(
					"CK_UniverseCommandApprovals_Expiry",
					"\"ExpiresAtUtc\" > \"CreatedAtUtc\"");
				table.HasCheckConstraint(
					"CK_UniverseCommandApprovals_NonNegativeVersion",
					"\"ExpectedWorldVersion\" >= 0");
			});

			entity.HasKey(e => e.Id);
			entity.Property(e => e.Id).ValueGeneratedOnAdd();
			entity.Property(e => e.CommandId).HasMaxLength(128).IsRequired();
			entity.Property(e => e.CommandFingerprint).HasMaxLength(64).IsRequired();
			entity.Property(e => e.Status).IsRequired();
			entity.Property(e => e.CreatedAtUtc).IsRequired();
			entity.Property(e => e.ExpiresAtUtc).IsRequired();
			entity.Property(e => e.DecisionReason).HasMaxLength(256);
			entity.Property(e => e.Revision).IsConcurrencyToken().IsRequired();

			entity.HasOne(e => e.FamilyWorldBinding)
				.WithMany(e => e.Approvals)
				.HasForeignKey(e => new { e.FamilyWorldBindingId, e.FamilyId })
				.HasPrincipalKey(e => new { e.Id, e.FamilyId })
				.OnDelete(DeleteBehavior.Restrict);

			entity.HasOne<FamilyMembershipEntity>()
				.WithMany()
				.HasForeignKey(e => new { e.FamilyId, e.RequesterUserId })
				.OnDelete(DeleteBehavior.Restrict);

			entity.HasOne<FamilyMembershipEntity>()
				.WithMany()
				.HasForeignKey(e => new { e.FamilyId, e.ApproverUserId })
				.OnDelete(DeleteBehavior.Restrict);

			entity.HasIndex(e => new { e.FamilyWorldBindingId, e.CommandId })
				.IsUnique()
				.HasDatabaseName("IX_UniverseCommandApprovals_Binding_CommandId");
			entity.HasIndex(e => new { e.FamilyId, e.Status, e.ExpiresAtUtc })
				.HasDatabaseName("IX_UniverseCommandApprovals_Family_Status_ExpiresAtUtc");
		});
	}
}
