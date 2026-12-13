using System.ComponentModel.DataAnnotations;

namespace GitcgNetCord.Core.Configuration;

public class MatchTrackingOptions
{
    public const string ConfigurationSectionName = "MatchTracking";

    [Range(1, 1440)]
    public int PollingIntervalMinutes { get; set; } = 5;

    [Range(0, 60000)]
    public int AccountThrottleMs { get; set; } = 1500;

    public List<string> WhitelistedMatchTypes { get; set; } =
    [
        "Matching Mode",
        "Arena of Champions",
        "Teammate Invitation"
    ];

    public List<string> ToggleableMatchTypes { get; set; } =
    [
        "Teammate Invitation"
    ];

    [Required]
    public string NotificationStreamKey { get; set; } = "gitcg:match-tracking:notifications";

    [Required]
    public string NotificationConsumerGroup { get; set; } = "main-app";

    [Required]
    public string NotificationConsumerName { get; set; } = "main-app-primary";
}
