using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace GitcgNetCord.MainApp.Infrastructure.MatchRecorder.Persistence;

/// <summary>
/// Isolated DbContext for Match Recorder stored in PostgreSQL schema <c>match_recorder</c>
/// with its own migrations history table so Discord bot/tracker migrations in <c>AppDbContext</c>
/// never collide with Match Recorder evolution.
/// </summary>
public class MatchRecorderDbContext(DbContextOptions<MatchRecorderDbContext> options) : DbContext(options)
{
    public const string SchemaName = "match_recorder";
    public const string MigrationsHistoryTableName = "__EFMigrationsHistory_MatchRecorder";

    public DbSet<MatchRecord> MatchRecords { get; set; } = null!;
    public DbSet<MatchRecordEvent> MatchRecordEvents { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema(SchemaName);

        var intListComparer = new ValueComparer<List<int>>(
            (l1, l2) => l1 != null && l2 != null && l1.SequenceEqual(l2),
            l => l.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
            l => new List<int>(l)
        );

        builder.Entity<MatchRecord>(config =>
        {
            config.ToTable("MatchRecords");
            config.Property(x => x.Id)
                .HasDefaultValueSql("uuidv7()")
                .ValueGeneratedOnAdd();

            config.Property(x => x.Title).HasMaxLength(200);
            config.Property(x => x.GameVersion).HasMaxLength(32);
            config.Property(x => x.RngMode).HasMaxLength(16);
            config.Property(x => x.Status).HasMaxLength(32);
            config.Property(x => x.Player1Name).HasMaxLength(100);
            config.Property(x => x.Player2Name).HasMaxLength(100);
            config.Property(x => x.Player1SharingCode).HasMaxLength(128);
            config.Property(x => x.Player2SharingCode).HasMaxLength(128);
            config.Property(x => x.WinnerSide).HasMaxLength(8);
            config.Property(x => x.EndReason).HasMaxLength(64);
            config.Property(x => x.CommandsJson).HasColumnType("jsonb");
            config.Property(x => x.ConcurrencyVersion).IsConcurrencyToken();

            ConfigureIntListJsonb(config.Property(x => x.Player1RoleCardIds), intListComparer);
            ConfigureIntListJsonb(config.Property(x => x.Player2RoleCardIds), intListComparer);
            ConfigureIntListJsonb(config.Property(x => x.Player1DeckCardIds), intListComparer);
            ConfigureIntListJsonb(config.Property(x => x.Player2DeckCardIds), intListComparer);

            config.HasIndex(x => new { x.Status, x.UpdatedAt });
            config.HasIndex(x => new { x.GameVersion, x.CreatedAt });

            config.HasMany(x => x.Events)
                .WithOne(x => x.MatchRecord)
                .HasForeignKey(x => x.MatchRecordId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<MatchRecordEvent>(config =>
        {
            config.ToTable("MatchRecordEvents");
            config.Property(x => x.Id)
                .HasDefaultValueSql("uuidv7()")
                .ValueGeneratedOnAdd();

            config.Property(x => x.Phase).HasMaxLength(32);
            config.Property(x => x.PlayerSide).HasMaxLength(8);
            config.Property(x => x.EventType).HasMaxLength(64);
            config.Property(x => x.ReactionType).HasMaxLength(32);
            config.Property(x => x.PayloadJson).HasColumnType("jsonb");

            config.HasIndex(x => new { x.MatchRecordId, x.Sequence }).IsUnique();
            config.HasIndex(x => new { x.MatchRecordId, x.Round, x.Sequence });
            config.HasIndex(x => new { x.EventType, x.PrimaryCardId });
            config.HasIndex(x => x.ReactionType).HasFilter("\"ReactionType\" IS NOT NULL");
        });

        base.OnModelCreating(builder);
    }

    private static void ConfigureIntListJsonb(
        Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<List<int>> property,
        ValueComparer<List<int>> comparer
    )
    {
        property
            .HasColumnType("jsonb")
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<int>>(v, (JsonSerializerOptions?)null) ?? new List<int>()
            )
            .Metadata
            .SetValueComparer(comparer);
    }
}
