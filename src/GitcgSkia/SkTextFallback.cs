using System.Text;
using SkiaSharp;

namespace GitcgSkia;

/// <summary>
/// Holds embedded CJK fallback typefaces and any OS-matched fallback typefaces for deterministic disposal.
/// </summary>
public sealed class SkFallbackFontSet : IDisposable
{
    private readonly List<SKTypeface> _systemFallbacks = [];
    private readonly Dictionary<int, SKTypeface?> _systemGlyphCache = [];
    private readonly Dictionary<SKTypeface, SKFont> _probeFonts = new(ReferenceEqualityComparer.Instance);
    private readonly SKFont _regularProbe;
    private readonly SKFont _boldProbe;
    private bool _disposed;

    private SkFallbackFontSet(SKTypeface regularCjk, SKTypeface boldCjk)
    {
        RegularCjk = regularCjk;
        BoldCjk = boldCjk;
        _regularProbe = new SKFont(regularCjk);
        _boldProbe = new SKFont(boldCjk);
        _probeFonts[regularCjk] = _regularProbe;
        _probeFonts[boldCjk] = _boldProbe;
    }

    public SKTypeface RegularCjk { get; }
    public SKTypeface BoldCjk { get; }

    public static async ValueTask<SkFallbackFontSet> LoadAsync()
    {
        var regular = await SkAssetsUtils.LoadNotoSansJpRegularFontAsync();
        try
        {
            var bold = await SkAssetsUtils.LoadNotoSansJpBoldFontAsync();
            return new SkFallbackFontSet(regular, bold);
        }
        catch
        {
            regular.Dispose();
            throw;
        }
    }

    public SKTypeface GetEmbeddedFallback(bool preferBold)
        => preferBold ? BoldCjk : RegularCjk;

    internal bool ContainsGlyph(SKTypeface typeface, int codepoint)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_probeFonts.TryGetValue(typeface, out var probe))
        {
            probe = new SKFont(typeface);
            _probeFonts[typeface] = probe;
        }

        return probe.ContainsGlyph(codepoint);
    }

    internal SKTypeface? MatchSystemCharacter(int codepoint, SKFontStyle? preferredStyle = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_systemGlyphCache.TryGetValue(codepoint, out var cached))
            return cached;

        var matched = preferredStyle != null
            ? SKFontManager.Default.MatchCharacter(null, preferredStyle, null, codepoint)
            : SKFontManager.Default.MatchCharacter(codepoint);

        if (matched != null)
        {
            _systemFallbacks.Add(matched);
        }

        _systemGlyphCache[codepoint] = matched;
        return matched;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        foreach (var probe in _probeFonts.Values)
        {
            probe.Dispose();
        }
        _probeFonts.Clear();
        RegularCjk.Dispose();
        BoldCjk.Dispose();
        foreach (var typeface in _systemFallbacks)
        {
            typeface.Dispose();
        }
        _systemFallbacks.Clear();
        _systemGlyphCache.Clear();
    }
}

/// <summary>
/// Multi-script text measurement, truncation, and drawing helpers that keep primary Latin rendering
/// intact while falling back to embedded CJK and system fonts for missing glyphs.
/// </summary>
public static class SkTextFallback
{
    private readonly record struct TextRun(string Text, SKTypeface? Typeface, bool IsPrimary);

