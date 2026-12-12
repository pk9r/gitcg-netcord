using System.Net;
using System.Text;

namespace GitcgSkia.Preview;

public sealed record PreviewGalleryItem(
    string FileName,
    string CreatorKey,
    string ScenarioName,
    string Description,
    int Width,
    int Height,
    long SizeBytes
);

public static class PreviewGalleryGenerator
{
    public static string BuildHtml(
        IReadOnlyList<PreviewGalleryItem> items,
        string modeLabel,
        DateTimeOffset generatedAtUtc
    )
    {
        var cards = new StringBuilder();
        foreach (var item in items)
        {
            var encodedFile = WebUtility.HtmlEncode(item.FileName);
            var encodedCreator = WebUtility.HtmlEncode(item.CreatorKey);
            var encodedScenario = WebUtility.HtmlEncode(item.ScenarioName);
            var encodedDesc = WebUtility.HtmlEncode(item.Description);
            var sizeKb = (item.SizeBytes / 1024.0).ToString("F1");

            cards.AppendLine(
                $"""
                <article class="card">
                  <header class="card-header">
                    <div>
                      <span class="badge">{encodedCreator}</span>
                      <h2>{encodedScenario}</h2>
                    </div>
                    <span class="meta">{item.Width}×{item.Height} px · {sizeKb} KB</span>
                  </header>
                  <p class="desc">{encodedDesc}</p>
                  <a class="preview-frame" href="{encodedFile}" target="_blank" rel="noopener">
                    <img src="{encodedFile}" alt="{encodedScenario}" loading="lazy" />
                  </a>
                </article>
                """);
        }

        return $$"""
        <!doctype html>
        <html lang="en">
        <head>
          <meta charset="utf-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1" />
          <title>GitcgSkia Preview Gallery</title>
          <style>
            :root {
              color-scheme: dark;
              --bg: #0f131a;
              --surface: #181e29;
              --border: #2a3345;
              --text: #e6edf7;
              --muted: #9aa7bd;
              --accent: #4cc2ff;
            }
            * { box-sizing: border-box; }
            body {
              margin: 0;
              padding: 24px;
              font-family: system-ui, -apple-system, Segoe UI, Roboto, sans-serif;
              background: var(--bg);
              color: var(--text);
            }
            .top-bar {
              display: flex;
              flex-wrap: wrap;
              justify-content: space-between;
              align-items: baseline;
              gap: 12px;
              margin-bottom: 24px;
              border-bottom: 1px solid var(--border);
              padding-bottom: 14px;
            }
            .top-bar h1 { margin: 0; font-size: 1.4rem; }
            .top-bar .summary { color: var(--muted); font-size: 0.92rem; }
            .grid {
              display: grid;
              grid-template-columns: repeat(auto-fit, minmax(460px, 1fr));
              gap: 20px;
            }
            .card {
              background: var(--surface);
              border: 1px solid var(--border);
              border-radius: 12px;
              padding: 16px;
              display: flex;
              flex-direction: column;
              gap: 10px;
            }
            .card-header {
              display: flex;
              justify-content: space-between;
              align-items: flex-start;
              gap: 12px;
            }
            .card-header h2 {
              margin: 6px 0 0;
              font-size: 1.05rem;
            }
            .badge {
              display: inline-block;
              padding: 2px 8px;
              border-radius: 999px;
              background: rgba(76, 194, 255, 0.16);
              color: var(--accent);
              font-size: 0.78rem;
              font-weight: 600;
            }
            .meta {
              color: var(--muted);
              font-size: 0.85rem;
              white-space: nowrap;
            }
            .desc {
              margin: 0;
              color: var(--muted);
              font-size: 0.88rem;
            }
            .preview-frame {
              display: block;
              border-radius: 8px;
              border: 1px solid var(--border);
              padding: 10px;
              background-color: #202634;
              background-image:
                linear-gradient(45deg, #272f40 25%, transparent 25%),
                linear-gradient(-45deg, #272f40 25%, transparent 25%),
                linear-gradient(45deg, transparent 75%, #272f40 75%),
                linear-gradient(-45deg, transparent 75%, #272f40 75%);
              background-size: 20px 20px;
              background-position: 0 0, 0 10px, 10px -10px, -10px 0;
              text-align: center;
              overflow: auto;
            }
            .preview-frame img {
              max-width: 100%;
              height: auto;
              display: inline-block;
              border-radius: 4px;
            }
          </style>
        </head>
        <body>
          <header class="top-bar">
            <h1>GitcgSkia Preview Gallery</h1>
            <div class="summary">Mode: <strong>{{WebUtility.HtmlEncode(modeLabel)}}</strong> · {{items.Count}} image(s) · Generated {{generatedAtUtc:yyyy-MM-dd HH:mm:ss}} UTC</div>
          </header>
          <main class="grid">
            {{cards}}
          </main>
        </body>
        </html>
        """;
    }
}
