namespace GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;

public interface IMatchCardImageCreator
{
    Task<Stream> CreateImageAsync(
        MatchCardRenderData data,
        CancellationToken cancellationToken = default
    );
}
