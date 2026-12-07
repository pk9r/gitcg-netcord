using System.ComponentModel.DataAnnotations;
using GitcgNetCord.MainApp.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace GitcgNetCord.MainApp.Tests.Configuration;

public class HoyolabWebAuthOptionsTests
{
    [Fact]
    public void Defaults_AreValidAndDisableWebAuthWhenPublicBaseUrlUnset()
    {
        var options = new HoyolabWebAuthOptions();

        Assert.Equal(5, options.SessionTtlMinutes);
        Assert.Equal(5, options.MaxLoginAttemptsPerSession);
        Assert.Equal(10, options.UserRateLimitMaxAttempts);
        Assert.Equal(10, options.UserRateLimitWindowMinutes);
        Assert.False(options.TryGetPublicBaseUri(out var uri));
        Assert.Null(uri);

        var results = new List<ValidationResult>();
        Assert.True(Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true));
    }

    [Theory]
    [InlineData("https://bot.example.com", "https://bot.example.com/")]
    [InlineData("https://bot.example.com/subpath/", "https://bot.example.com/subpath/")]
    [InlineData("http://localhost:5290", "http://localhost:5290/")]
    public void TryGetPublicBaseUri_NormalizesValidHttpAndHttpsUrls(string configured, string expected)
    {
        var options = new HoyolabWebAuthOptions { PublicBaseUrl = configured };

        Assert.True(options.TryGetPublicBaseUri(out var uri));
        Assert.Equal(expected, uri?.ToString());

        var results = new List<ValidationResult>();
        Assert.True(Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true));
    }

    [Theory]
    [InlineData("not-a-url")]
    [InlineData("ftp://bot.example.com")]
    [InlineData("/relative/path")]
    public void Validate_RejectsInvalidPublicBaseUrl(string invalidUrl)
    {
        var options = new HoyolabWebAuthOptions { PublicBaseUrl = invalidUrl };
        var results = new List<ValidationResult>();

        Assert.False(Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true));
        Assert.Contains(results, r => r.MemberNames.Contains(nameof(HoyolabWebAuthOptions.PublicBaseUrl)));
    }

    [Fact]
    public void OptionsBinding_BindsFromConfigurationAndValidatesRanges()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HoyolabWebAuth:PublicBaseUrl"] = "https://tcg.example.com",
                ["HoyolabWebAuth:SessionTtlMinutes"] = "10",
                ["HoyolabWebAuth:MaxLoginAttemptsPerSession"] = "3",
                ["HoyolabWebAuth:UserRateLimitMaxAttempts"] = "8",
                ["HoyolabWebAuth:UserRateLimitWindowMinutes"] = "15"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services
            .AddOptionsWithValidateOnStart<HoyolabWebAuthOptions>()
            .BindConfiguration(HoyolabWebAuthOptions.ConfigurationSectionName)
            .ValidateDataAnnotations();

        using var sp = services.BuildServiceProvider();
        var options = sp.GetRequiredService<IOptions<HoyolabWebAuthOptions>>().Value;

        Assert.Equal("https://tcg.example.com", options.PublicBaseUrl);
        Assert.Equal(10, options.SessionTtlMinutes);
        Assert.Equal(3, options.MaxLoginAttemptsPerSession);
        Assert.Equal(8, options.UserRateLimitMaxAttempts);
        Assert.Equal(15, options.UserRateLimitWindowMinutes);
    }
}
