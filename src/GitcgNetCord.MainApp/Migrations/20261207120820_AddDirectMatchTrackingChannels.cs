using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GitcgNetCord.MainApp.Migrations;

/// <inheritdoc />
public partial class _20261207120820_AddDirectMatchTrackingChannels : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "DestinationType",
            table: "MatchTrackingDestinations",
            type: "text",
            nullable: false,
            defaultValue: "DirectMessage");

        migrationBuilder.Sql(
            """
            UPDATE "MatchTrackingDestinations"
            SET "DestinationType" = CASE
                WHEN "GuildId" = 0 THEN 'DirectMessage'
                ELSE 'Thread'
            END;
            """
        );

        migrationBuilder.CreateTable(
            name: "DiscordMatchTrackingChannels",
            columns: table => new
            {
                Id = table.Column<decimal>(type: "numeric(20,0)", nullable: false),
                GuildId = table.Column<decimal>(type: "numeric(20,0)", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DiscordMatchTrackingChannels", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_DiscordMatchTrackingChannels_GuildId",
            table: "DiscordMatchTrackingChannels",
            column: "GuildId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DiscordMatchTrackingChannels");

        migrationBuilder.DropColumn(
            name: "DestinationType",
            table: "MatchTrackingDestinations");
    }
}
