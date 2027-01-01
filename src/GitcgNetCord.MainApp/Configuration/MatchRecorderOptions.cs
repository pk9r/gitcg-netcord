using System.ComponentModel.DataAnnotations;

namespace GitcgNetCord.MainApp.Configuration;

public sealed class MatchRecorderOptions
{
    public const string ConfigurationSectionName = "MatchRecorder";

    /// <summary>
    /// Feature flag controlling whether Match Recorder routes, endpoints, writes, and DbContext are active.
    /// Defaults to false for safe dark-launch and rollback.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Shared secret required to persist, edit, or delete match records on the server.
    /// When empty, server writes fail closed while local drafts and read-only replays stay available.
    /// </summary>
    public string? OperatorToken { get; set; }

    [Required]
    public string DefaultGameVersion { get; set; } = "current";

    [Range(1024, 50 * 1024 * 1024)]
    public int MaxUploadBytes { get; set; } = 10 * 1024 * 1024;

    [Range(1, 20)]
    public int MaxFailedTokenAttempts { get; set; } = 5;

    [Range(1, 120)]
    public int TokenLockoutMinutes { get; set; } = 5;
}
