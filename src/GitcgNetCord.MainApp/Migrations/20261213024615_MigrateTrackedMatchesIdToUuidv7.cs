using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GitcgNetCord.MainApp.Migrations;

/// <inheritdoc />
public partial class _20261213024615_MigrateTrackedMatchesIdToUuidv7 : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<Guid>(
            name: "Id",
            table: "TrackedMatches",
            type: "uuid",
            nullable: false,
            defaultValueSql: "uuidv7()",
            oldClrType: typeof(Guid),
            oldType: "uuid");

        // Requires PostgreSQL 18+ built-in uuidv7([shift interval]).
        // Rewrites existing non-v7 PK values in-place using CreatedAt while preserving uniqueness;
        // no other table currently holds a foreign key referencing TrackedMatches.Id.
        migrationBuilder.Sql("""
            UPDATE "TrackedMatches"
            SET "Id" = uuidv7("CreatedAt" - clock_timestamp())
            WHERE substring("Id"::text, 15, 1) <> '7';
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Note: Existing backfilled UUIDv7 IDs cannot be reverted to their original random UUIDv4 values.
        migrationBuilder.AlterColumn<Guid>(
            name: "Id",
            table: "TrackedMatches",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldDefaultValueSql: "uuidv7()");
    }
}
