using System.Text.Json;
using GitcgNetCord.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace GitcgNetCord.Core.Infrastructure;

public class AppDbContext : DbContext
{
    public DbSet<DiscordUser> DiscordUsers { get; set; } = null!;
    public DbSet<HoyolabAccount> HoyolabAccounts { get; set; } = null!;
    public DbSet<ActiveHoyolabAccount> ActiveHoyolabAccounts { get; set; } = null!;
    public DbSet<DiscordCardCodeChannel> DiscordCardCodeChannels { get; set; } = null!;
    public DbSet<CardSnapshot> CardSnapshots { get; set; } = null!;
    public DbSet<GameVersion> GameVersions { get; set; } = null!;
    public DbSet<DiscordDailyReportChannel> DiscordDailyReportChannels { get; set; } = null!;
    public DbSet<DiscordDailyReportThread> DiscordDailyReportThreads { get; set; } = null!;
    public DbSet<DiscordGuildConfig> DiscordGuildConfigs { get; set; } = null!;
    public DbSet<TrackedMatch> TrackedMatches { get; set; } = null!;
    public DbSet<MatchTrackingDestination> MatchTrackingDestinations { get; set; } = null!;
    public DbSet<DiscordMatchTrackingChannel> DiscordMatchTrackingChannels { get; set; } = null!;

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<DiscordUser>(config =>
        {
            config.Property(x => x.Id)
                .ValueGeneratedNever();

            config.Property(x => x.PreferredLocale)
                .HasMaxLength(16);

            config.HasOne(x => x.ActiveHoyolabAccount)
                .WithOne(x => x.DiscordUser)
                .HasForeignKey<ActiveHoyolabAccount>(x => x.DiscordUserId);
        });

        var stringListComparer = new ValueComparer<List<string>>(
            (l1, l2) => l1 != null && l2 != null && l1.SequenceEqual(l2),
            l => l.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
            l => new List<string>(l)
        );

        var intListComparer = new ValueComparer<List<int>>(
            (l1, l2) => l1 != null && l2 != null && l1.SequenceEqual(l2),
            l => l.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
            l => new List<int>(l)
        );

        builder.Entity<HoyolabAccount>(config =>
        {
            config.Property(x => x.HoyolabUserId).HasMaxLength(10);
            config.Property(x => x.Token).HasMaxLength(255);
            config.Property(x => x.GameRoleId).HasMaxLength(10);
            config.Property(x => x.Region).HasMaxLength(10);
            config.Property(x => x.IsDailySnapshotEnabled).HasDefaultValue(false);
            config.Property(x => x.IsMatchTrackingEnabled).HasDefaultValue(false);
            config.Property(x => x.RecentMatchWindow)
                .HasColumnType("jsonb")
                .HasDefaultValueSql("'[]'::jsonb")
                .HasConversion(
                    v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                    v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>()
                );
            config.Property(x => x.RecentMatchWindow)
                .Metadata
                .SetValueComparer(stringListComparer);
            config.Property(x => x.IsDeleted).HasDefaultValue(false);
            config.HasQueryFilter(x => !x.IsDeleted);
        });

