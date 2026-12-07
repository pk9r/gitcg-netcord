using System.Net;
using System.Text.Json;
using GitcgNetCord.Core.Configuration;
using GitcgNetCord.MainApp.Configuration;
using Microsoft.Extensions.Configuration;
using VaultSharp;
using VaultSharp.Core;
using VaultSharp.V1.AuthMethods.AppRole;
using VaultSharp.V1.AuthMethods.Token;
using Xunit;

namespace GitcgNetCord.MainApp.Tests.Configuration;

public class OpenBaoConfigurationTests
{
    [Fact]
    public void BuildOptions_WhenOpenBaoAppRoleKeysSet_BindsValuesAndMarksRequired()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OPENBAO_ADDR"] = "https://bao.example.com",
                ["OPENBAO_ROLE_ID"] = "role-123",
                ["OPENBAO_SECRET_ID"] = "secret-456",
                ["OPENBAO_APPROLE_MOUNT"] = "custom-approle",
                ["OPENBAO_NAMESPACE"] = "team-ns",
                ["OPENBAO_MOUNT"] = "kv-dev",
                ["OPENBAO_PATH"] = "discord-bot"
            })
            .Build();

        var options = OpenBaoConfigurationExtensions.BuildOptions(config);

        Assert.Equal("https://bao.example.com", options.Endpoint);
        Assert.Equal("role-123", options.RoleId);
        Assert.Equal("secret-456", options.SecretId);
        Assert.Equal("custom-approle", options.AppRoleMountPoint);
        Assert.Equal("team-ns", options.Namespace);
        Assert.Equal("kv-dev", options.MountPoint);
        Assert.Equal("discord-bot", options.SecretPath);
        Assert.False(options.Optional);
    }

    [Fact]
    public void BuildOptions_AppliesPrecedenceAndDefaults()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OpenBao:Endpoint"] = "https://section.example.com",
                ["VAULT_ADDR"] = "https://vault.example.com",
                ["OPENBAO_ADDR"] = "https://openbao.example.com",
                ["OpenBao:RoleId"] = "section-role",
                ["VAULT_ROLE_ID"] = "vault-role",
                ["OpenBao:SecretId"] = "section-secret"
            })
            .Build();

        var options = OpenBaoConfigurationExtensions.BuildOptions(config);

        Assert.Equal("https://openbao.example.com", options.Endpoint);
        Assert.Equal("vault-role", options.RoleId);
        Assert.Equal("section-secret", options.SecretId);
        Assert.Equal("approle", options.AppRoleMountPoint);
        Assert.Equal("secret", options.MountPoint);
        Assert.Equal("bot", options.SecretPath);
        Assert.False(options.Optional);
    }

    [Fact]
    public void BuildOptions_WhenEndpointOrCredentialsMissing_MarksOptional()
    {
        var noEndpoint = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OPENBAO_ROLE_ID"] = "role-123",
                ["OPENBAO_SECRET_ID"] = "secret-456"
            })
            .Build();

        var noCredentials = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OPENBAO_ADDR"] = "https://bao.example.com"
            })
            .Build();

        Assert.True(OpenBaoConfigurationExtensions.BuildOptions(noEndpoint).Optional);
        Assert.True(OpenBaoConfigurationExtensions.BuildOptions(noCredentials).Optional);
    }

    [Fact]
    public void Load_WhenAppRoleConfigured_UsesAppRoleAndSetsFiveSecondTimeout()
    {
        var options = new OpenBaoConfigurationOptions
        {
            Endpoint = "https://bao.example.com",
            RoleId = "role-123",
            SecretId = "secret-456",
            AppRoleMountPoint = "custom-approle",
            Namespace = "pk9r",
            MountPoint = "mualani-tcg-bot",
            SecretPath = "bot",
            Optional = false
        };

        VaultClientSettings? capturedSettings = null;
        var provider = new OpenBaoConfigurationProvider(
            options,
            (settings, _) =>
            {
                capturedSettings = settings;
                IDictionary<string, object> result = new Dictionary<string, object>
                {
                    ["Discord:Token"] = JsonDocument.Parse("\"bot-token\"").RootElement,
                    ["NullableKey"] = JsonDocument.Parse("null").RootElement
                };
                return Task.FromResult<IDictionary<string, object>?>(result);
            });

        provider.Load();

        Assert.NotNull(capturedSettings);
        var appRoleAuth = Assert.IsType<AppRoleAuthMethodInfo>(capturedSettings.AuthMethodInfo);
        Assert.Equal("custom-approle", appRoleAuth.MountPoint);
        Assert.Equal("role-123", appRoleAuth.RoleId);
        Assert.Equal("secret-456", appRoleAuth.SecretId);
        Assert.Equal("pk9r", capturedSettings.Namespace);
        Assert.Equal(TimeSpan.FromSeconds(5), capturedSettings.VaultServiceTimeout);

        Assert.True(provider.TryGet("Discord:Token", out var discordToken));
        Assert.Equal("bot-token", discordToken);
        Assert.False(provider.TryGet("NullableKey", out _));
    }

    [Fact]
    public void Load_WhenBothAppRoleAndTokenConfigured_PrioritizesAppRole()
    {
        var options = new OpenBaoConfigurationOptions
        {
            Endpoint = "https://bao.example.com",
            RoleId = "role-123",
            SecretId = "secret-456",
            Token = "stale-oidc-token",
            Optional = false
        };

        VaultClientSettings? capturedSettings = null;
        var provider = new OpenBaoConfigurationProvider(
            options,
            (settings, _) =>
            {
                capturedSettings = settings;
                return Task.FromResult<IDictionary<string, object>?>(new Dictionary<string, object>());
            });

        provider.Load();

        Assert.NotNull(capturedSettings);
        var appRoleAuth = Assert.IsType<AppRoleAuthMethodInfo>(capturedSettings.AuthMethodInfo);
        Assert.Equal("approle", appRoleAuth.MountPoint);
        Assert.Equal("role-123", appRoleAuth.RoleId);
        Assert.Equal("secret-456", appRoleAuth.SecretId);
    }

    [Fact]
    public void Load_WhenOnlyTokenConfigured_FallsBackToTokenAuth()
    {
        var options = new OpenBaoConfigurationOptions
        {
            Endpoint = "https://bao.example.com",
            Token = "s.valid-token",
            Optional = false
        };

        VaultClientSettings? capturedSettings = null;
        var provider = new OpenBaoConfigurationProvider(
            options,
            (settings, _) =>
            {
                capturedSettings = settings;
                return Task.FromResult<IDictionary<string, object>?>(new Dictionary<string, object>());
            });

        provider.Load();

        Assert.NotNull(capturedSettings);
        var tokenAuth = Assert.IsType<TokenAuthMethodInfo>(capturedSettings.AuthMethodInfo);
        Assert.Equal("s.valid-token", tokenAuth.VaultToken);
        Assert.Equal(TimeSpan.FromSeconds(5), capturedSettings.VaultServiceTimeout);
    }

    [Theory]
    [InlineData("role-only", null, null, "OPENBAO_SECRET_ID")]
    [InlineData(null, "secret-only", null, "OPENBAO_ROLE_ID")]
    [InlineData("role-only", "   ", "s.fallback-token", "OPENBAO_SECRET_ID")]
    [InlineData("   ", "secret-only", "s.fallback-token", "OPENBAO_ROLE_ID")]
    public void Load_WhenAppRoleIncomplete_ThrowsInvalidOperationExceptionWithoutFallback(
        string? roleId,
        string? secretId,
        string? token,
        string expectedMissingKey)
    {
        var options = new OpenBaoConfigurationOptions
        {
            Endpoint = "https://bao.example.com",
            RoleId = roleId,
            SecretId = secretId,
            Token = token,
            Optional = false
        };

        var invoked = false;
        var provider = new OpenBaoConfigurationProvider(
            options,
            (_, _) =>
            {
                invoked = true;
                return Task.FromResult<IDictionary<string, object>?>(null);
            });

        var ex = Assert.Throws<InvalidOperationException>(() => provider.Load());

        Assert.False(invoked);
        Assert.Contains(expectedMissingKey, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_WhenEndpointOrCredentialsMissingAndOptional_BypassesWithoutInvokingVault()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OPENBAO_ADDR"] = "https://bao.example.com"
            })
            .Build();

        var options = OpenBaoConfigurationExtensions.BuildOptions(config);
        var invoked = false;
        var provider = new OpenBaoConfigurationProvider(
            options,
            (_, _) =>
            {
                invoked = true;
                return Task.FromResult<IDictionary<string, object>?>(null);
            });

        var exception = Record.Exception(() => provider.Load());

        Assert.Null(exception);
        Assert.False(invoked);
    }

    [Fact]
    public void Load_WhenForbiddenWithAppRole_IncludesAppRoleContextWithoutLeakingSecrets()
    {
        var options = new OpenBaoConfigurationOptions
        {
            Endpoint = "https://bao.example.com",
            RoleId = "super-sensitive-role-id",
            SecretId = "super-sensitive-secret-id",
            AppRoleMountPoint = "approle-prod",
            Namespace = "pk9r",
            MountPoint = "mualani-tcg-bot",
            SecretPath = "bot",
            Optional = false
        };

        var provider = new OpenBaoConfigurationProvider(
            options,
            (_, _) => throw new VaultApiException(HttpStatusCode.Forbidden, "{\"errors\":[\"permission denied\"]}"));

        var ex = Assert.Throws<InvalidOperationException>(() => provider.Load());

        Assert.Contains("AppRole", ex.Message, StringComparison.Ordinal);
        Assert.Contains("https://bao.example.com", ex.Message, StringComparison.Ordinal);
        Assert.Contains("approle-prod", ex.Message, StringComparison.Ordinal);
        Assert.Contains("mualani-tcg-bot/data/bot", ex.Message, StringComparison.Ordinal);
        Assert.Contains("pk9r", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("super-sensitive-role-id", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("super-sensitive-secret-id", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_WhenForbiddenWithToken_IncludesTokenRemediationWithoutLeakingToken()
    {
        var options = new OpenBaoConfigurationOptions
        {
            Endpoint = "https://bao.example.com",
            Token = "s.super-secret-token-value",
            Namespace = "pk9r",
            MountPoint = "mualani-tcg-bot",
            SecretPath = "bot",
            Optional = false
        };

        var provider = new OpenBaoConfigurationProvider(
            options,
            (_, _) => throw new VaultApiException(HttpStatusCode.Forbidden, "{\"errors\":[\"permission denied\"]}"));

        var ex = Assert.Throws<InvalidOperationException>(() => provider.Load());

        Assert.Contains("Token", ex.Message, StringComparison.Ordinal);
        Assert.Contains("OPENBAO_TOKEN", ex.Message, StringComparison.Ordinal);
        Assert.Contains("OPENBAO_ROLE_ID", ex.Message, StringComparison.Ordinal);
        Assert.Contains("mualani-tcg-bot/data/bot", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("s.super-secret-token-value", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_WhenRequestTimesOut_ThrowsInvalidOperationExceptionWithTimeoutContext()
    {
        var options = new OpenBaoConfigurationOptions
        {
            Endpoint = "https://bao.example.com",
            RoleId = "role-123",
            SecretId = "secret-456",
            MountPoint = "mualani-tcg-bot",
            SecretPath = "bot",
            Optional = false
        };

        var provider = new OpenBaoConfigurationProvider(
            options,
            (_, _) => throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 5 seconds elapsing."));

        var ex = Assert.Throws<InvalidOperationException>(() => provider.Load());

        Assert.Contains("timed out after 5s", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("https://bao.example.com", ex.Message, StringComparison.Ordinal);
        Assert.Contains("mualani-tcg-bot", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("role-123", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-456", ex.Message, StringComparison.Ordinal);
    }
}
