namespace HoyolabHttpClient.Configuration;

/// <summary>
/// Configuration options for non-production HoYoLAB HTTP mocking.
/// </summary>
public class HoyolabMockOptions
{
    public const string ConfigurationSectionName = "HoyolabMock";

    /// <summary>
    /// Enables mock responses for requests carrying mock-token cookies in non-production environments.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Token prefix used to distinguish mock cookies from real user HoYoLAB tokens.
    /// </summary>
    public string MockTokenPrefix { get; set; } = "mock-";

    public string MockHoyolabUserId { get; set; } = "90000001";

    public string MockGameRoleId { get; set; } = "800000001";

    public string MockRegion { get; set; } = "os_asia";

    public string MockNickname { get; set; } = "MockTraveler";

    /// <summary>
    /// When <see langword="true"/>, unauthenticated card dictionary endpoints are also mocked.
    /// </summary>
    public bool MockDictionaryEndpoints { get; set; }
}
