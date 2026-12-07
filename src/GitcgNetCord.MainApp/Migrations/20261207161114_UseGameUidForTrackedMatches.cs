using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GitcgNetCord.MainApp.Migrations;

/// <inheritdoc />
public partial class _20261207161114_UseGameUidForTrackedMatches : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "GameUid",
            table: "TrackedMatches",
            type: "character varying(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "Region",
            table: "TrackedMatches",
            type: "character varying(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "");

        migrationBuilder.Sql("""
            UPDATE "TrackedMatches" AS tm
            SET "GameUid" = ha."GameRoleId",
                "Region" = ha."Region"
            FROM "HoyolabAccounts" AS ha
            WHERE tm."HoyolabAccountId" = ha."Id";

            DELETE FROM "TrackedMatches"
            WHERE "GameUid" = '';
            """);

        migrationBuilder.DropForeignKey(
            name: "FK_TrackedMatches_HoyolabAccounts_HoyolabAccountId",
            table: "TrackedMatches");

        migrationBuilder.DropIndex(
            name: "IX_TrackedMatches_DiscordUserId",
            table: "TrackedMatches");

        migrationBuilder.DropIndex(
            name: "IX_TrackedMatches_HoyolabAccountId_IsStatsIncluded_MatchTimeUtc",
            table: "TrackedMatches");

        migrationBuilder.DropIndex(
            name: "IX_TrackedMatches_HoyolabAccountId_MatchTimeUtc",
            table: "TrackedMatches");

        migrationBuilder.DropColumn(
            name: "DiscordUserId",
            table: "TrackedMatches");

        migrationBuilder.DropColumn(
            name: "HoyolabAccountId",
            table: "TrackedMatches");

        migrationBuilder.CreateIndex(
            name: "IX_TrackedMatches_GameUid_IsStatsIncluded_MatchTimeUtc",
            table: "TrackedMatches",
            columns: new[] { "GameUid", "IsStatsIncluded", "MatchTimeUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_TrackedMatches_GameUid_MatchTimeUtc",
            table: "TrackedMatches",
            columns: new[] { "GameUid", "MatchTimeUtc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_TrackedMatches_GameUid_IsStatsIncluded_MatchTimeUtc",
            table: "TrackedMatches");

        migrationBuilder.DropIndex(
            name: "IX_TrackedMatches_GameUid_MatchTimeUtc",
            table: "TrackedMatches");

        migrationBuilder.DropColumn(
            name: "GameUid",
            table: "TrackedMatches");

        migrationBuilder.DropColumn(
            name: "Region",
            table: "TrackedMatches");

        migrationBuilder.AddColumn<decimal>(
            name: "DiscordUserId",
            table: "TrackedMatches",
            type: "numeric(20,0)",
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<Guid>(
            name: "HoyolabAccountId",
            table: "TrackedMatches",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_TrackedMatches_DiscordUserId",
            table: "TrackedMatches",
            column: "DiscordUserId");

        migrationBuilder.CreateIndex(
            name: "IX_TrackedMatches_HoyolabAccountId_IsStatsIncluded_MatchTimeUtc",
            table: "TrackedMatches",
            columns: new[] { "HoyolabAccountId", "IsStatsIncluded", "MatchTimeUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_TrackedMatches_HoyolabAccountId_MatchTimeUtc",
            table: "TrackedMatches",
            columns: new[] { "HoyolabAccountId", "MatchTimeUtc" });

        migrationBuilder.AddForeignKey(
            name: "FK_TrackedMatches_HoyolabAccounts_HoyolabAccountId",
            table: "TrackedMatches",
            column: "HoyolabAccountId",
            principalTable: "HoyolabAccounts",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }
}
