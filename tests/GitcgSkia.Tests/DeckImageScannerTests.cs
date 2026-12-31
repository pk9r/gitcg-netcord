using System.Net;
using GitcgSharp.Shared.DeckScanning;
using GitcgSkia.DeckScanning;
using GitcgSkia.Extensions;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SkiaSharp;
using Xunit;

namespace GitcgSkia.Tests;

public sealed class DeckImageScannerTests
{
    private const string FakeSharingCode = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    [Fact]
    public void StandardLayout_MatchesCalibrated1200x1630Coordinates()
    {
        var layout = DeckImageLayoutSpec.Standard1200x1630;
        var roles = layout.GetRoleSlotRects();
        var actions = layout.GetActionSlotRects();

        Assert.Equal(3, roles.Count);
        Assert.Equal([350, 512, 674], roles.Select(r => r.X).ToArray());
        Assert.All(roles, r =>
        {
            Assert.Equal(176, r.Y);
            Assert.Equal(144, r.Width);
            Assert.Equal(240, r.Height);
        });

        Assert.Equal(30, actions.Count);
        Assert.Equal([251, 365, 479, 593, 707, 821], actions.Take(6).Select(a => a.X).ToArray());
        Assert.Equal([519, 697, 875, 1053, 1231], actions.Where((_, i) => i % 6 == 0).Select(a => a.Y).ToArray());
        Assert.All(actions, a =>
        {
            Assert.Equal(96, a.Width);
            Assert.Equal(160, a.Height);
        });
    }

    [Fact]
    public void Slicer_AcceptsExactAndResizedDeck_RejectsUnsupportedLayoutAndSafetyViolations()
    {
        var options = new DeckImageScannerOptions();
        var layout = DeckImageLayoutSpec.Standard1200x1630;

        var exactPng = CreateSolidPngBytes(1200, 1630, SKEncodedImageFormat.Png);
        Assert.True(DeckImageSlicer.TryDecodeAndNormalize(
            exactPng, "image/png", options, layout, out var exactCanvas, out var reason, out var error));
        using (exactCanvas)
        {
            Assert.NotNull(exactCanvas);
            Assert.Equal(1200, exactCanvas!.Bitmap.Width);
            Assert.Equal(1630, exactCanvas.Bitmap.Height);
            Assert.Equal(DeckScanFailureReason.None, reason);
            Assert.Null(error);
        }

        // Aspect-ratio-preserving half-size JPEG (simulates Discord/Messenger recompression).
        var resizedJpeg = CreateSolidPngBytes(600, 815, SKEncodedImageFormat.Jpeg);
        Assert.True(DeckImageSlicer.TryDecodeAndNormalize(
            resizedJpeg, "image/jpeg", options, layout, out var resizedCanvas, out _, out _));
        using (resizedCanvas)
        {
            Assert.NotNull(resizedCanvas);
            Assert.Equal(1200, resizedCanvas!.Bitmap.Width);
            Assert.Equal(1630, resizedCanvas.Bitmap.Height);
        }

        // Unsupported aspect ratio (16:9 screenshot).
        var widePng = CreateSolidPngBytes(1280, 720, SKEncodedImageFormat.Png);
        Assert.False(DeckImageSlicer.TryDecodeAndNormalize(
            widePng, "image/png", options, layout, out var wideCanvas, out reason, out _));
        Assert.Null(wideCanvas);
        Assert.Equal(DeckScanFailureReason.UnsupportedLayout, reason);

        // Unsupported MIME type.
        Assert.False(DeckImageSlicer.TryDecodeAndNormalize(
            exactPng, "image/gif", options, layout, out _, out reason, out _));
        Assert.Equal(DeckScanFailureReason.UnsupportedMediaType, reason);

        // Oversized payload.
        var smallLimitOptions = new DeckImageScannerOptions { MaxFileSizeBytes = 100 };
        Assert.False(DeckImageSlicer.TryDecodeAndNormalize(
            exactPng, "image/png", smallLimitOptions, layout, out _, out reason, out _));
        Assert.Equal(DeckScanFailureReason.FileTooLarge, reason);

        // Oversized decoded dimensions rejected before full decode.
        var lowDimOptions = new DeckImageScannerOptions { MaxDimensionPx = 800 };
        Assert.False(DeckImageSlicer.TryDecodeAndNormalize(
            exactPng, "image/png", lowDimOptions, layout, out _, out reason, out _));
        Assert.Equal(DeckScanFailureReason.ImageTooLarge, reason);

        // Corrupt bytes.
        Assert.False(DeckImageSlicer.TryDecodeAndNormalize(
            new byte[] { 1, 2, 3, 4 }, "image/png", options, layout, out _, out reason, out _));
        Assert.Equal(DeckScanFailureReason.InvalidImage, reason);
    }

