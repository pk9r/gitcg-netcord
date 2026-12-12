namespace GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;

public interface IMatchStatsOverviewImageCreator
{
    Task<Stream> CreateImageAsync(
        MatchStatsOverviewRenderData data,
        CancellationToken cancellationToken = default
    );
}
