using System.Drawing;
using System.Globalization;
using System.Text;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.MainApp.Commands.Interactions;
using GitcgNetCord.MainApp.Extensions;
using GitcgSharp.Shared.DeckScanning;
using NetCord;
using NetCord.Rest;
using Color = System.Drawing.Color;

namespace GitcgNetCord.MainApp.Infrastructure.DeckScanning;

public sealed record AttachmentDownloadResult(
    bool Succeeded,
    byte[] Bytes,
    string? ContentType,
    string? FileName,
    string? ErrorMessage
);

public sealed record AttachmentSelectionResult(
    IReadOnlyList<Attachment> SupportedAttachments,
    int TotalImageLikeCount,
    bool ExceedsMessageLimit,
    bool HasOversizedOrUnsupportedImage
);

public sealed class DeckImageAttachmentDownloader(
    IHttpClientFactory httpClientFactory
)
{
    public const string HttpClientName = "DeckImageDownload";

    private static readonly Dictionary<string, string> ExtensionToMime = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".webp"] = "image/webp"
    };

    public async ValueTask<AttachmentDownloadResult> DownloadAsync(
        Attachment attachment,
        DeckImageScannerOptions options,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(attachment);
        ArgumentNullException.ThrowIfNull(options);

        var contentType = ResolveContentType(attachment);
        if (!IsAllowedContentType(contentType, options.AllowedContentTypes))
        {
            return new AttachmentDownloadResult(
                Succeeded: false,
                Bytes: [],
                ContentType: contentType,
                FileName: attachment.FileName,
                ErrorMessage: "Unsupported image format. Please upload a PNG, JPEG, or WebP image."
            );
        }

        if (attachment.Size > options.MaxFileSizeBytes)
        {
            return new AttachmentDownloadResult(
                Succeeded: false,
                Bytes: [],
                ContentType: contentType,
                FileName: attachment.FileName,
                ErrorMessage: $"Image exceeds the maximum allowed size of {options.MaxFileSizeBytes / (1024 * 1024)} MB."
            );
        }

        var client = httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.GetAsync(
            attachment.Url,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken
        );

        if (!response.IsSuccessStatusCode)
        {
            return new AttachmentDownloadResult(
                Succeeded: false,
                Bytes: [],
                ContentType: contentType,
                FileName: attachment.FileName,
                ErrorMessage: $"Failed to download attachment (HTTP {(int)response.StatusCode})."
            );
        }

        if (response.Content.Headers.ContentLength is long contentLength &&
            contentLength > options.MaxFileSizeBytes)
        {
            return new AttachmentDownloadResult(
                Succeeded: false,
                Bytes: [],
                ContentType: contentType,
                FileName: attachment.FileName,
                ErrorMessage: $"Image exceeds the maximum allowed size of {options.MaxFileSizeBytes / (1024 * 1024)} MB."
            );
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        long totalRead = 0;

        while (true)
        {
            var bytesRead = await stream.ReadAsync(chunk, cancellationToken);
            if (bytesRead == 0)
                break;

            totalRead += bytesRead;
            if (totalRead > options.MaxFileSizeBytes)
            {
                return new AttachmentDownloadResult(
                    Succeeded: false,
                    Bytes: [],
                    ContentType: contentType,
                    FileName: attachment.FileName,
                    ErrorMessage: $"Image exceeds the maximum allowed size of {options.MaxFileSizeBytes / (1024 * 1024)} MB."
                );
            }

            buffer.Write(chunk, 0, bytesRead);
        }

        return new AttachmentDownloadResult(
            Succeeded: true,
            Bytes: buffer.ToArray(),
            ContentType: contentType,
            FileName: attachment.FileName,
            ErrorMessage: null
        );
    }

    public static AttachmentSelectionResult SelectImageAttachments(
        IEnumerable<Attachment> attachments,
        DeckImageScannerOptions options
    )
    {
        ArgumentNullException.ThrowIfNull(attachments);
        ArgumentNullException.ThrowIfNull(options);

        var supported = new List<Attachment>();
        var totalImageLike = 0;
        var hasInvalid = false;

        foreach (var attachment in attachments)
        {
            var contentType = ResolveContentType(attachment);
            var isImageLike =
                (!string.IsNullOrWhiteSpace(contentType) &&
                 contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) ||
                IsImageExtension(attachment.FileName);

            if (!isImageLike)
                continue;

            totalImageLike++;

            if (!IsAllowedContentType(contentType, options.AllowedContentTypes) ||
                attachment.Size > options.MaxFileSizeBytes)
            {
                hasInvalid = true;
                continue;
            }

            supported.Add(attachment);
        }

        var exceedsLimit = totalImageLike > options.MaxAttachmentsPerMessage;
        return new AttachmentSelectionResult(
            SupportedAttachments: supported,
            TotalImageLikeCount: totalImageLike,
            ExceedsMessageLimit: exceedsLimit,
            HasOversizedOrUnsupportedImage: hasInvalid
        );
    }

    public static string? ResolveContentType(Attachment attachment)
    {
        if (!string.IsNullOrWhiteSpace(attachment.ContentType))
        {
            var semiIndex = attachment.ContentType.IndexOf(';');
            return (semiIndex >= 0 ? attachment.ContentType[..semiIndex] : attachment.ContentType).Trim();
        }

        var ext = Path.GetExtension(attachment.FileName);
        if (!string.IsNullOrEmpty(ext) && ExtensionToMime.TryGetValue(ext, out var mime))
        {
            return mime;
        }

        return null;
    }

    public static bool IsAllowedContentType(string? contentType, IReadOnlyList<string> allowedContentTypes)
    {
        if (string.IsNullOrWhiteSpace(contentType))
            return false;

        for (var i = 0; i < allowedContentTypes.Count; i++)
        {
            if (string.Equals(contentType, allowedContentTypes[i], StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static string? FormatLowConfidenceWarning(DeckImageScanResult result, int maxShownSlots = 8)
    {
        ArgumentNullException.ThrowIfNull(result);

        var flagged = result.FlaggedSlots;
        if (flagged.Count == 0)
            return null;

        var sb = new StringBuilder();
        sb.AppendLine("⚠️ **Low-confidence slots detected — please verify before locking this deck:**");

        var toShow = Math.Min(flagged.Count, maxShownSlots);
        for (var i = 0; i < toShow; i++)
        {
            var slot = flagged[i];
            var kindLabel = slot.Kind == DeckCardKind.Role ? "Role" : "Action";
            var candidatesText = string.Join(
                ", ",
                slot.Candidates.Select(c => $"{c.Name} (`{c.CardId}`, {Math.Round(c.Score * 100.0).ToString("0", CultureInfo.InvariantCulture)}%)")
            );
            sb.AppendLine($"- {kindLabel} #{slot.SlotIndex}: {candidatesText}");
        }

        if (flagged.Count > maxShownSlots)
        {
            sb.AppendLine($"- ...and {flagged.Count - maxShownSlots} more slot(s).");
        }

        return sb.ToString().TrimEnd();
    }

    public static ComponentContainerProperties BuildDeckContainer(
        string title,
        string deckImageUrl,
        string sharingCode,
        DeckImageScanResult scanResult
    )
    {
        var accentColor = scanResult.NeedsReview
            ? Color.Orange.ToNetCordColor()
            : Color.Purple.ToNetCordColor();

        var container = new ComponentContainerProperties()
            .WithAccentColor(accentColor)
            .AddComponents(
                new TextDisplayProperties($"## {title}")
            );

        var warningText = FormatLowConfidenceWarning(scanResult);
        if (!string.IsNullOrEmpty(warningText))
        {
            container.AddComponents(new TextDisplayProperties(warningText));
        }

        container.AddComponents(
            new MediaGalleryProperties().AddItems(
                new MediaGalleryItemProperties(new ComponentMediaProperties(deckImageUrl))
            ),
            new TextDisplayProperties($"`{sharingCode}`"),
            new ActionRowProperties([
                CopySharingCodeComponentInteraction.CreateCopySharingCodeButton(sharingCode)
            ])
        );

        return container;
    }

    public static ComponentContainerProperties BuildErrorContainer(string title, string description)
    {
        return new ComponentContainerProperties()
            .WithAccentColor(Color.Red.ToNetCordColor())
            .AddComponents(
                new TextDisplayProperties($"## {title}"),
                new TextDisplayProperties(description)
            );
    }

    private static bool IsImageExtension(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return false;

        var ext = Path.GetExtension(fileName);
        return ext.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
               ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
               ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) ||
               ext.Equals(".webp", StringComparison.OrdinalIgnoreCase) ||
               ext.Equals(".gif", StringComparison.OrdinalIgnoreCase) ||
               ext.Equals(".bmp", StringComparison.OrdinalIgnoreCase);
    }
}