    [Fact]
    public async Task Scanner_MatchesAll33Slots_WithDynamicGoldAndArcaneBlueBorders()
    {
        var roleIds = Enumerable.Range(1001, 6).ToArray();
        var actionIds = Enumerable.Range(2001, 34).ToArray();

        var artworks = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var roleEntries = roleIds.Select((id, i) =>
        {
            var uri = $"https://mock.local/role/{id}.png";
            using var art = CreateDistinctCardArtwork(300, 514, id, similarArchwayVariant: false);
            artworks[uri] = EncodeBitmap(art, SKEncodedImageFormat.Png);
            return new DeckCardCatalogEntry(id, $"Role {i + 1}", uri, DeckCardKind.Role);
        }).ToArray();

        var actionEntries = actionIds.Select((id, i) =>
        {
            var uri = $"https://mock.local/action/{id}.png";
            // Include similar dark-archway silhouette variants to verify color + gradient separation.
            var similarArchway = id is 2005 or 2006;
            using var art = CreateDistinctCardArtwork(300, 514, id, similarArchwayVariant: similarArchway);
            artworks[uri] = EncodeBitmap(art, SKEncodedImageFormat.Png);
            return new DeckCardCatalogEntry(id, $"Action {i + 1}", uri, DeckCardKind.Action);
        }).ToArray();

        var expectedRoles = new[] { 1001, 1003, 1006 };
        var expectedActions = actionIds.Take(30).ToArray();

        // Render synthetic 1200x1630 export with mixed standard, gold Dynamic, and blue Arcane borders.
        var exportBytes = RenderSyntheticExportDeck(
            expectedRoles,
            expectedActions,
            artworks,
            goldDynamicRoleSlots: [0, 2],
            goldDynamicActionSlots: [2, 11, 22],
            arcaneActionSlots: [0, 4, 5]
        );

        var fallback = new RecordingFallback();
        await using var provider = BuildServiceProvider(
            new DeckCardCatalogSnapshot(roleEntries, actionEntries),
            artworks,
            new StubDeckCodeEncoder(FakeSharingCode),
            fallback
        );

        var scanner = provider.GetRequiredService<IDeckImageScannerService>();
        var result = await scanner.ScanAsync(new DeckImageScanRequest(exportBytes, "image/png", "deck.png"));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(FakeSharingCode, result.SharingCode);
        Assert.Equal(expectedRoles, result.RoleCardIds);
        Assert.Equal(expectedActions, result.ActionCardIds);
        Assert.False(result.NeedsReview);
        Assert.Empty(result.FlaggedSlots);
        Assert.Equal(0, fallback.CallCount);
        Assert.All(result.RoleMatches.Concat(result.ActionMatches), m =>
        {
            Assert.True(m.TopScore >= 0.85, $"Slot {m.Kind} #{m.SlotIndex} score too low: {m.TopScore:F3}");
            Assert.True(m.MarginToSecond > 0.01, $"Slot {m.Kind} #{m.SlotIndex} margin too narrow: {m.MarginToSecond:F3}");
        });
    }

