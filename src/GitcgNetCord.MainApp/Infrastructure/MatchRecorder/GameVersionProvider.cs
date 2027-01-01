using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GitcgNetCord.MainApp.Infrastructure.MatchRecorder;

public interface IGameVersionProvider
{
    Task<string> GetDefaultGameVersionAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Reads the latest patch version from <c>AppDbContext.GameVersions</c> read-only
/// (no cross-DbContext foreign keys), falling back to <see cref="MatchRecorderOptions.DefaultGameVersion"/>.
/// </summary>
public sealed class GameVersionProvider(
    AppDbContext appDb,
    IOptions<MatchRecorderOptions> options
) : IGameVersionProvider
{
    public async Task<string> GetDefaultGameVersionAsync(CancellationToken cancellationToken = default)
    {
        var latest = await appDb.GameVersions
            .AsNoTracking()
            .OrderByDescending(v => v.ReleaseDate)
            .ThenByDescending(v => v.Id)
            .Select(v => v.VersionNumber)
            .FirstOrDefaultAsync(cancellationToken);

        return string.IsNullOrWhiteSpace(latest)
            ? options.Value.DefaultGameVersion
            : latest.Trim();
    }
}
