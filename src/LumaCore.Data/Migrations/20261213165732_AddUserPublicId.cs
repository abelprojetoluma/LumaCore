using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LumaCore.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUserPublicId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Add a temporary sentinel for existing rows, then backfill a distinct random UUID
            // before creating the unique index. The default remains only as a defensive fallback;
            // normal account creation always supplies UserEntity.PublicId.
            migrationBuilder.AddColumn<Guid>(
                name: "PublicId",
                table: "Users",
                nullable: false,
                defaultValue: Guid.Empty);

            // Keep the backfill provider-specific while the schema operations remain provider-neutral.
            // SQLite generates RFC 4122 UUIDv4 text; PostgreSQL and SQL Server use native UUID functions.
            if (ActiveProvider == "Microsoft.EntityFrameworkCore.Sqlite")
            {
                migrationBuilder.Sql("""
                    UPDATE "Users"
                    SET "PublicId" =
                        lower(hex(randomblob(4))) || '-' ||
                        lower(hex(randomblob(2))) || '-4' ||
                        substr(lower(hex(randomblob(2))), 2, 3) || '-' ||
                        substr('89ab', (random() & 3) + 1, 1) ||
                        substr(lower(hex(randomblob(2))), 2, 3) || '-' ||
                        lower(hex(randomblob(6)))
                    WHERE "PublicId" = '00000000-0000-0000-0000-000000000000';
                    """);
            }
            else if (ActiveProvider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                migrationBuilder.Sql("""
                    UPDATE "Users"
                    SET "PublicId" = gen_random_uuid()
                    WHERE "PublicId" = '00000000-0000-0000-0000-000000000000';
                    """);
            }
            else if (ActiveProvider == "Microsoft.EntityFrameworkCore.SqlServer")
            {
                migrationBuilder.Sql("""
                    UPDATE [Users]
                    SET [PublicId] = NEWID()
                    WHERE [PublicId] = '00000000-0000-0000-0000-000000000000';
                    """);
            }
            else
            {
                throw new NotSupportedException($"Unsupported database provider: {ActiveProvider}");
            }

            migrationBuilder.CreateIndex(
                name: "IX_Users_PublicId",
                table: "Users",
                column: "PublicId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_PublicId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PublicId",
                table: "Users");
        }
    }
}