    [Fact]
    public async Task Scanner_FlagsLowConfidenceSlot_StillEncodesBestEffort_AndInvokesFallback()
    {
        var roleIds = new[] { 1001, 1002, 1003 };
        var actionIds = Enumerable.Range(2001, 30).ToArray();

        var artworks = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var roleEntries = roleIds.Select(id =>
        {
            var uri = $"https://mock.local/role/{id}.png";
            using var art = CreateDistinctCardArtwork(300, 514, id, similarArchwayVariant: false);
            artworks[uri] = EncodeBitmap(art, SKEncodedImageFormat.Png);
            return new DeckCardCatalogEntry(id, $"Role {id}", uri, DeckCardKind.Role);
        }).ToArray();

        var actionEntries = actionIds.Select(id =>
        {
            var uri = $"https://mock.local/action/{id}.png";
            using var art = CreateDistinctCardArtwork(300, 514, id, similarArchwayVariant: false);
            artworks[uri] = EncodeBitmap(art, SKEncodedImageFormat.Png);
            return new DeckCardCatalogEntry(id, $"Action {id}", uri, DeckCardKind.Action);
        }).ToArray();

        // Corrupt role slot #2 with a flat unrelated rectangle so confidence drops sharply.
        var exportBytes = RenderSyntheticExportDeck(
            roleIds,
            actionIds,
            artworks,
            goldDynamicRoleSlots: [],
            goldDynamicActionSlots: [],
            arcaneActionSlots: [],
            corruptRoleSlotIndex: 1
        );

        var fallback = new RecordingFallback();
        await using var provider = BuildServiceProvider(
            new DeckCardCatalogSnapshot(roleEntries, actionEntries),
            artworks,
            new StubDeckCodeEncoder(FakeSharingCode),
            fallback
        );

        var scanner = provider.GetRequiredService<IDeckImageScannerService>();
        var result = await scanner.ScanAsync(new DeckImageScanRequest(exportBytes, "image/png", "deck.png"));

        Assert.True(result.Succeeded);
        Assert.Equal(FakeSharingCode, result.SharingCode);
        Assert.True(result.NeedsReview);
        Assert.Contains(result.FlaggedSlots, s => s.Kind == DeckCardKind.Role && s.SlotIndex == 2);
        Assert.All(result.FlaggedSlots, s => Assert.NotEmpty(s.Candidates));
        Assert.Equal(1, fallback.CallCount);
    }

    [Fact]
    public async Task FingerprintIndex_SkipsBrokenIconWithWarning_AndChangesSignatureOnCatalogUpdate()
    {
        using var roleArt = CreateDistinctCardArtwork(300, 514, 1001, false);
        using var actionArt = CreateDistinctCardArtwork(300, 514, 2001, false);

        var artworks = new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["https://mock.local/role/1001.png"] = EncodeBitmap(roleArt, SKEncodedImageFormat.Png),
            ["https://mock.local/action/2001.png"] = EncodeBitmap(actionArt, SKEncodedImageFormat.Png)
        };

        var catalogV1 = new DeckCardCatalogSnapshot(
            RoleCards:
            [
                new DeckCardCatalogEntry(1001, "Role 1", "https://mock.local/role/1001.png", DeckCardKind.Role),
                new DeckCardCatalogEntry(1002, "Broken Role", "https://mock.local/role/missing.png", DeckCardKind.Role)
            ],
            ActionCards:
            [
                new DeckCardCatalogEntry(2001, "Action 1", "https://mock.local/action/2001.png", DeckCardKind.Action)
            ]
        );

        var catalogV2 = catalogV1 with
        {
            RoleCards = [.. catalogV1.RoleCards, new DeckCardCatalogEntry(1003, "New Role", "https://mock.local/role/1001.png", DeckCardKind.Role)]
        };

        var sig1 = CardFingerprintIndexService.ComputeCatalogSignature(
            catalogV1, CardArtworkDescriptorExtractor.DescriptorVersion, 0.09);
        var sig2 = CardFingerprintIndexService.ComputeCatalogSignature(
            catalogV2, CardArtworkDescriptorExtractor.DescriptorVersion, 0.09);
        Assert.NotEqual(sig1, sig2);

        await using var provider = BuildServiceProvider(
            catalogV1, artworks, new StubDeckCodeEncoder(FakeSharingCode), NoOpDeckImageScanFallback.Instance);

        var indexService = provider.GetRequiredService<CardFingerprintIndexService>();
        var index = await indexService.GetOrBuildAsync(catalogV1);

