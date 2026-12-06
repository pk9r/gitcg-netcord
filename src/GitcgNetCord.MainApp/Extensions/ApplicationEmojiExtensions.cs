using NetCord;

namespace GitcgNetCord.MainApp.Extensions;

public static class ApplicationEmojiExtensions
{
    /// <summary>
    /// Builds an emoji lookup dictionary keyed by emoji name, keeping the first entry if duplicates exist on Discord.
    /// </summary>
    public static Dictionary<string, ApplicationEmoji> ToSafeEmojiDictionary(
        this IEnumerable<ApplicationEmoji> emojis
    )
    {
        var map = new Dictionary<string, ApplicationEmoji>(StringComparer.Ordinal);
        foreach (var emoji in emojis)
        {
            map.TryAdd(emoji.Name, emoji);
        }
        return map;
    }

    public static string GetEmojiOrFallback(
        this IReadOnlyDictionary<string, ApplicationEmoji> emojis,
        string? name,
        string fallback = ":question:"
    ) => !string.IsNullOrEmpty(name) && emojis.TryGetValue(name, out var emoji)
        ? emoji.ToString()
        : fallback;

    public static string GetEmojiOrFallback(
        this IReadOnlyDictionary<string, string> emojis,
        string? name,
        string fallback = ":question:"
    ) => !string.IsNullOrEmpty(name) && emojis.TryGetValue(name, out var emoji)
        ? emoji
        : fallback;
}
