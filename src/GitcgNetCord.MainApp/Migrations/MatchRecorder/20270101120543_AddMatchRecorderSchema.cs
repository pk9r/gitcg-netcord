using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GitcgNetCord.MainApp.Migrations.MatchRecorder;

/// <inheritdoc />
public partial class _20270101120543_AddMatchRecorderSchema : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "match_recorder");

        migrationBuilder.CreateTable(
            name: "MatchRecords",
            schema: "match_recorder",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                GameVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                RngMode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Seed = table.Column<long>(type: "bigint", nullable: true),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Player1Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Player2Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Player1RoleCardIds = table.Column<string>(type: "jsonb", nullable: false),
                Player2RoleCardIds = table.Column<string>(type: "jsonb", nullable: false),
                Player1DeckCardIds = table.Column<string>(type: "jsonb", nullable: false),
                Player2DeckCardIds = table.Column<string>(type: "jsonb", nullable: false),
                Player1SharingCode = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                Player2SharingCode = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                WinnerSide = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                EndReason = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                TotalRounds = table.Column<int>(type: "integer", nullable: false),
                IsPartialInfo = table.Column<bool>(type: "boolean", nullable: false),
                CommandsJson = table.Column<string>(type: "jsonb", nullable: false),
                ConcurrencyVersion = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MatchRecords", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "MatchRecordEvents",
            schema: "match_recorder",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "uuidv7()"),
                MatchRecordId = table.Column<Guid>(type: "uuid", nullable: false),
                Sequence = table.Column<int>(type: "integer", nullable: false),
                SourceCommandSeq = table.Column<int>(type: "integer", nullable: false),
                Round = table.Column<int>(type: "integer", nullable: false),
                Phase = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                PlayerSide = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                EventType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                PrimaryCardId = table.Column<int>(type: "integer", nullable: true),
                ReactionType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                TargetCharacterCardId = table.Column<int>(type: "integer", nullable: true),
                DamageAmount = table.Column<int>(type: "integer", nullable: true),
                PayloadJson = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MatchRecordEvents", x => x.Id);
                table.ForeignKey(
                    name: "FK_MatchRecordEvents_MatchRecords_MatchRecordId",
                    column: x => x.MatchRecordId,
                    principalSchema: "match_recorder",
                    principalTable: "MatchRecords",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_MatchRecordEvents_EventType_PrimaryCardId",
            schema: "match_recorder",
            table: "MatchRecordEvents",
            columns: new[] { "EventType", "PrimaryCardId" });

        migrationBuilder.CreateIndex(
            name: "IX_MatchRecordEvents_MatchRecordId_Round_Sequence",
            schema: "match_recorder",
            table: "MatchRecordEvents",
            columns: new[] { "MatchRecordId", "Round", "Sequence" });

        migrationBuilder.CreateIndex(
            name: "IX_MatchRecordEvents_MatchRecordId_Sequence",
            schema: "match_recorder",
            table: "MatchRecordEvents",
            columns: new[] { "MatchRecordId", "Sequence" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MatchRecordEvents_ReactionType",
            schema: "match_recorder",
            table: "MatchRecordEvents",
            column: "ReactionType",
            filter: "\"ReactionType\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_MatchRecords_GameVersion_CreatedAt",
            schema: "match_recorder",
            table: "MatchRecords",
            columns: new[] { "GameVersion", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_MatchRecords_Status_UpdatedAt",
            schema: "match_recorder",
            table: "MatchRecords",
            columns: new[] { "Status", "UpdatedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "MatchRecordEvents",
            schema: "match_recorder");

        migrationBuilder.DropTable(
            name: "MatchRecords",
            schema: "match_recorder");
    }
}
