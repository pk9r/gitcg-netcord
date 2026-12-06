using System.Security.Cryptography;
using System.Text;
using HoyolabHttpClient.Responses.GcgBasicInfo;

namespace GitcgNetCord.MainApp.Infrastructure;

public record MatchWindowDetectionResult(
    IReadOnlyList<Replay> NewMatchesOldestFirst,
    IReadOnlyList<string> UpdatedWindowOldestFirst
);

/// <summary>
/// Detects newly completed matches by comparing ordered sliding windows of composite match signatures.
/// </summary>
public class MatchWindowDetector
{
    public const int MaxWindowSize = 3;

    public string ComputeSignature(Replay replay)
    {
        ArgumentNullException.ThrowIfNull(replay);

        var selfName = replay.Self?.Name ?? string.Empty;
        var oppName = replay.Opposite?.Name ?? string.Empty;
        var selfLinups = replay.Self?.Linups is { Count: > 0 } s ? string.Join(",", s) : string.Empty;
        var oppLinups = replay.Opposite?.Linups is { Count: > 0 } o ? string.Join(",", o) : string.Empty;
        var time = replay.MatchTime;
        var timePart = $"{time.Year:D4}-{time.Month:D2}-{time.Day:D2}T{time.Hour:D2}:{time.Minute:D2}:{time.Second:D2}";

        var canonical = $"{replay.GameId}|{replay.MatchType}|{timePart}|{replay.IsWin}|{selfName}|{oppName}|{selfLinups}|{oppLinups}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(hash);
    }

    public IReadOnlyList<string> BuildBaselineWindow(IReadOnlyCollection<Replay> recentMatchesNewestFirst)
    {
        if (recentMatchesNewestFirst.Count == 0)
            return [];

        return recentMatchesNewestFirst
            .Reverse()
            .TakeLast(MaxWindowSize)
            .Select(ComputeSignature)
            .ToList();
    }

    public MatchWindowDetectionResult DetectNewMatches(
        IReadOnlyList<string> previousWindowOldestFirst,
        IReadOnlyCollection<Replay> currentRecentMatchesNewestFirst
    )
    {
        if (currentRecentMatchesNewestFirst.Count == 0)
        {
            return new MatchWindowDetectionResult([], previousWindowOldestFirst.ToList());
        }

        var currentOldestFirst = currentRecentMatchesNewestFirst.Reverse().ToList();
        var currentSignatures = currentOldestFirst.Select(ComputeSignature).ToList();

        var maxOverlap = Math.Min(previousWindowOldestFirst.Count, currentSignatures.Count);
        var overlap = 0;

        for (var k = maxOverlap; k >= 1; k--)
        {
            var matches = true;
            var prevStart = previousWindowOldestFirst.Count - k;
            for (var i = 0; i < k; i++)
            {
                if (!string.Equals(previousWindowOldestFirst[prevStart + i], currentSignatures[i], StringComparison.Ordinal))
                {
                    matches = false;
                    break;
                }
            }

            if (matches)
            {
                overlap = k;
                break;
            }
        }

        var newMatches = currentOldestFirst.Skip(overlap).ToList();
        var updatedWindow = currentSignatures.TakeLast(MaxWindowSize).ToList();

        return new MatchWindowDetectionResult(newMatches, updatedWindow);
    }
}
