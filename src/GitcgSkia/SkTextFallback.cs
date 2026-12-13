using System.Text;
using SkiaSharp;

namespace GitcgSkia;

/// <summary>
/// Bundles primary Bold/Regular typefaces with optional CJK fallback fonts.
/// </summary>
public readonly record struct SkTypefaceBundle(
    SKTypeface Bold,
    SKTypeface Regular,
    SkFallbackFontSet? FallbackFonts = null
);

/// <summary>
/// Holds embedded CJK fallback typefaces and any OS-matched fallback typefaces for deterministic disposal.
/// </summary>
public sealed class SkFallbackFontSet : IDisposable
{
    private readonly List<SKTypeface> _systemFallbacks = [];
    private readonly Dictionary<int, SKTypeface?> _systemGlyphCache = [];
    private readonly Dictionary<SKTypeface, SKFont> _probeFonts = new(ReferenceEqualityComparer.Instance);
    private readonly bool _ownsSingleOnly;
    private bool _disposed;

    private SkFallbackFontSet(SKTypeface regularCjk, SKTypeface boldCjk, bool ownsSingleOnly = false)
    {
        RegularCjk = regularCjk;
        BoldCjk = boldCjk;
        _ownsSingleOnly = ownsSingleOnly;
        _probeFonts[regularCjk] = new SKFont(regularCjk);
        if (!ReferenceEquals(boldCjk, regularCjk))
        {
            _probeFonts[boldCjk] = new SKFont(boldCjk);
        }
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

    public static SkFallbackFontSet FromSingle(SKTypeface typeface)
        => new(typeface, typeface, ownsSingleOnly: true);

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
        if (!_ownsSingleOnly)
        {
            BoldCjk.Dispose();
        }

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
        SkFallbackFontSet? fallbackFonts = null
    )
    {
        if (string.IsNullOrEmpty(text))
            return 0f;

        if (!HasUnsupportedGlyphs(text, primaryFont))
            return primaryFont.MeasureText(text);

        using var ownedFallback = fallbackFonts == null ? LoadFallbackSync() : null;
        var activeSet = fallbackFonts ?? ownedFallback!;
        var runs = SplitRuns(text, primaryFont, activeSet);
        var (_, totalWidth) = MeasureRuns(runs, primaryFont);
        return totalWidth;
    }

    public static float MeasureText(
        string text,
        SKFont primaryFont,
        SKPaint paint,
        out SKRect bounds,
        SkFallbackFontSet? fallbackFonts = null
    )
    {
        if (string.IsNullOrEmpty(text))
        {
            bounds = SKRect.Empty;
            return 0f;
        }

        if (!HasUnsupportedGlyphs(text, primaryFont))
            return primaryFont.MeasureText(text, out bounds, paint);

        var width = MeasureText(text, primaryFont, fallbackFonts);
        primaryFont.GetFontMetrics(out var metrics);
        bounds = new SKRect(0f, metrics.Ascent, width, metrics.Descent);
        return width;
    }

    public static void DrawText(
        SKCanvas canvas,
        string text,
        SKPoint position,
        SKTextAlign align,
        SKFont primaryFont,
        SKPaint paint,
        SkFallbackFontSet? fallbackFonts = null
    )
    {
        if (string.IsNullOrEmpty(text))
            return;

        if (!HasUnsupportedGlyphs(text, primaryFont))
        {
            canvas.DrawText(text, position.X, position.Y, align, primaryFont, paint);
            return;
        }

        using var ownedFallback = fallbackFonts == null ? LoadFallbackSync() : null;
        var activeSet = fallbackFonts ?? ownedFallback!;
        var runs = SplitRuns(text, primaryFont, activeSet);
        var (runWidths, totalWidth) = MeasureRuns(runs, primaryFont);
        var cursorX = ResolveAlignedStartX(position.X, totalWidth, align);

        DrawRuns(canvas, runs, runWidths, cursorX, position.Y, primaryFont, paint);
    }

