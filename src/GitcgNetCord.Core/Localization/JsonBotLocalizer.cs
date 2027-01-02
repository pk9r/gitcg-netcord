using System.Collections.Frozen;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GitcgNetCord.Core.Localization;

public sealed partial class JsonBotLocalizer : IBotLocalizer
{
    private readonly FrozenDictionary<string, FrozenDictionary<string, string>> _catalogs;
    private readonly FrozenDictionary<string, string> _defaultCatalog;

    public JsonBotLocalizer()
    {
        var assembly = typeof(JsonBotLocalizer).Assembly;
        var catalogs = new Dictionary<string, FrozenDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var locale in BotLocale.SupportedLocales)
        {
            var resourceName = $"GitcgNetCord.Core.Localization.messages.{locale}.json";
            catalogs[locale] = LoadEmbeddedCatalog(assembly, resourceName);
        }

        _catalogs = catalogs.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
        _defaultCatalog = _catalogs[BotLocale.EnUs];
    }

    public JsonBotLocalizer(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> catalogs)
    {
        var frozen = new Dictionary<string, FrozenDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (locale, map) in catalogs)
        {
            frozen[locale] = map.ToFrozenDictionary(StringComparer.Ordinal);
        }

        _catalogs = frozen.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
        _defaultCatalog = _catalogs.TryGetValue(BotLocale.EnUs, out var en)
            ? en
            : FrozenDictionary<string, string>.Empty;
    }

    public string Get(string? locale, string key)
    {
        var normalized = BotLocale.Normalize(locale);
        if (_catalogs.TryGetValue(normalized, out var catalog) && catalog.TryGetValue(key, out var value))
        {
            return value;
        }

        if (_defaultCatalog.TryGetValue(key, out var fallback))
        {
            return fallback;
        }

        return key;
    }

    public string Format(string? locale, string key, params (string Name, object? Value)[] args)
    {
        var template = Get(locale, key);
        if (args.Length == 0)
            return template;

        var lookup = new Dictionary<string, string>(args.Length, StringComparer.Ordinal);
        foreach (var (name, value) in args)
        {
            lookup[name] = value switch
            {
                null => string.Empty,
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => value.ToString() ?? string.Empty
            };
        }

        return PlaceholderRegex().Replace(template, match =>
        {
            var name = match.Groups[1].Value;
            return lookup.TryGetValue(name, out var replacement) ? replacement : match.Value;
        });
    }

    public IReadOnlyDictionary<string, string> GetCatalog(string locale)
    {
        var normalized = BotLocale.Normalize(locale);
        return _catalogs.TryGetValue(normalized, out var catalog)
            ? catalog
            : _defaultCatalog;
    }

    private static FrozenDictionary<string, string> LoadEmbeddedCatalog(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded localization resource '{resourceName}'.");

        var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
            ?? throw new InvalidOperationException($"Failed to deserialize localization resource '{resourceName}'.");

        return dict.ToFrozenDictionary(StringComparer.Ordinal);
    }

    public static IReadOnlySet<string> ExtractPlaceholders(string template)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in PlaceholderRegex().Matches(template))
        {
            set.Add(match.Groups[1].Value);
        }

        return set;
    }

    [GeneratedRegex(@"\{([a-zA-Z0-9_]+)\}", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderRegex();
}
