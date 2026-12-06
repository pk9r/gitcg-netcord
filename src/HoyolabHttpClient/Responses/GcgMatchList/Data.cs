using System.Collections.Generic;
using System.Text.Json.Serialization;
using HoyolabHttpClient.Responses.GcgBasicInfo;

namespace HoyolabHttpClient.Responses.GcgMatchList;

public record Data
{
    [JsonPropertyName("recent_matches")]
    public IReadOnlyCollection<Replay> RecentMatches { get; init; } = [];

    [JsonPropertyName("favourite_matches")]
    public IReadOnlyCollection<Replay> FavouriteMatches { get; init; } = [];
}
