namespace GitcgSharp.Shared.ImageCreators.CardStats.Abstractions;

public interface ICardStatsImageCreator
{
    Task<Stream> CreateImageAsync(
        CardStatsRenderData data,
        CancellationToken cancellationToken = default
    );
}
