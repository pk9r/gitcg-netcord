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
        "stats-charts",
        "match-card",
        "match-stats"
    };

    public static string DefaultCacheDirectory
        => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "gitcg-skia-preview",
            "cache");

    private sealed class ParseState
    {
        public HashSet<string> Creators { get; } = new(StringComparer.OrdinalIgnoreCase);
        public string OutputDirectory { get; set; } = Path.Combine(Directory.GetCurrentDirectory(), "preview-output");
        public bool OpenBrowser { get; set; }
        public string? LiveSharingCode { get; set; }
        public string Language { get; set; } = "en-us";
        public string CacheDirectory { get; set; } = DefaultCacheDirectory;
        public bool ShowHelp { get; set; }
    }

    public static (PreviewCliOptions? Options, string? Error) Parse(string[] args)
    {
        var state = new ParseState();

        for (var i = 0; i < args.Length; i++)
        {
            var error = ProcessArgument(args, ref i, state);
            if (error is not null)
            {
                return (null, error);
            }
        }

        return FinalizeOptions(state);
    }

    private static string? ProcessArgument(string[] args, ref int index, ParseState state)
    {
        var arg = args[index];
        if (arg is "-h" or "--help")
        {
            state.ShowHelp = true;
            return null;
        }

        if (arg == "--open")
        {
            state.OpenBrowser = true;
            return null;
        }

        if (!TryReadValue(args, ref index, arg, out var value, out var valueErr))
        {
            return valueErr;
        }

        return ApplyValueOption(arg, value, state);
    }

    private static string? ApplyValueOption(string flag, string value, ParseState state) => flag switch
    {
        "--creator" or "-c" => TryAddCreators(value, state.Creators),
        "--out" or "-o" => SetPath(() => state.OutputDirectory = Path.GetFullPath(value)),
        "--live" => SetValue(() => state.LiveSharingCode = value.Trim()),
        "--lang" => SetValue(() => state.Language = value.Trim()),
        "--cache-dir" => SetPath(() => state.CacheDirectory = Path.GetFullPath(value)),
        _ => $"Unknown argument '{flag}'. Use --help for usage information."
    };

    private static string? SetPath(Action assign)
    {
        assign();
        return null;
    }

    private static string? SetValue(Action assign)
    {
        assign();
        return null;
    }

    private static (PreviewCliOptions? Options, string? Error) FinalizeOptions(ParseState state)
    {
        if (state.LiveSharingCode is not null && state.LiveSharingCode.Length != SharedConstants.SharingCodeLength)
        {
            return (null,
                $"Sharing code must be exactly {SharedConstants.SharingCodeLength} characters long (got {state.LiveSharingCode.Length}).");
        }

        if (state.Creators.Count == 0 || state.Creators.Contains("all"))
        {
            state.Creators.Clear();
            state.Creators.Add("all");
        }

        return (new PreviewCliOptions(
            Creators: state.Creators,
            OutputDirectory: state.OutputDirectory,
            OpenBrowser: state.OpenBrowser,
            LiveSharingCode: state.LiveSharingCode,
            Language: state.Language,
            CacheDirectory: state.CacheDirectory,
            ShowHelp: state.ShowHelp), null);
    }

    public bool IncludesCreator(string creatorKey)
        => Creators.Contains("all") || Creators.Contains(creatorKey);

    private static string? TryAddCreators(string raw, HashSet<string> creators)
    {
        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!ValidCreators.Contains(part))
            {
                return $"Unknown creator '{part}'. Valid values: {string.Join(", ", ValidCreators)}.";
            }

            creators.Add(part.ToLowerInvariant());
        }

        return null;
    }

    private static bool TryReadValue(string[] args, ref int index, string flag, out string value, out string? error)
    {
        if (!IsKnownValueFlag(flag))
        {
            value = string.Empty;
            error = $"Unknown argument '{flag}'. Use --help for usage information.";
            return false;
        }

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

    private static bool IsKnownValueFlag(string flag)
        => flag is "--creator" or "-c" or "--out" or "-o" or "--live" or "--lang" or "--cache-dir";

    public static string GetUsageText() =>
        """
        GitcgSkia.Preview - Local Skia image preview generator (no Discord/DB/Redis required)

        Usage:
          dotnet run --project tools/GitcgSkia.Preview -- [options]

        Options:
          -c, --creator <name>   Filter creator(s): all, deck-simplest, deck-gamebg,
                                 deck-genshincards, stats-dashboard, stats-charts,
                                 match-card, match-stats
                                 (comma-separated or repeatable; default: all)
          -o, --out <dir>        Output directory for PNGs and index.html (default: ./preview-output)
              --open             Open generated index.html in the default browser
              --live <code>      Decode a 68-char sharing code via public HoYoLAB API and cache icons
              --lang <lang>      HoYoLAB language code for --live mode (default: en-us)
              --cache-dir <dir>  Disk cache directory for --live downloaded sprites
          -h, --help             Show this help message
        """;
}
