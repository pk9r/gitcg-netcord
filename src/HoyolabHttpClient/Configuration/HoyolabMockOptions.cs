namespace HoyolabHttpClient.Configuration;

public class HoyolabMockOptions
{
    public const string ConfigurationSectionName = "HoyolabMock";

    public bool Enabled { get; set; }
    public string MockToken { get; set; } = "dev-mock-token";
    public string MockHoyolabUserId { get; set; } = "900000001";
    public string MockGameRoleId { get; set; } = "800000001";
    public string MockRegion { get; set; } = "os_asia";
    public string MockNickname { get; set; } = "Traveler";
}
