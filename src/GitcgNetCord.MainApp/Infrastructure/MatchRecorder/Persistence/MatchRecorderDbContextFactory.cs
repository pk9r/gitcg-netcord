using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace GitcgNetCord.MainApp.Infrastructure.MatchRecorder.Persistence;

public class MatchRecorderDbContextFactory : IDesignTimeDbContextFactory<MatchRecorderDbContext>
{
    public MatchRecorderDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<MatchRecorderDbContext>();

        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddUserSecrets<MatchRecorderDbContextFactory>(optional: true)
            .AddEnvironmentVariables()
            .AddCommandLine(args)
            .Build();

        var connectionString = configuration.GetConnectionString("gitcgnetcorddb")
            ?? configuration["ConnectionStrings:gitcgnetcorddb"]
            ?? (args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]) ? args[0] : null)
            ?? "Host=localhost;Port=5432;Database=gitcgnetcord;Username=postgres;Password=PGPASSWORD";

        optionsBuilder.UseNpgsql(
            connectionString,
            npgsql =>
            {
                npgsql.MigrationsAssembly("GitcgNetCord.MainApp");
                npgsql.MigrationsHistoryTable(
                    MatchRecorderDbContext.MigrationsHistoryTableName,
                    MatchRecorderDbContext.SchemaName
                );
            }
        );

        return new MatchRecorderDbContext(optionsBuilder.Options);
    }
}
