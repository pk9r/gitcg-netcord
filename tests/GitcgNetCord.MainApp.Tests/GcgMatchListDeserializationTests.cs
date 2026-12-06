using System.Text.Json;
using HoyolabHttpClient.Responses.GcgMatchList;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class GcgMatchListDeserializationTests
{
    [Fact]
    public void Deserialize_RecentAndFavouriteMatches_ParsesAllObservedModes()
    {
        const string json = """
        {
          "retcode": 0,
          "message": "OK",
          "data": {
            "recent_matches": [
              {
                "game_id": "10",
                "self": { "name": "@Meow-Meow", "linups": ["https://example.com/a.png", "https://example.com/b.png", "https://example.com/c.png"], "is_overflow": false },
                "opposite": { "name": "Opp1", "linups": ["https://example.com/d.png", "https://example.com/e.png", "https://example.com/f.png"], "is_overflow": false },
                "match_type": "Matching Mode",
                "match_time": { "year": 2026, "month": 12, "day": 6, "hour": 20, "minute": 41, "second": 0 },
                "is_win": true
              },
              {
                "game_id": "40005",
                "self": { "name": "@Meow-Meow", "linups": ["https://example.com/a.png", "https://example.com/b.png", "https://example.com/c.png"], "is_overflow": false },
                "opposite": { "name": "Duel: Nanaya Yuumi", "linups": ["https://example.com/g.png", "https://example.com/h.png", "https://example.com/i.png"], "is_overflow": false },
                "match_type": "Duel",
                "match_time": { "year": 2026, "month": 12, "day": 6, "hour": 20, "minute": 19, "second": 0 },
                "is_win": false
              },
              {
                "game_id": "25",
                "self": { "name": "@Meow-Meow", "linups": ["https://example.com/a.png", "https://example.com/b.png", "https://example.com/c.png"], "is_overflow": false },
                "opposite": { "name": "Opp2", "linups": ["https://example.com/j.png", "https://example.com/k.png", "https://example.com/l.png"], "is_overflow": false },
                "match_type": "Heated Battle Mode",
                "match_time": { "year": 2026, "month": 12, "day": 5, "hour": 20, "minute": 52, "second": 0 },
                "is_win": false
              }
            ],
            "favourite_matches": [
              {
                "game_id": "10",
                "self": { "name": "@Meow-Meow", "linups": ["https://example.com/a.png"], "is_overflow": false },
                "opposite": { "name": "Opp3", "linups": ["https://example.com/b.png"], "is_overflow": false },
                "match_type": "Arena of Champions",
                "match_time": { "year": 2026, "month": 12, "day": 5, "hour": 21, "minute": 12, "second": 0 },
                "is_win": true
              },
              {
                "game_id": "10",
                "self": { "name": "@Meow-Meow", "linups": ["https://example.com/a.png"], "is_overflow": false },
                "opposite": { "name": "Friend1", "linups": ["https://example.com/b.png"], "is_overflow": true },
                "match_type": "Teammate Invitation",
                "match_time": { "year": 2026, "month": 7, "day": 25, "hour": 0, "minute": 32, "second": 0 },
                "is_win": true
              }
            ]
          }
        }
        """;

        var response = JsonSerializer.Deserialize<Response>(json);

        Assert.NotNull(response);
        Assert.Equal(0, response.Retcode);
        Assert.NotNull(response.Data);

        var recent = response.Data.RecentMatches.ToList();
        Assert.Equal(3, recent.Count);
        Assert.Equal("Matching Mode", recent[0].MatchType);
        Assert.Equal("10", recent[0].GameId);
        Assert.True(recent[0].IsWin);
        Assert.Equal("Duel", recent[1].MatchType);
        Assert.Equal("40005", recent[1].GameId);
        Assert.False(recent[1].IsWin);
        Assert.Equal("Heated Battle Mode", recent[2].MatchType);
        Assert.Equal("25", recent[2].GameId);

        var fav = response.Data.FavouriteMatches.ToList();
        Assert.Equal(2, fav.Count);
        Assert.Equal("Arena of Champions", fav[0].MatchType);
        Assert.Equal("Teammate Invitation", fav[1].MatchType);
        Assert.True(fav[1].Opposite.IsOverflow);
    }
}
