namespace GitcgNetCord.Tournament.Components.StarCup.Models;

public static class StarCupLocalizer
{
    public static string Text(BroadcastLanguage lang, string vi, string en)
        => lang == BroadcastLanguage.Vi ? vi : en;

    public static string FormatBadge(BroadcastLanguage lang, StarCupMatchFormat format) => format switch
    {
        StarCupMatchFormat.Bo1Timed40 => Text(lang, "BO1 · 40 PHÚT", "BO1 · 40 MIN"),
        StarCupMatchFormat.Bo3SwapArmageddon => Text(lang, "BO3 · HOÁN ĐỔI & ARMAGEDDON", "BO3 · SWAP & ARMAGEDDON"),
        StarCupMatchFormat.GrandFinalCrownBo5Bo7 => Text(lang, "CHUNG KẾT · BO5/BO7 VƯƠNG MIỆN", "GRAND FINAL · BO5/BO7 CROWN"),
        _ => string.Empty
    };

    public static string DeckStatus(BroadcastLanguage lang, DeckSlotStatus status) => status switch
    {
        DeckSlotStatus.Active => Text(lang, "ĐANG DÙNG", "ACTIVE"),
        DeckSlotStatus.Won => Text(lang, "ĐÃ THẮNG", "WON"),
        DeckSlotStatus.Banned => Text(lang, "BỊ CẤM", "BANNED"),
        DeckSlotStatus.Hidden => Text(lang, "ĐÃ ẨN", "HIDDEN"),
        _ => Text(lang, "CHỜ", "READY")
    };

    public static string CheckmateBanner(BroadcastLanguage lang)
        => Text(lang, "VÁN CHIẾU TƯỚNG", "CHECKMATE GAME");

    public static string SuddenDeathBanner(BroadcastLanguage lang)
        => Text(lang, "SUDDEN DEATH · THẮNG LÀ VÔ ĐỊCH", "SUDDEN DEATH · WINNER TAKES ALL");

    public static string GeniusCrownLabel(BroadcastLanguage lang)
        => Text(lang, "VƯƠNG MIỆN THIÊN TÀI", "GENIUS CROWN");

    public static string ArmageddonTitle(BroadcastLanguage lang)
        => Text(lang, "ARMAGEDDON · HIỆP TRỰC TIẾP", "ARMAGEDDON · LIVE ROUND");

    public static string ExceededBidLabel(BroadcastLanguage lang)
        => Text(lang, "VƯỢT MỨC ĐẤU GIÁ!", "BID LIMIT EXCEEDED!");

    public static string FormatTimer(int? seconds, bool isOverdue, BroadcastLanguage lang)
    {
        if (isOverdue)
        {
            return Text(lang, "QUÁ GIỜ · CHỜ TRỌNG TÀI", "OVERDUE · REFEREE");
        }

        if (seconds is null)
        {
            return Text(lang, "TRỰC TIẾP", "LIVE");
        }

        var clamped = Math.Max(0, seconds.Value);
        var ts = TimeSpan.FromSeconds(clamped);
        return $"{(int)ts.TotalMinutes:00}:{ts.Seconds:00}";
    }

    public static string DeckCategoryLabel(BroadcastLanguage lang, string category) => category switch
    {
        "Equipment" => Text(lang, "Trang Bị", "Equipment"),
        "Support" => Text(lang, "Hỗ Trợ", "Support"),
        "Event" => Text(lang, "Sự Kiện", "Event"),
        "Arcane" => Text(lang, "Bí Truyền", "Arcane Legend"),
        _ => category
    };
}
