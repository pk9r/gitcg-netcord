using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GitcgNetCord.MainApp.Migrations;

/// <inheritdoc />
public partial class _20270102053715_AddLocalePreferences : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "PreferredLocale",
            table: "DiscordUsers",
            type: "character varying(16)",
            maxLength: 16,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "DefaultLocale",
            table: "DiscordGuildConfigs",
            type: "character varying(16)",
            maxLength: 16,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "PreferredLocale",
            table: "DiscordUsers");

        migrationBuilder.DropColumn(
            name: "DefaultLocale",
            table: "DiscordGuildConfigs");
    }
}