    public static bool HasUnsupportedGlyphs(string text, SKFont primaryFont)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune) || Rune.IsControl(rune))
                continue;

            if (!primaryFont.ContainsGlyph(rune.Value))
                return true;
        }

        return false;
    }

    public static float MeasureText(
        string text,
        SKFont primaryFont,
        SkFallbackFontSet? fallbackFonts = null,
        SKTypeface? explicitFallbackTypeface = null
    )
    {
        if (string.IsNullOrEmpty(text))
            return 0f;

        if (!HasUnsupportedGlyphs(text, primaryFont))
            return primaryFont.MeasureText(text);

        using var ownedFallback = CreateFallbackSetIfNeeded(fallbackFonts, explicitFallbackTypeface);
        var activeSet = fallbackFonts ?? ownedFallback;
        var runs = SplitRuns(text, primaryFont, explicitFallbackTypeface, activeSet);

        var totalWidth = 0f;
        foreach (var run in runs)
        {
            if (run.IsPrimary || run.Typeface == null)
            {
                totalWidth += primaryFont.MeasureText(run.Text);
            }
            else
            {
                using var runFont = CloneFontWithTypeface(primaryFont, run.Typeface);
                totalWidth += runFont.MeasureText(run.Text);
            }
        }

        return totalWidth;
    }

    public static float MeasureText(
        string text,
        SKFont primaryFont,
        SKPaint paint,
        out SKRect bounds,
        SkFallbackFontSet? fallbackFonts = null,
        SKTypeface? explicitFallbackTypeface = null
    )
    {
        if (string.IsNullOrEmpty(text))
        {
            bounds = SKRect.Empty;
            return 0f;
        }

        if (!HasUnsupportedGlyphs(text, primaryFont))
            return primaryFont.MeasureText(text, out bounds, paint);

        var width = MeasureText(text, primaryFont, fallbackFonts, explicitFallbackTypeface);
        primaryFont.GetFontMetrics(out var metrics);
        bounds = new SKRect(0f, metrics.Ascent, width, metrics.Descent);
        return width;
    }

    public static void DrawText(
        SKCanvas canvas,
        string text,
        float x,
        float y,
        SKTextAlign align,
        SKFont primaryFont,
        SKPaint paint,
        SkFallbackFontSet? fallbackFonts = null,
        SKTypeface? explicitFallbackTypeface = null
    )
    {
        if (string.IsNullOrEmpty(text))
            return;

        if (!HasUnsupportedGlyphs(text, primaryFont))
        {
            canvas.DrawText(text, x, y, align, primaryFont, paint);
            return;
        }

        using var ownedFallback = CreateFallbackSetIfNeeded(fallbackFonts, explicitFallbackTypeface);
        var activeSet = fallbackFonts ?? ownedFallback;
        var runs = SplitRuns(text, primaryFont, explicitFallbackTypeface, activeSet);

        var totalWidth = 0f;
        var runWidths = new float[runs.Count];
        for (var i = 0; i < runs.Count; i++)
        {
            var run = runs[i];
            float width;
            if (run.IsPrimary || run.Typeface == null)
            {
                width = primaryFont.MeasureText(run.Text);
            }
            else
            {
                using var runFont = CloneFontWithTypeface(primaryFont, run.Typeface);
                width = runFont.MeasureText(run.Text);
            }

            runWidths[i] = width;
            totalWidth += width;
        }

        var cursorX = align switch
        {
            SKTextAlign.Center => x - (totalWidth / 2f),
            SKTextAlign.Right => x - totalWidth,
            _ => x
        };

        for (var i = 0; i < runs.Count; i++)
        {
            var run = runs[i];
            if (run.IsPrimary || run.Typeface == null)
            {
                canvas.DrawText(run.Text, cursorX, y, SKTextAlign.Left, primaryFont, paint);
            }
            else
            {
                using var runFont = CloneFontWithTypeface(primaryFont, run.Typeface);
                canvas.DrawText(run.Text, cursorX, y, SKTextAlign.Left, runFont, paint);
            }

            cursorX += runWidths[i];
        }
    }

    public static string TruncateText(
        string text,
        SKFont primaryFont,
        float maxWidth,
        SkFallbackFontSet? fallbackFonts = null,
        SKTypeface? explicitFallbackTypeface = null
    )
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f)
            return string.Empty;

        using var ownedFallback = HasUnsupportedGlyphs(text, primaryFont)
            ? CreateFallbackSetIfNeeded(fallbackFonts, explicitFallbackTypeface)
            : null;
        var activeSet = fallbackFonts ?? ownedFallback;

        if (MeasureText(text, primaryFont, activeSet, explicitFallbackTypeface) <= maxWidth)
            return text;

        const string ellipsis = "...";
        var ellipsisWidth = primaryFont.MeasureText(ellipsis);
        if (ellipsisWidth >= maxWidth)
            return ellipsis;

        // Collect valid scalar boundaries so binary search never splits UTF-16 surrogate pairs.
        var boundaries = new List<int>(text.Length + 1) { 0 };
        for (var i = 0; i < text.Length;)
        {
            i += char.IsSurrogatePair(text, i) ? 2 : 1;
            boundaries.Add(i);
        }

        var low = 0;
        var high = boundaries.Count - 1;
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            var candidate = text[..boundaries[mid]];
            if (MeasureText(candidate, primaryFont, activeSet, explicitFallbackTypeface) + ellipsisWidth <= maxWidth)
                low = mid;
            else
                high = mid - 1;
        }

        return low <= 0 ? ellipsis : $"{text[..boundaries[low]].TrimEnd()}{ellipsis}";
    }

    private static SkFallbackFontSet? CreateFallbackSetIfNeeded(
        SkFallbackFontSet? fallbackFonts,
        SKTypeface? explicitFallbackTypeface
    )
    {
        if (fallbackFonts != null || explicitFallbackTypeface != null)
            return null;

        return SkFallbackFontSet.LoadAsync().AsTask().GetAwaiter().GetResult();
    }

    private static List<TextRun> SplitRuns(
        string text,
        SKFont primaryFont,
        SKTypeface? explicitFallbackTypeface,
        SkFallbackFontSet? fallbackFonts
    )
    {
        var runs = new List<TextRun>();
        if (string.IsNullOrEmpty(text))
            return runs;

        var primaryTypeface = primaryFont.Typeface;
        var preferBold = primaryTypeface?.IsBold == true ||
                         (primaryTypeface?.FontStyle.Weight ?? 400) >= (int)SKFontStyleWeight.SemiBold;
        var embeddedFallback = explicitFallbackTypeface ?? fallbackFonts?.GetEmbeddedFallback(preferBold);

        SKFont? explicitProbe = explicitFallbackTypeface != null
            ? new SKFont(explicitFallbackTypeface)
            : null;
        try
        {
            SKTypeface? currentTypeface = null;
            var currentIsPrimary = true;
            var sb = new StringBuilder();

            foreach (var rune in text.EnumerateRunes())
            {
                SKTypeface? resolved;
                bool isPrimary;

                if (Rune.IsWhiteSpace(rune) && sb.Length > 0 && currentTypeface != null &&
                    ContainsGlyph(currentTypeface, currentIsPrimary, primaryFont, explicitProbe, fallbackFonts, rune.Value))
                {
                    resolved = currentTypeface;
                    isPrimary = currentIsPrimary;
                }
                else
                {
                    (resolved, isPrimary) = ResolveTypeface(
                        rune.Value,
                        primaryFont,
                        primaryTypeface,
                        embeddedFallback,
                        explicitProbe,
                        fallbackFonts
                    );
                }

                if (sb.Length > 0 && !ReferenceEquals(resolved, currentTypeface))
                {
                    runs.Add(new TextRun(sb.ToString(), currentTypeface, currentIsPrimary));
                    sb.Clear();
                }

                currentTypeface = resolved;
                currentIsPrimary = isPrimary;
                sb.Append(rune.ToString());
            }

            if (sb.Length > 0)
            {
                runs.Add(new TextRun(sb.ToString(), currentTypeface, currentIsPrimary));
            }

            return runs;
        }
        finally
        {
            explicitProbe?.Dispose();
        }
    }

    private static bool ContainsGlyph(
        SKTypeface typeface,
        bool isPrimary,
        SKFont primaryFont,
        SKFont? explicitProbe,
        SkFallbackFontSet? fallbackFonts,
        int codepoint
    )
    {
        if (isPrimary)
            return primaryFont.ContainsGlyph(codepoint);

        if (fallbackFonts != null)
            return fallbackFonts.ContainsGlyph(typeface, codepoint);

        return explicitProbe != null && explicitProbe.ContainsGlyph(codepoint);
    }

    private static (SKTypeface? Typeface, bool IsPrimary) ResolveTypeface(
        int codepoint,
        SKFont primaryFont,
        SKTypeface? primaryTypeface,
        SKTypeface? embeddedFallback,
        SKFont? explicitProbe,
        SkFallbackFontSet? fallbackFonts
    )
    {
        if (primaryTypeface == null || primaryFont.ContainsGlyph(codepoint))
            return (primaryTypeface, true);

        if (embeddedFallback != null)
        {
            var hasGlyph = fallbackFonts != null
                ? fallbackFonts.ContainsGlyph(embeddedFallback, codepoint)
                : explicitProbe != null && explicitProbe.ContainsGlyph(codepoint);
            if (hasGlyph)
                return (embeddedFallback, false);
        }

        var systemFallback = fallbackFonts?.MatchSystemCharacter(codepoint, primaryTypeface.FontStyle);
        if (systemFallback != null && fallbackFonts!.ContainsGlyph(systemFallback, codepoint))
            return (systemFallback, false);

        return (primaryTypeface, true);
    }

    private static SKFont CloneFontWithTypeface(SKFont source, SKTypeface typeface)
    {
        return new SKFont(typeface, source.Size)
        {
            Edging = source.Edging,
            Subpixel = source.Subpixel,
            Hinting = source.Hinting,
            ScaleX = source.ScaleX,
            SkewX = source.SkewX
        };
    }
}
