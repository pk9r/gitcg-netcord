using System.ComponentModel.DataAnnotations;
using System.Net;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MainApp.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace GitcgNetCord.MainApp.Tests.Configuration;

public class ForwardedProxyOptionsTests
{
    [Fact]
    public void Defaults_AreValidAndTrustPrivateNetworksWithSingleHopLimit()
    {
        var options = new ForwardedProxyOptions();

        Assert.True(options.TrustPrivateNetworks);
        Assert.Empty(options.KnownIPNetworks);
        Assert.Empty(options.KnownProxies);
        Assert.Equal(1, options.ForwardLimit);

        var results = new List<ValidationResult>();
        Assert.True(Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true));
    }

    [Fact]
    public void OptionsBinding_BindsAllPropertiesFromConfiguration()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ForwardedHeaders:TrustPrivateNetworks"] = "false",
                ["ForwardedHeaders:KnownIPNetworks:0"] = "172.18.0.0/16",
                ["ForwardedHeaders:KnownIPNetworks:1"] = "fd00:1234::/32",
                ["ForwardedHeaders:KnownProxies:0"] = "10.20.30.40",
                ["ForwardedHeaders:ForwardLimit"] = "2"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddForwardedHeadersConfiguration();

        using var sp = services.BuildServiceProvider();
        var proxyOptions = sp.GetRequiredService<IOptions<ForwardedProxyOptions>>().Value;

        Assert.False(proxyOptions.TrustPrivateNetworks);
        Assert.Equal(["172.18.0.0/16", "fd00:1234::/32"], proxyOptions.KnownIPNetworks);
        Assert.Equal(["10.20.30.40"], proxyOptions.KnownProxies);
        Assert.Equal(2, proxyOptions.ForwardLimit);
    }

    [Theory]
    [InlineData("not-a-cidr")]
    [InlineData("172.18.0.2")]
    [InlineData("172.18.0.0/33")]
    [InlineData("fc00::/129")]
    [InlineData("")]
    [InlineData("   ")]
    public void StartupValidation_RejectsInvalidKnownIpNetwork(string invalidCidr)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ForwardedHeaders:KnownIPNetworks:0"] = invalidCidr
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddForwardedHeadersConfiguration();

        using var sp = services.BuildServiceProvider();
        var ex = Assert.Throws<OptionsValidationException>(
            () => sp.GetRequiredService<IOptions<ForwardedProxyOptions>>().Value
        );
        Assert.Contains("KnownIPNetworks", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not-an-ip")]
    [InlineData("999.999.999.999")]
    [InlineData("172.18.0.0/16")]
    [InlineData("")]
    [InlineData("   ")]
    public void StartupValidation_RejectsInvalidKnownProxy(string invalidIp)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ForwardedHeaders:KnownProxies:0"] = invalidIp
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddForwardedHeadersConfiguration();

        using var sp = services.BuildServiceProvider();
        var ex = Assert.Throws<OptionsValidationException>(
            () => sp.GetRequiredService<IOptions<ForwardedProxyOptions>>().Value
        );
        Assert.Contains("KnownProxies", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void StartupValidation_RejectsForwardLimitLessThanOne(string invalidLimit)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ForwardedHeaders:ForwardLimit"] = invalidLimit
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddForwardedHeadersConfiguration();

        using var sp = services.BuildServiceProvider();
        var ex = Assert.Throws<OptionsValidationException>(
            () => sp.GetRequiredService<IOptions<ForwardedProxyOptions>>().Value
        );
        Assert.Contains("ForwardLimit", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ForwardedHeadersOptions_PreservesLoopbackDefaultsAndAddsPrivateNetworksByDefault()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddForwardedHeadersConfiguration();

        using var sp = services.BuildServiceProvider();
        var options = sp.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        var defaults = new ForwardedHeadersOptions();

        Assert.Equal(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto, options.ForwardedHeaders);
        Assert.Equal(1, options.ForwardLimit);
        foreach (var proxy in defaults.KnownProxies)
        {
            Assert.Contains(proxy, options.KnownProxies);
        }

        foreach (var network in defaults.KnownIPNetworks)
        {
            Assert.Contains(network, options.KnownIPNetworks);
        }

        Assert.Contains(System.Net.IPNetwork.Parse("10.0.0.0/8"), options.KnownIPNetworks);
        Assert.Contains(System.Net.IPNetwork.Parse("172.16.0.0/12"), options.KnownIPNetworks);
        Assert.Contains(System.Net.IPNetwork.Parse("192.168.0.0/16"), options.KnownIPNetworks);
        Assert.Contains(System.Net.IPNetwork.Parse("fc00::/7"), options.KnownIPNetworks);
    }

    [Fact]
    public void ForwardedHeadersOptions_StrictAllowlistModeOmitsPrivateNetworksAndPreservesLoopback()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ForwardedHeaders:TrustPrivateNetworks"] = "false",
                ["ForwardedHeaders:KnownIPNetworks:0"] = "172.18.0.0/16",
                ["ForwardedHeaders:KnownProxies:0"] = "203.0.113.50",
                ["ForwardedHeaders:ForwardLimit"] = "3"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddForwardedHeadersConfiguration();

        using var sp = services.BuildServiceProvider();
        var options = sp.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        var defaults = new ForwardedHeadersOptions();

        Assert.Equal(3, options.ForwardLimit);
        foreach (var proxy in defaults.KnownProxies)
        {
            Assert.Contains(proxy, options.KnownProxies);
        }

        foreach (var network in defaults.KnownIPNetworks)
        {
            Assert.Contains(network, options.KnownIPNetworks);
        }

        Assert.Contains(IPAddress.Parse("203.0.113.50"), options.KnownProxies);
        Assert.Contains(System.Net.IPNetwork.Parse("172.18.0.0/16"), options.KnownIPNetworks);
        Assert.DoesNotContain(System.Net.IPNetwork.Parse("10.0.0.0/8"), options.KnownIPNetworks);
        Assert.DoesNotContain(System.Net.IPNetwork.Parse("172.16.0.0/12"), options.KnownIPNetworks);
        Assert.DoesNotContain(System.Net.IPNetwork.Parse("192.168.0.0/16"), options.KnownIPNetworks);
        Assert.DoesNotContain(System.Net.IPNetwork.Parse("fc00::/7"), options.KnownIPNetworks);
    }

    [Fact]
    public async Task HostStartup_FailsFastWithOptionsValidationExceptionOnInvalidForwardedHeadersConfig()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ForwardedHeaders:KnownIPNetworks:0"] = "not-a-cidr"
        });
        builder.Services.AddForwardedHeadersConfiguration();

        await using var app = builder.Build();
        await Assert.ThrowsAsync<OptionsValidationException>(() => app.StartAsync());
    }
}
