using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GitcgNetCord.MainApp.Migrations
{
    /// <inheritdoc />
    public partial class AddTcgMatchTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsMatchTrackingEnabled",
                table: "HoyolabAccounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RecentMatchWindow",
                table: "HoyolabAccounts",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'::jsonb");

            migrationBuilder.CreateTable(
                name: "MatchTrackingDestinations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DestinationId = table.Column<decimal>(type: "numeric(20,0)", nullable: false),
                    GuildId = table.Column<decimal>(type: "numeric(20,0)", nullable: false),
                    DiscordUserId = table.Column<decimal>(type: "numeric(20,0)", nullable: false),
                    HoyolabAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MatchTrackingDestinations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MatchTrackingDestinations_HoyolabAccounts_HoyolabAccountId",
                        column: x => x.HoyolabAccountId,
                        principalTable: "HoyolabAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TrackedMatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HoyolabAccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    DiscordUserId = table.Column<decimal>(type: "numeric(20,0)", nullable: false),
                    GameId = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    MatchType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    MatchTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    IsWin = table.Column<bool>(type: "boolean", nullable: false),
                    SelfName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    OppositeName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SelfLineupCardIds = table.Column<string>(type: "jsonb", nullable: false),
                    OppositeLineupCardIds = table.Column<string>(type: "jsonb", nullable: false),
                    IsWhitelistedMode = table.Column<bool>(type: "boolean", nullable: false),
                    IsStatsIncluded = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrackedMatches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrackedMatches_HoyolabAccounts_HoyolabAccountId",
                        column: x => x.HoyolabAccountId,
                        principalTable: "HoyolabAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MatchTrackingDestinations_DestinationId_HoyolabAccountId",
                table: "MatchTrackingDestinations",
                columns: new[] { "DestinationId", "HoyolabAccountId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MatchTrackingDestinations_DiscordUserId",
                table: "MatchTrackingDestinations",
                column: "DiscordUserId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchTrackingDestinations_GuildId",
                table: "MatchTrackingDestinations",
                column: "GuildId");

            migrationBuilder.CreateIndex(
                name: "IX_MatchTrackingDestinations_HoyolabAccountId",
                table: "MatchTrackingDestinations",
                column: "HoyolabAccountId");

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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MatchTrackingDestinations");

            migrationBuilder.DropTable(
                name: "TrackedMatches");

            migrationBuilder.DropColumn(
                name: "IsMatchTrackingEnabled",
                table: "HoyolabAccounts");

            migrationBuilder.DropColumn(
                name: "RecentMatchWindow",
                table: "HoyolabAccounts");
        }
    }
}
