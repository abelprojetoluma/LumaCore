#nullable disable

using LumaCore.Data;

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace LumaCore.Data.Migrations;

[DbContext(typeof(LumaCoreDbContext))]
[Migration("20261216110000_AddFamilyMembershipsAndInvitations")]
public partial class AddFamilyMembershipsAndInvitations : Migration
{
	protected override void Up(MigrationBuilder migrationBuilder)
	{
		migrationBuilder.CreateTable(
			name: "Families",
			columns: table => new
			{
				Id = table.Column<long>(nullable: false)
					.Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn)
					.Annotation("SqlServer:Identity", "1, 1")
					.Annotation("Sqlite:Autoincrement", true),
				PublicId = table.Column<Guid>(nullable: false),
				Name = table.Column<string>(maxLength: 100, nullable: false),
				CreatedAtUtc = table.Column<DateTime>(nullable: false)
			},
			constraints: table =>
			{
				table.PrimaryKey("PK_Families", x => x.Id);
			});

		migrationBuilder.CreateTable(
			name: "FamilyMemberships",
			columns: table => new
			{
				FamilyId = table.Column<long>(nullable: false),
				UserId = table.Column<long>(nullable: false),
				Role = table.Column<int>(nullable: false),
				Status = table.Column<int>(nullable: false),
				InvitedAtUtc = table.Column<DateTime>(nullable: true),
				JoinedAtUtc = table.Column<DateTime>(nullable: true),
				EndedAtUtc = table.Column<DateTime>(nullable: true)
			},
			constraints: table =>
			{
				table.PrimaryKey("PK_FamilyMemberships", x => new { x.FamilyId, x.UserId });
				table.ForeignKey(
					name: "FK_FamilyMemberships_Families_FamilyId",
					column: x => x.FamilyId,
					principalTable: "Families",
					principalColumn: "Id",
					onDelete: ReferentialAction.Cascade);
				table.ForeignKey(
					name: "FK_FamilyMemberships_Users_UserId",
					column: x => x.UserId,
					principalTable: "Users",
					principalColumn: "Id",
					onDelete: ReferentialAction.Restrict);
			});

		migrationBuilder.CreateTable(
			name: "FamilyInvitations",
			columns: table => new
			{
				Id = table.Column<long>(nullable: false)
					.Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn)
					.Annotation("SqlServer:Identity", "1, 1")
					.Annotation("Sqlite:Autoincrement", true),
				FamilyId = table.Column<long>(nullable: false),
				UserId = table.Column<long>(nullable: false),
				IssuedBySubject = table.Column<string>(maxLength: 256, nullable: false),
				TokenDigest = table.Column<string>(maxLength: 64, nullable: false),
				CreatedAtUtc = table.Column<DateTime>(nullable: false),
				ExpiresAtUtc = table.Column<DateTime>(nullable: false),
				ConsumedAtUtc = table.Column<DateTime>(nullable: true),
				RevokedAtUtc = table.Column<DateTime>(nullable: true)
			},
			constraints: table =>
			{
				table.PrimaryKey("PK_FamilyInvitations", x => x.Id);
				table.ForeignKey(
					name: "FK_FamilyInvitations_FamilyMemberships_FamilyId_UserId",
					columns: x => new { x.FamilyId, x.UserId },
					principalTable: "FamilyMemberships",
					principalColumns: new[] { "FamilyId", "UserId" },
					onDelete: ReferentialAction.Cascade);
			});

		migrationBuilder.CreateIndex(
			name: "IX_Families_PublicId",
			table: "Families",
			column: "PublicId",
			unique: true);

		migrationBuilder.CreateIndex(
			name: "IX_FamilyMemberships_UserId_Status",
			table: "FamilyMemberships",
			columns: new[] { "UserId", "Status" });

		migrationBuilder.CreateIndex(
			name: "IX_FamilyInvitations_TokenDigest",
			table: "FamilyInvitations",
			column: "TokenDigest",
			unique: true);

		migrationBuilder.CreateIndex(
			name: "IX_FamilyInvitations_FamilyId_UserId_ExpiresAtUtc",
			table: "FamilyInvitations",
			columns: new[] { "FamilyId", "UserId", "ExpiresAtUtc" });
	}

	protected override void Down(MigrationBuilder migrationBuilder)
	{
		migrationBuilder.DropTable(name: "FamilyInvitations");
		migrationBuilder.DropTable(name: "FamilyMemberships");
		migrationBuilder.DropTable(name: "Families");
	}
}
