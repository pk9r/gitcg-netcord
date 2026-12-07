namespace GitcgNetCord.MainApp.Configuration;

public sealed class HoyolabAuthPocOptions
{
    public const string ConfigurationSectionName = "HoyolabAuthPoc";

    /// <summary>
    /// Overrides whether the isolated HoYoLAB password-login POC page and endpoints are mapped.
    /// When null, defaults to enabled in Development and disabled in all other environments.
    /// </summary>
    public bool? Enabled { get; set; }
}
