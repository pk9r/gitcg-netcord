using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GitcgNetCord.MainApp.Migrations;

/// <inheritdoc />
public partial class _20261208051914_UseGameUidForCardSnapshots : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "GameUid",
            table: "CardSnapshots",
            type: "character varying(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "Region",
            table: "CardSnapshots",
            type: "character varying(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AlterColumn<decimal>(
            name: "DiscordUserId",
            table: "CardSnapshots",
            type: "numeric(20,0)",
            nullable: true,
            oldClrType: typeof(decimal),
            oldType: "numeric(20,0)");

        migrationBuilder.Sql("""
            UPDATE "CardSnapshots" AS cs
            SET "GameUid" = ha."GameRoleId",
                "Region" = ha."Region"
            FROM "HoyolabAccounts" AS ha
            WHERE cs."HoyolabAccountId" = ha."Id";

            DELETE FROM "CardSnapshots"
            WHERE "GameUid" = '';

            UPDATE "CardSnapshots"
            SET "DiscordUserId" = NULL
            WHERE "SnapshotType" <> 'UserCustom';

            DELETE FROM "CardSnapshots" AS cs
            USING (
                SELECT "Id"
                FROM (
                    SELECT "Id",
                           ROW_NUMBER() OVER (
                               PARTITION BY "GameUid", LOWER("Name")
                               ORDER BY "CreatedAt" DESC, "Id" DESC
                           ) AS rn
                    FROM "CardSnapshots"
                    WHERE "SnapshotType" <> 'UserCustom'
                ) ranked
                WHERE ranked.rn > 1
            ) AS dup
            WHERE cs."Id" = dup."Id";

            DELETE FROM "CardSnapshots" AS cs
            USING (
                SELECT "Id"
                FROM (
                    SELECT "Id",
                           ROW_NUMBER() OVER (
                               PARTITION BY "GameUid", "DiscordUserId", LOWER("Name")
                               ORDER BY "CreatedAt" DESC, "Id" DESC
                           ) AS rn
                    FROM "CardSnapshots"
                    WHERE "SnapshotType" = 'UserCustom'
                ) ranked
                WHERE ranked.rn > 1
            ) AS dup
            WHERE cs."Id" = dup."Id";
            """);

        migrationBuilder.DropForeignKey(
            name: "FK_CardSnapshots_HoyolabAccounts_HoyolabAccountId",
            table: "CardSnapshots");

        migrationBuilder.DropIndex(
            name: "IX_CardSnapshots_DiscordUserId",
            table: "CardSnapshots");

        migrationBuilder.DropIndex(
            name: "IX_CardSnapshots_HoyolabAccountId_Name",
            table: "CardSnapshots");

        migrationBuilder.DropColumn(
            name: "HoyolabAccountId",
            table: "CardSnapshots");

        migrationBuilder.CreateIndex(
            name: "IX_CardSnapshots_GameUid_CreatedAt",
            table: "CardSnapshots",
            columns: new[] { "GameUid", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_CardSnapshots_GameUid_Name",
            table: "CardSnapshots",
            columns: new[] { "GameUid", "Name" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_CardSnapshots_GameUid_CreatedAt",
            table: "CardSnapshots");

        migrationBuilder.DropIndex(
            name: "IX_CardSnapshots_GameUid_Name",
            table: "CardSnapshots");

        migrationBuilder.DropColumn(
            name: "GameUid",
            table: "CardSnapshots");

        migrationBuilder.DropColumn(
            name: "Region",
            table: "CardSnapshots");

        migrationBuilder.AlterColumn<decimal>(
            name: "DiscordUserId",
            table: "CardSnapshots",
            type: "numeric(20,0)",
            nullable: false,
            defaultValue: 0m,
            oldClrType: typeof(decimal),
            oldType: "numeric(20,0)",
            oldNullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "HoyolabAccountId",
            table: "CardSnapshots",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_CardSnapshots_DiscordUserId",
            table: "CardSnapshots",
            column: "DiscordUserId");

        migrationBuilder.CreateIndex(
            name: "IX_CardSnapshots_HoyolabAccountId_Name",
            table: "CardSnapshots",
            columns: new[] { "HoyolabAccountId", "Name" });

        migrationBuilder.AddForeignKey(
            name: "FK_CardSnapshots_HoyolabAccounts_HoyolabAccountId",
            table: "CardSnapshots",
            column: "HoyolabAccountId",
            principalTable: "HoyolabAccounts",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }
}
