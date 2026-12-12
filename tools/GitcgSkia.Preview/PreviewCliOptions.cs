using SharedUtils;

namespace GitcgSkia.Preview;

public sealed record PreviewCliOptions(
    IReadOnlySet<string> Creators,
    string OutputDirectory,
    bool OpenBrowser,
    string? LiveSharingCode,
    string Language,
    string CacheDirectory,
    bool ShowHelp
)
{
    public static readonly IReadOnlySet<string> ValidCreators = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "all",
        "deck-simplest",
        "deck-gamebg",
        "deck-genshincards",
        "stats-dashboard",
        "stats-charts"
    };

    public static string DefaultCacheDirectory
        => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "gitcg-skia-preview",
            "cache");

    public static (PreviewCliOptions? Options, string? Error) Parse(string[] args)
    {
        var creators = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var outputDir = Path.Combine(Directory.GetCurrentDirectory(), "preview-output");
        var openBrowser = false;
        string? liveCode = null;
        var lang = "en-us";
        var cacheDir = DefaultCacheDirectory;
        var showHelp = false;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "-h":
                case "--help":
                    showHelp = true;
                    break;

                case "--open":
                    openBrowser = true;
                    break;

                case "--creator":
                case "-c":
                    if (!TryReadValue(args, ref i, arg, out var creatorRaw, out var creatorErr))
                        return (null, creatorErr);
                    if (!TryAddCreators(creatorRaw, creators, out var invalidCreatorErr))
                        return (null, invalidCreatorErr);
                    break;

                case "--out":
                case "-o":
                    if (!TryReadValue(args, ref i, arg, out var outVal, out var outErr))
                        return (null, outErr);
                    outputDir = Path.GetFullPath(outVal);
                    break;

                case "--live":
                    if (!TryReadValue(args, ref i, arg, out var codeVal, out var codeErr))
                        return (null, codeErr);
                    liveCode = codeVal.Trim();
                    break;

                case "--lang":
                    if (!TryReadValue(args, ref i, arg, out var langVal, out var langErr))
                        return (null, langErr);
                    lang = langVal.Trim();
                    break;

                case "--cache-dir":
                    if (!TryReadValue(args, ref i, arg, out var cacheVal, out var cacheErr))
                        return (null, cacheErr);
                    cacheDir = Path.GetFullPath(cacheVal);
                    break;

                default:
                    return (null, $"Unknown argument '{arg}'. Use --help for usage information.");
            }
        }

        if (liveCode is not null && liveCode.Length != SharedConstants.SharingCodeLength)
        {
            return (null,
                $"Sharing code must be exactly {SharedConstants.SharingCodeLength} characters long (got {liveCode.Length}).");
        }

        if (creators.Count == 0 || creators.Contains("all"))
        {
            creators.Clear();
            creators.Add("all");
        }

        return (new PreviewCliOptions(
            Creators: creators,
            OutputDirectory: outputDir,
            OpenBrowser: openBrowser,
            LiveSharingCode: liveCode,
            Language: lang,
            CacheDirectory: cacheDir,
            ShowHelp: showHelp), null);
    }

    public bool IncludesCreator(string creatorKey)
        => Creators.Contains("all") || Creators.Contains(creatorKey);

    private static bool TryAddCreators(string raw, HashSet<string> creators, out string? error)
    {
        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!ValidCreators.Contains(part))
            {
                error = $"Unknown creator '{part}'. Valid values: {string.Join(", ", ValidCreators)}.";
                return false;
            }

            creators.Add(part.ToLowerInvariant());
        }

        error = null;
        return true;
    }

    private static bool TryReadValue(string[] args, ref int index, string flag, out string value, out string? error)
    {
        if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
        {
            value = string.Empty;
            error = $"Missing value for option '{flag}'.";
            return false;
        }

        index++;
        value = args[index];
        error = null;
        return true;
    }

    public static string GetUsageText() =>
        """
        GitcgSkia.Preview - Local Skia image preview generator (no Discord/DB/Redis required)

        Usage:
          dotnet run --project tools/GitcgSkia.Preview -- [options]

        Options:
          -c, --creator <name>   Filter creator(s): all, deck-simplest, deck-gamebg,
                                 deck-genshincards, stats-dashboard, stats-charts
                                 (comma-separated or repeatable; default: all)
          -o, --out <dir>        Output directory for PNGs and index.html (default: ./preview-output)
              --open             Open generated index.html in the default browser
              --live <code>      Decode a 68-char sharing code via public HoYoLAB API and cache icons
              --lang <lang>      HoYoLAB language code for --live mode (default: en-us)
              --cache-dir <dir>  Disk cache directory for --live downloaded sprites
          -h, --help             Show this help message
        """;
}