        Assert.Single(index.RoleCards);
        Assert.Equal(1001, index.RoleCards[0].CardId);
        Assert.Single(index.ActionCards);
    }

    private static ServiceProvider BuildServiceProvider(
        DeckCardCatalogSnapshot catalog,
        Dictionary<string, byte[]> artworks,
        IDeckCodeEncoder encoder,
        IDeckImageScanFallback fallback
    )
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHybridCache();
        services.AddSingleton(new HttpClient(new InMemoryArtworkHandler(artworks)));
        services.AddGitcgSkia();
        services.AddSingleton<IDeckCardCatalogProvider>(new StubCatalogProvider(catalog));
        services.AddSingleton(encoder);
        services.AddSingleton(fallback);
        return services.BuildServiceProvider();
    }

    private static byte[] RenderSyntheticExportDeck(
        int[] roleIds,
        int[] actionIds,
        Dictionary<string, byte[]> artworks,
        int[] goldDynamicRoleSlots,
        int[] goldDynamicActionSlots,
        int[] arcaneActionSlots,
        int? corruptRoleSlotIndex = null
    )
    {
        var layout = DeckImageLayoutSpec.Standard1200x1630;
        using var canvasBitmap = new SKBitmap(layout.ReferenceWidth, layout.ReferenceHeight, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(canvasBitmap);
        canvas.Clear(new SKColor(219, 213, 206));

        var roleRects = layout.GetRoleSlotRects();
        for (var i = 0; i < roleRects.Count; i++)
        {
            var slot = roleRects[i];
            if (corruptRoleSlotIndex == i)
            {
                using var corruptPaint = new SKPaint { Color = new SKColor(240, 240, 240), IsAntialias = true };
                canvas.DrawRect(SKRect.Create(slot.X, slot.Y, slot.Width, slot.Height), corruptPaint);
                continue;
            }

            var bytes = artworks[$"https://mock.local/role/{roleIds[i]}.png"];
            using var art = SKBitmap.Decode(bytes);
            var isGold = goldDynamicRoleSlots.Contains(i);
            DrawCardWithBorder(canvas, art, slot, isGold ? new SKColor(225, 185, 70) : new SKColor(65, 65, 72), isGold ? 1.06f : 1.0f);
        }

        var actionRects = layout.GetActionSlotRects();
        for (var i = 0; i < actionRects.Count; i++)
        {
            var slot = actionRects[i];
            var bytes = artworks[$"https://mock.local/action/{actionIds[i]}.png"];
            using var art = SKBitmap.Decode(bytes);
            var isGold = goldDynamicActionSlots.Contains(i);
            var isArcane = arcaneActionSlots.Contains(i);
            var borderColor = isArcane
                ? new SKColor(115, 165, 225)
                : isGold
                    ? new SKColor(225, 185, 70)
                    : new SKColor(70, 68, 66);

            DrawCardWithBorder(canvas, art, slot, borderColor, isGold ? 1.06f : 1.0f);
        }

        return EncodeBitmap(canvasBitmap, SKEncodedImageFormat.Png);
    }

    private static void DrawCardWithBorder(
        SKCanvas canvas,
        SKBitmap artwork,
        DeckSlotRect slot,
        SKColor borderColor,
        float brightnessScale
    )
    {
        var dest = SKRect.Create(slot.X, slot.Y, slot.Width, slot.Height);
        using var paint = new SKPaint();
        if (Math.Abs(brightnessScale - 1.0f) > 0.001f)
        {
            paint.ColorFilter = SKColorFilter.CreateColorMatrix([
                brightnessScale, 0, 0, 0, 0,
                0, brightnessScale, 0, 0, 0,
                0, 0, brightnessScale, 0, 0,
                0, 0, 0, 1, 0
            ]);
        }

        canvas.DrawBitmap(artwork, dest, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), paint);

        var strokeW = Math.Max(4f, slot.Width * 0.07f);
        using var borderPaint = new SKPaint
        {
            Color = borderColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = strokeW,
            IsAntialias = true
        };
        canvas.DrawRect(
            SKRect.Create(slot.X + (strokeW / 2), slot.Y + (strokeW / 2), slot.Width - strokeW, slot.Height - strokeW),
            borderPaint
        );
    }

    private static SKBitmap CreateDistinctCardArtwork(int width, int height, int seed, bool similarArchwayVariant)
    {
        var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        var rng = new Random((seed * 7919) + 17);

        if (similarArchwayVariant)
        {
            // Dark archway silhouette shared between two cards, differentiated by inner accent color & shape.
            canvas.Clear(new SKColor(28, 28, 36));
            using var archPaint = new SKPaint { Color = new SKColor(58, 52, 70), IsAntialias = true };
            canvas.DrawOval(SKRect.Create(45, 70, width - 90, height - 100), archPaint);

            var accent = seed % 2 == 0 ? new SKColor(210, 95, 70) : new SKColor(70, 185, 210);
            using var innerPaint = new SKPaint { Color = accent, IsAntialias = true };
            if (seed % 2 == 0)
            {
                canvas.DrawRect(SKRect.Create(95, 160, 110, 190), innerPaint);
            }
            else
            {
                canvas.DrawCircle(width / 2f, height * 0.55f, 70, innerPaint);
            }

            return bitmap;
        }

        var bg = new SKColor((byte)rng.Next(20, 220), (byte)rng.Next(20, 220), (byte)rng.Next(20, 220));
        var bg2 = new SKColor((byte)rng.Next(20, 220), (byte)rng.Next(20, 220), (byte)rng.Next(20, 220));
        using (var shader = SKShader.CreateLinearGradient(
                   new SKPoint(0, 0),
                   new SKPoint(width, height),
                   [bg, bg2],
                   SKShaderTileMode.Clamp))
        using (var bgPaint = new SKPaint { Shader = shader })
        {
            canvas.DrawRect(0, 0, width, height, bgPaint);
        }

        for (var k = 0; k < 6; k++)
        {
            using var shapePaint = new SKPaint
            {
                Color = new SKColor((byte)rng.Next(0, 255), (byte)rng.Next(0, 255), (byte)rng.Next(0, 255)),
                IsAntialias = true
            };

            var x = rng.Next(20, width - 90);
            var y = rng.Next(30, height - 110);
            var w = rng.Next(45, 120);
            var h = rng.Next(50, 130);

            if ((k + seed) % 3 == 0)
                canvas.DrawCircle(x + (w / 2f), y + (h / 2f), Math.Min(w, h) / 2f, shapePaint);
            else if ((k + seed) % 3 == 1)
                canvas.DrawRect(SKRect.Create(x, y, w, h), shapePaint);
            else
                canvas.DrawOval(SKRect.Create(x, y, w, h), shapePaint);
        }

        return bitmap;
    }

    private static byte[] CreateSolidPngBytes(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        bitmap.Erase(new SKColor(219, 213, 206));
        return EncodeBitmap(bitmap, format);
    }

    private static byte[] EncodeBitmap(SKBitmap bitmap, SKEncodedImageFormat format)
    {
        using var data = bitmap.Encode(format, 92);
        return data.ToArray();
    }

    private sealed class StubCatalogProvider(DeckCardCatalogSnapshot snapshot) : IDeckCardCatalogProvider
    {
        public ValueTask<DeckCardCatalogSnapshot> GetCatalogAsync(string lang = "en-us", CancellationToken cancellationToken = default)
            => ValueTask.FromResult(snapshot);
    }

    private sealed class StubDeckCodeEncoder(string code) : IDeckCodeEncoder
    {
        public ValueTask<string?> EncodeAsync(
            IReadOnlyList<int> roleCardIds,
            IReadOnlyList<int> actionCardIds,
            string lang = "en-us",
            CancellationToken cancellationToken = default) => ValueTask.FromResult<string?>(code);
    }

    private sealed class RecordingFallback : IDeckImageScanFallback
    {
        public int CallCount { get; private set; }

        public ValueTask<DeckImageScanResult?> TryFallbackAsync(
            DeckImageScanRequest request,
            DeckImageScanResult primaryResult,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return ValueTask.FromResult<DeckImageScanResult?>(null);
        }
    }

    [Fact]
    public async Task FingerprintIndex_CachesCompleteIndex_SkipsLongTermCacheOnPartial_AndFailsWhenEmpty()
    {
        using var role1Bitmap = CreateDistinctCardArtwork(300, 500, 1, similarArchwayVariant: false);
        using var role2Bitmap = CreateDistinctCardArtwork(300, 500, 2, similarArchwayVariant: false);
        using var action1Bitmap = CreateDistinctCardArtwork(300, 500, 101, similarArchwayVariant: false);
        var role1Bytes = EncodeBitmap(role1Bitmap, SKEncodedImageFormat.Png);
        var role2Bytes = EncodeBitmap(role2Bitmap, SKEncodedImageFormat.Png);
        var action1Bytes = EncodeBitmap(action1Bitmap, SKEncodedImageFormat.Png);

        var catalog = new DeckCardCatalogSnapshot(
            RoleCards:
            [
                new DeckCardCatalogEntry(1101, "Role 1", "https://example.test/r1.png", DeckCardKind.Role),
                new DeckCardCatalogEntry(1102, "Role 2", "https://example.test/r2.png", DeckCardKind.Role)
            ],
            ActionCards:
            [
                new DeckCardCatalogEntry(332001, "Action 1", "https://example.test/a1.png", DeckCardKind.Action)
            ]
        );

        var requestCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var role2Available = false;

        var handler = new DynamicArtworkHandler(uri =>
        {
            requestCounts[uri] = requestCounts.GetValueOrDefault(uri) + 1;
            return uri switch
            {
                "https://example.test/r1.png" => role1Bytes,
                "https://example.test/r2.png" => role2Available ? role2Bytes : null,
                "https://example.test/a1.png" => action1Bytes,
                _ => null
            };
        });

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHybridCache();
        services.Configure<DeckImageScannerOptions>(opt =>
        {
            opt.MaxConcurrentArtworkDownloads = 2;
            opt.FingerprintCacheTtl = TimeSpan.FromDays(1);
        });
        services.AddSingleton(sp => new ImageCacheService(
            new HttpClient(handler),
            sp.GetRequiredService<HybridCache>()
        ));
        services.AddSingleton<CardFingerprintIndexService>();

        await using var provider = services.BuildServiceProvider();
        var indexService = provider.GetRequiredService<CardFingerprintIndexService>();

        // First call: role2 fails -> partial index returned, NOT cached.
        var partialIndex = await indexService.GetOrBuildAsync(catalog);
        Assert.Single(partialIndex.RoleCards);
        Assert.Single(partialIndex.ActionCards);
        Assert.Equal(1, requestCounts["https://example.test/r2.png"]);

        // Second call: role2 recovers -> cache was not poisoned, so it rebuilds completely.
        role2Available = true;
        var completeIndex = await indexService.GetOrBuildAsync(catalog);
        Assert.Equal(2, requestCounts["https://example.test/r2.png"]);
        Assert.Equal(2, completeIndex.RoleCards.Count);
        Assert.Single(completeIndex.ActionCards);

        // Third call: complete index IS cached -> no additional HTTP requests.
        var cachedIndex = await indexService.GetOrBuildAsync(catalog);
        Assert.Equal(2, cachedIndex.RoleCards.Count);
        Assert.Equal(2, requestCounts["https://example.test/r2.png"]);

        // Zero roles succeeding -> throws explicitly and writes nothing to cache.
        var emptyCatalog = new DeckCardCatalogSnapshot(
            RoleCards: [new DeckCardCatalogEntry(9999, "Missing Role", "https://example.test/missing.png", DeckCardKind.Role)],
            ActionCards: [new DeckCardCatalogEntry(332001, "Action 1", "https://example.test/a1.png", DeckCardKind.Action)]
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() => indexService.GetOrBuildAsync(emptyCatalog).AsTask());
        Assert.Equal(1, requestCounts["https://example.test/missing.png"]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => indexService.GetOrBuildAsync(emptyCatalog).AsTask());
        Assert.Equal(2, requestCounts["https://example.test/missing.png"]);
    }

    private sealed class DynamicArtworkHandler(Func<string, byte[]?> resolver) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var key = request.RequestUri?.ToString() ?? string.Empty;
            var bytes = resolver(key);
            if (bytes is not null)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(bytes)
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private sealed class InMemoryArtworkHandler(Dictionary<string, byte[]> artworks) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var key = request.RequestUri?.ToString() ?? string.Empty;
            if (artworks.TryGetValue(key, out var bytes))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(bytes)
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
