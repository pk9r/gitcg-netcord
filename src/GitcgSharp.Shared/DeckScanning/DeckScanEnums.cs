namespace GitcgSharp.Shared.DeckScanning;

public enum DeckScanFailureReason
{
    None = 0,
    UnsupportedMediaType,
    FileTooLarge,
    InvalidImage,
    ImageTooLarge,
    UnsupportedLayout,
    CatalogUnavailable,
    EncodingFailed,
    Cancelled
}

public enum DeckCardKind
{
    Role = 0,
    Action = 1
}
