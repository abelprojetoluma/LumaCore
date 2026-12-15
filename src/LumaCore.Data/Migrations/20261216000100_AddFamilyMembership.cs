using LumaCore.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LumaCore.Data.Migrations;

/// <summary>Adds explicit family tenant and account membership storage.</summary>
[DbContext(typeof(LumaCoreDbContext))]
[Migration("20261216000100_AddFamilyMembership")]
public partial class AddFamilyMembership : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Families",
            columns: table => new
            {
                Id = table.Column<Guid>(nullable: false),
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
                FamilyId = table.Column<Guid>(nullable: false),
                UserId = table.Column<long>(nullable: false),
                IsActive = table.Column<bool>(nullable: false),
                JoinedAtUtc = table.Column<DateTime>(nullable: false),
                RevokedAtUtc = table.Column<DateTime>(nullable: true)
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
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_FamilyMemberships_UserId_IsActive",
            table: "FamilyMemberships",
            columns: new[] { "UserId", "IsActive" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "FamilyMemberships");
        migrationBuilder.DropTable(name: "Families");
    }
}