    public static string TruncateText(
        string text,
        SKFont primaryFont,
        float maxWidth,
        SkFallbackFontSet? fallbackFonts = null
    )
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f)
            return string.Empty;

        using var ownedFallback = HasUnsupportedGlyphs(text, primaryFont) && fallbackFonts == null
            ? LoadFallbackSync()
            : null;
        var activeSet = fallbackFonts ?? ownedFallback;

        if (MeasureText(text, primaryFont, activeSet) <= maxWidth)
            return text;

        const string ellipsis = "...";
        var ellipsisWidth = primaryFont.MeasureText(ellipsis);
        if (ellipsisWidth >= maxWidth)
            return ellipsis;

        var boundaries = CollectScalarBoundaries(text);
        var best = FindMaxFittingBoundary(text, boundaries, primaryFont, maxWidth - ellipsisWidth, activeSet);
        return best <= 0 ? ellipsis : $"{text[..boundaries[best]].TrimEnd()}{ellipsis}";
    }

    private static SkFallbackFontSet LoadFallbackSync()
        => SkFallbackFontSet.LoadAsync().AsTask().GetAwaiter().GetResult();

    private static float ResolveAlignedStartX(float x, float totalWidth, SKTextAlign align) => align switch
    {
        SKTextAlign.Center => x - (totalWidth / 2f),
        SKTextAlign.Right => x - totalWidth,
        _ => x
    };

    private static (float[] RunWidths, float TotalWidth) MeasureRuns(
        List<TextRun> runs,
        SKFont primaryFont
    )
    {
        var widths = new float[runs.Count];
        var total = 0f;
        for (var i = 0; i < runs.Count; i++)
        {
            widths[i] = MeasureSingleRun(runs[i], primaryFont);
            total += widths[i];
        }

        return (widths, total);
    }

    private static float MeasureSingleRun(TextRun run, SKFont primaryFont)
    {
        if (run.IsPrimary || run.Typeface == null)
            return primaryFont.MeasureText(run.Text);

        using var runFont = CloneFontWithTypeface(primaryFont, run.Typeface);
        return runFont.MeasureText(run.Text);
    }

    private static void DrawRuns(
        SKCanvas canvas,
        List<TextRun> runs,
        float[] runWidths,
        float startX,
        float baselineY,
        SKFont primaryFont,
        SKPaint paint
    )
    {
        var cursorX = startX;
        for (var i = 0; i < runs.Count; i++)
        {
            var run = runs[i];
            if (run.IsPrimary || run.Typeface == null)
            {
                canvas.DrawText(run.Text, cursorX, baselineY, SKTextAlign.Left, primaryFont, paint);
            }
            else
            {
                using var runFont = CloneFontWithTypeface(primaryFont, run.Typeface);
                canvas.DrawText(run.Text, cursorX, baselineY, SKTextAlign.Left, runFont, paint);
            }

            cursorX += runWidths[i];
        }
    }

    private static List<int> CollectScalarBoundaries(string text)
    {
        var boundaries = new List<int>(text.Length + 1) { 0 };
        for (var i = 0; i < text.Length;)
        {
            i += char.IsSurrogatePair(text, i) ? 2 : 1;
            boundaries.Add(i);
        }

        return boundaries;
    }

    private static int FindMaxFittingBoundary(
        string text,
        List<int> boundaries,
        SKFont primaryFont,
        float availableWidth,
        SkFallbackFontSet? activeSet
    )
    {
        var low = 0;
        var high = boundaries.Count - 1;
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            var candidate = text[..boundaries[mid]];
            if (MeasureText(candidate, primaryFont, activeSet) <= availableWidth)
                low = mid;
            else
                high = mid - 1;
        }

        return low;
    }

    private static List<TextRun> SplitRuns(
        string text,
        SKFont primaryFont,
        SkFallbackFontSet fallbackFonts
    )
    {
        var runs = new List<TextRun>();
        var primaryTypeface = primaryFont.Typeface;
        var preferBold = IsBoldTypeface(primaryTypeface);
        var embeddedFallback = fallbackFonts.GetEmbeddedFallback(preferBold);

        SKTypeface? currentTypeface = null;
        var currentIsPrimary = true;
        var sb = new StringBuilder();

        foreach (var rune in text.EnumerateRunes())
        {
            var (resolved, isPrimary) = ResolveRuneForRun(
                rune,
                sb.Length > 0,
                currentTypeface,
                currentIsPrimary,
                primaryFont,
                embeddedFallback,
                fallbackFonts
            );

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

    private static bool IsBoldTypeface(SKTypeface? typeface)
        => typeface?.IsBold == true || (typeface?.FontStyle.Weight ?? 400) >= (int)SKFontStyleWeight.SemiBold;

    private static (SKTypeface? Typeface, bool IsPrimary) ResolveRuneForRun(
        Rune rune,
        bool hasActiveRun,
        SKTypeface? currentTypeface,
        bool currentIsPrimary,
        SKFont primaryFont,
        SKTypeface embeddedFallback,
        SkFallbackFontSet fallbackFonts
    )
    {
        if (hasActiveRun && Rune.IsWhiteSpace(rune) && currentTypeface != null)
        {
            var currentHasGlyph = currentIsPrimary
                ? primaryFont.ContainsGlyph(rune.Value)
                : fallbackFonts.ContainsGlyph(currentTypeface, rune.Value);
            if (currentHasGlyph)
                return (currentTypeface, currentIsPrimary);
        }

        return ResolveTypeface(rune.Value, primaryFont, embeddedFallback, fallbackFonts);
    }

    private static (SKTypeface? Typeface, bool IsPrimary) ResolveTypeface(
        int codepoint,
        SKFont primaryFont,
        SKTypeface embeddedFallback,
        SkFallbackFontSet fallbackFonts
    )
    {
        var primaryTypeface = primaryFont.Typeface;
        if (primaryTypeface == null || primaryFont.ContainsGlyph(codepoint))
            return (primaryTypeface, true);

        if (fallbackFonts.ContainsGlyph(embeddedFallback, codepoint))
            return (embeddedFallback, false);

        var systemFallback = fallbackFonts.MatchSystemCharacter(codepoint, primaryTypeface.FontStyle);
        if (systemFallback != null && fallbackFonts.ContainsGlyph(systemFallback, codepoint))
            return (systemFallback, false);

        return (primaryTypeface, true);
    }

    private static SKFont CloneFontWithTypeface(SKFont source, SKTypeface typeface) => new(typeface, source.Size)
    {
        Edging = source.Edging,
        Subpixel = source.Subpixel,
        Hinting = source.Hinting,
        ScaleX = source.ScaleX,
        SkewX = source.SkewX
    };
}
