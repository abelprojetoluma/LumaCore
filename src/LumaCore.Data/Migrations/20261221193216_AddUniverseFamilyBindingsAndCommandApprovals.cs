using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LumaCore.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUniverseFamilyBindingsAndCommandApprovals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FamilyWorldBindings",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FamilyId = table.Column<long>(type: "bigint", nullable: false),
                    WorldId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FamilyWorldBindings", x => x.Id);
                    table.UniqueConstraint("AK_FamilyWorldBindings_Id_FamilyId", x => new { x.Id, x.FamilyId });
                    table.CheckConstraint("CK_FamilyWorldBindings_Revocation", "\"RevokedAtUtc\" IS NULL OR \"RevokedAtUtc\" >= \"CreatedAtUtc\"");
                    table.ForeignKey(
                        name: "FK_FamilyWorldBindings_Families_FamilyId",
                        column: x => x.FamilyId,
                        principalTable: "Families",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UniverseCommandApprovals",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FamilyId = table.Column<long>(type: "bigint", nullable: false),
                    FamilyWorldBindingId = table.Column<long>(type: "bigint", nullable: false),
                    CommandId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    CommandFingerprint = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RequesterUserId = table.Column<long>(type: "bigint", nullable: false),
                    ApproverUserId = table.Column<long>(type: "bigint", nullable: true),
                    ExpectedWorldVersion = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DecidedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConsumedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DecisionReason = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Revision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UniverseCommandApprovals", x => x.Id);
                    table.CheckConstraint("CK_UniverseCommandApprovals_DistinctActors", "\"ApproverUserId\" IS NULL OR \"ApproverUserId\" <> \"RequesterUserId\"");
                    table.CheckConstraint("CK_UniverseCommandApprovals_Expiry", "\"ExpiresAtUtc\" > \"CreatedAtUtc\"");
                    table.CheckConstraint("CK_UniverseCommandApprovals_NonNegativeVersion", "\"ExpectedWorldVersion\" >= 0");
                    table.ForeignKey(
                        name: "FK_UniverseCommandApprovals_FamilyMemberships_FamilyId_ApproverUserId",
                        columns: x => new { x.FamilyId, x.ApproverUserId },
                        principalTable: "FamilyMemberships",
                        principalColumns: new[] { "FamilyId", "UserId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UniverseCommandApprovals_FamilyMemberships_FamilyId_RequesterUserId",
                        columns: x => new { x.FamilyId, x.RequesterUserId },
                        principalTable: "FamilyMemberships",
                        principalColumns: new[] { "FamilyId", "UserId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UniverseCommandApprovals_FamilyWorldBindings_FamilyWorldBindingId_FamilyId",
                        columns: x => new { x.FamilyWorldBindingId, x.FamilyId },
                        principalTable: "FamilyWorldBindings",
                        principalColumns: new[] { "Id", "FamilyId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FamilyWorldBindings_FamilyId",
                table: "FamilyWorldBindings",
                column: "FamilyId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FamilyWorldBindings_WorldId",
                table: "FamilyWorldBindings",
                column: "WorldId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UniverseCommandApprovals_Binding_CommandId",
                table: "UniverseCommandApprovals",
                columns: new[] { "FamilyWorldBindingId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UniverseCommandApprovals_Family_Status_ExpiresAtUtc",
                table: "UniverseCommandApprovals",
                columns: new[] { "FamilyId", "Status", "ExpiresAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_UniverseCommandApprovals_FamilyId_ApproverUserId",
                table: "UniverseCommandApprovals",
                columns: new[] { "FamilyId", "ApproverUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_UniverseCommandApprovals_FamilyId_RequesterUserId",
                table: "UniverseCommandApprovals",
                columns: new[] { "FamilyId", "RequesterUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_UniverseCommandApprovals_FamilyWorldBindingId_FamilyId",
                table: "UniverseCommandApprovals",
                columns: new[] { "FamilyWorldBindingId", "FamilyId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UniverseCommandApprovals");

            migrationBuilder.DropTable(
                name: "FamilyWorldBindings");
        }
    }
}