        builder.Entity<ActiveHoyolabAccount>(config =>
        {
            config.HasKey(x => x.DiscordUserId);
            config.Property(x => x.DiscordUserId)
                .ValueGeneratedNever();

            config.HasOne(x => x.HoyolabAccount)
                .WithMany()
                .HasForeignKey(x => x.HoyolabAccountId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<DiscordCardCodeChannel>(config =>
        {
            config.Property(x => x.Id)
                .ValueGeneratedNever();
            config.Property(x => x.SharingDecodeType)
                .HasConversion<string>();
            config.HasIndex(x => x.GuildId);
        });

        builder.Entity<GameVersion>(config =>
        {
            config.Property(x => x.VersionNumber).HasMaxLength(20);
            config.Property(x => x.Name).HasMaxLength(100);
            config.HasIndex(x => x.VersionNumber).IsUnique();
        });

        var cardDataComparer = new ValueComparer<Dictionary<int, CardStatSummary>>(
            (d1, d2) => d1 != null && d2 != null && d1.Count == d2.Count && !d1.Except(d2).Any(),
            d => d.Aggregate(0, (a, p) => HashCode.Combine(a, p.Key.GetHashCode(), p.Value.GetHashCode())),
            d => new Dictionary<int, CardStatSummary>(d)
        );

        builder.Entity<CardSnapshot>(config =>
        {
            config.Property(x => x.GameUid).HasMaxLength(10);
            config.Property(x => x.Region).HasMaxLength(10);
            config.Property(x => x.Name).HasMaxLength(100);
            config.Property(x => x.SnapshotType)
                .HasConversion<string>();
            config.Property(x => x.CardData)
                .HasColumnType("jsonb")
                .HasConversion(
                    v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                    v => JsonSerializer.Deserialize<Dictionary<int, CardStatSummary>>(v, (JsonSerializerOptions?)null) ?? new Dictionary<int, CardStatSummary>()
                );
            config.Property(x => x.CardData)
                .Metadata
                .SetValueComparer(cardDataComparer);

            config.HasIndex(x => new { x.GameUid, x.Name });
            config.HasIndex(x => new { x.GameUid, x.CreatedAt });
        });

        builder.Entity<DiscordDailyReportChannel>(config =>
        {
            config.Property(x => x.Id)
                .ValueGeneratedNever();
            config.HasIndex(x => x.GuildId);
        });

        builder.Entity<DiscordDailyReportThread>(config =>
        {
            config.HasIndex(x => new { x.ThreadId, x.HoyolabAccountId }).IsUnique();
            config.HasIndex(x => x.GuildId);
            config.HasIndex(x => x.DiscordUserId);
            config.HasIndex(x => x.HoyolabAccountId);

            config.HasOne(x => x.HoyolabAccount)
                .WithMany(x => x.DailyReportThreads)
                .HasForeignKey(x => x.HoyolabAccountId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DiscordGuildConfig>(config =>
        {
            config.HasKey(x => x.GuildId);
            config.Property(x => x.GuildId)
                .ValueGeneratedNever();
            config.Property(x => x.DefaultLocale)
                .HasMaxLength(16);
        });

        builder.Entity<TrackedMatch>(config =>
        {
            config.Property(x => x.Id)
                .HasDefaultValueSql("uuidv7()")
                .ValueGeneratedOnAdd();

            config.Property(x => x.GameUid).HasMaxLength(10);
            config.Property(x => x.Region).HasMaxLength(10);
            config.Property(x => x.GameId).HasMaxLength(32);
            config.Property(x => x.MatchType).HasMaxLength(100);
            config.Property(x => x.SelfName).HasMaxLength(100);
            config.Property(x => x.OppositeName).HasMaxLength(100);

            config.Property(x => x.SelfLineupCardIds)
                .HasColumnType("jsonb")
                .HasConversion(
                    v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                    v => JsonSerializer.Deserialize<List<int>>(v, (JsonSerializerOptions?)null) ?? new List<int>()
                );
            config.Property(x => x.SelfLineupCardIds)
                .Metadata
                .SetValueComparer(intListComparer);

            config.Property(x => x.OppositeLineupCardIds)
                .HasColumnType("jsonb")
                .HasConversion(
                    v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                    v => JsonSerializer.Deserialize<List<int>>(v, (JsonSerializerOptions?)null) ?? new List<int>()
                );
            config.Property(x => x.OppositeLineupCardIds)
                .Metadata
                .SetValueComparer(intListComparer);

            config.HasIndex(x => new { x.GameUid, x.MatchTimeUtc });
            config.HasIndex(x => new { x.GameUid, x.IsStatsIncluded, x.MatchTimeUtc });
        });

        builder.Entity<MatchTrackingDestination>(config =>
        {
            config.Property(x => x.DestinationType)
                .HasConversion<string>();
            config.HasIndex(x => new { x.DestinationId, x.HoyolabAccountId }).IsUnique();
            config.HasIndex(x => x.GuildId);
            config.HasIndex(x => x.DiscordUserId);
            config.HasIndex(x => x.HoyolabAccountId);

            config.HasOne(x => x.HoyolabAccount)
                .WithMany(x => x.MatchTrackingDestinations)
                .HasForeignKey(x => x.HoyolabAccountId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DiscordMatchTrackingChannel>(config =>
        {
            config.Property(x => x.Id)
                .ValueGeneratedNever();
            config.HasIndex(x => x.GuildId);
        });

        base.OnModelCreating(builder);
    }
}
