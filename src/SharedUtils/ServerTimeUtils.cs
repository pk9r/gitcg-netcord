namespace SharedUtils;

/// <summary>
/// Helpers for resolving Genshin Impact regional server time offsets.
/// </summary>
public static class ServerTimeUtils
{
    public static TimeSpan GetServerUtcOffset(string region)
    {
        return region.ToLowerInvariant() switch
        {
            "os_euro" or "os_europe" => TimeSpan.FromHours(1),
            "os_usa" or "os_america" => TimeSpan.FromHours(-5),
            _ => TimeSpan.FromHours(8) // os_asia, os_cht, or default
        };
    }
}
