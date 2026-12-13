using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LumaCore.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFamilyMembership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // SQLite requires the exact INTEGER storage type for AUTOINCREMENT primary keys.
            bool isSqlite = migrationBuilder.ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite";
            migrationBuilder.CreateTable(
                name: "Families",
                columns: table => new
                {
                    Id = table.Column<long>(type: isSqlite ? "INTEGER" : null, nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn)
                        .Annotation("SqlServer:Identity", "1, 1")
                        .Annotation("Sqlite:Autoincrement", true),
                    PublicId = table.Column<Guid>(nullable: false),
                    Name = table.Column<string>(maxLength: 120, nullable: false),
                    Status = table.Column<int>(nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Families", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FamilyAuditEvents",
                columns: table => new
                {
                    Id = table.Column<long>(type: isSqlite ? "INTEGER" : null, nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn)
                        .Annotation("SqlServer:Identity", "1, 1")
                        .Annotation("Sqlite:Autoincrement", true),
                    FamilyId = table.Column<long>(nullable: false),
                    FamilyPublicId = table.Column<Guid>(nullable: false),
                    ActorAccountPublicId = table.Column<Guid>(nullable: false),
                    TargetAccountPublicId = table.Column<Guid>(nullable: true),
                    EventType = table.Column<string>(maxLength: 80, nullable: false),
                    DetailsJson = table.Column<string>(type: isSqlite ? "TEXT" : null, maxLength: 8192, nullable: true),
                    OccurredAtUtc = table.Column<DateTime>(nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FamilyAuditEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FamilyAuditEvents_Families_FamilyId",
                        column: x => x.FamilyId,
                        principalTable: "Families",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FamilyMemberships",
                columns: table => new
                {
                    Id = table.Column<long>(type: isSqlite ? "INTEGER" : null, nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn)
                        .Annotation("SqlServer:Identity", "1, 1")
                        .Annotation("Sqlite:Autoincrement", true),
                    FamilyId = table.Column<long>(nullable: false),
                    UserId = table.Column<long>(nullable: false),
                    Role = table.Column<int>(nullable: false),
                    Status = table.Column<int>(nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(nullable: false),
                    InvitedAtUtc = table.Column<DateTime>(nullable: true),
                    ActivatedAtUtc = table.Column<DateTime>(nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(nullable: true),
                    InvitedByAccountPublicId = table.Column<Guid>(nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FamilyMemberships", x => x.Id);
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

            migrationBuilder.CreateIndex(
                name: "IX_Families_PublicId",
                table: "Families",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FamilyAuditEvents_ActorAccountPublicId",
                table: "FamilyAuditEvents",
                column: "ActorAccountPublicId");

            migrationBuilder.CreateIndex(
                name: "IX_FamilyAuditEvents_FamilyId_OccurredAtUtc",
                table: "FamilyAuditEvents",
                columns: new[] { "FamilyId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FamilyMemberships_FamilyId_UserId",
                table: "FamilyMemberships",
                columns: new[] { "FamilyId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FamilyMemberships_OneActiveOwner",
                table: "FamilyMemberships",
                column: "FamilyId",
                unique: true,
                filter: "Role = 1 AND Status = 2");

            migrationBuilder.CreateIndex(
                name: "IX_FamilyMemberships_UserId_Status",
                table: "FamilyMemberships",
                columns: new[] { "UserId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FamilyAuditEvents");

            migrationBuilder.DropTable(
                name: "FamilyMemberships");

            migrationBuilder.DropTable(
                name: "Families");
        }
    }
}
