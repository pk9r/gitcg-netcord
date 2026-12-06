using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using VaultSharp;
using VaultSharp.Core;
using VaultSharp.V1.AuthMethods;
using VaultSharp.V1.AuthMethods.AppRole;
using VaultSharp.V1.AuthMethods.Token;

namespace GitcgNetCord.MainApp.Configuration;

/// <summary>
/// Options for configuring the OpenBao / Vault KV v2 secret configuration provider.
/// </summary>
public class OpenBaoConfigurationOptions
{
    public string? Endpoint { get; set; }
    public string? Token { get; set; }
    public string? RoleId { get; set; }
    public string? SecretId { get; set; }
    public string AppRoleMountPoint { get; set; } = "approle";
    public string? Namespace { get; set; }
    public string MountPoint { get; set; } = "secret";
    public string SecretPath { get; set; } = "bot";
    public bool Optional { get; set; } = true;
}

/// <summary>
/// Configuration source that creates an <see cref="OpenBaoConfigurationProvider"/>.
/// </summary>
public class OpenBaoConfigurationSource(OpenBaoConfigurationOptions options) : IConfigurationSource
{
    public IConfigurationProvider Build(IConfigurationBuilder builder)
    {
        return new OpenBaoConfigurationProvider(options);
    }
}

/// <summary>
/// Custom configuration provider that loads secrets from OpenBao KV v2 using VaultSharp.
/// </summary>
public class OpenBaoConfigurationProvider : ConfigurationProvider
{
    internal static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    private readonly OpenBaoConfigurationOptions _options;
    private readonly Func<VaultClientSettings, OpenBaoConfigurationOptions, Task<IDictionary<string, object>?>> _readSecretsAsync;

    public OpenBaoConfigurationProvider(OpenBaoConfigurationOptions options)
        : this(options, ReadSecretsFromVaultAsync)
    {
    }

    internal OpenBaoConfigurationProvider(
        OpenBaoConfigurationOptions options,
        Func<VaultClientSettings, OpenBaoConfigurationOptions, Task<IDictionary<string, object>?>> readSecretsAsync)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(readSecretsAsync);

        _options = options;
        _readSecretsAsync = readSecretsAsync;
    }

    public override void Load()
    {
        var hasEndpoint = !string.IsNullOrWhiteSpace(_options.Endpoint);
        var hasRoleId = !string.IsNullOrWhiteSpace(_options.RoleId);
        var hasSecretId = !string.IsNullOrWhiteSpace(_options.SecretId);
        var hasToken = !string.IsNullOrWhiteSpace(_options.Token);

        if (!hasEndpoint)
        {
            if (_options.Optional)
            {
                return;
            }

            throw new InvalidOperationException(
                "OpenBao is configured as required, but Endpoint is missing."
            );
        }

        if (hasRoleId != hasSecretId)
        {
            var missingKey = hasRoleId
                ? "'OPENBAO_SECRET_ID' (or 'VAULT_SECRET_ID' / 'OpenBao:SecretId')"
                : "'OPENBAO_ROLE_ID' (or 'VAULT_ROLE_ID' / 'OpenBao:RoleId')";

            throw new InvalidOperationException(
                $"OpenBao AppRole configuration is incomplete: {missingKey} is missing."
            );
        }

        if (!hasRoleId && !hasToken)
        {
            if (_options.Optional)
            {
                return;
            }

            throw new InvalidOperationException(
                "OpenBao is configured as required, but authentication credentials (AppRole or Token) are missing."
            );
        }

        var (authMethod, authMode) = CreateAuthMethod(_options);
        var settings = CreateVaultClientSettings(_options, authMethod);

        try
        {
            LoadAsync(settings).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                FormatLoadExceptionMessage(_options, authMode, ex),
                ex
            );
        }
    }

    internal static (IAuthMethodInfo AuthMethod, string AuthMode) CreateAuthMethod(OpenBaoConfigurationOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.RoleId) && !string.IsNullOrWhiteSpace(options.SecretId))
        {
            var appRoleMount = string.IsNullOrWhiteSpace(options.AppRoleMountPoint)
                ? "approle"
                : options.AppRoleMountPoint;

            return (new AppRoleAuthMethodInfo(appRoleMount, options.RoleId, options.SecretId), "AppRole");
        }

        return (new TokenAuthMethodInfo(options.Token), "Token");
    }

    internal static VaultClientSettings CreateVaultClientSettings(
        OpenBaoConfigurationOptions options,
        IAuthMethodInfo authMethod)
    {
        var settings = new VaultClientSettings(options.Endpoint, authMethod)
        {
            VaultServiceTimeout = DefaultTimeout
        };

        if (!string.IsNullOrWhiteSpace(options.Namespace))
        {
            settings.Namespace = options.Namespace;
        }

        return settings;
    }

    internal static string FormatLoadExceptionMessage(
        OpenBaoConfigurationOptions options,
        string authMode,
        Exception ex)
    {
        var hint = BuildRemediationHint(options, authMode, ex);
        return $"Failed to retrieve secrets from OpenBao at '{options.Endpoint}' using {authMode} auth (Mount: '{options.MountPoint}', Path: '{options.SecretPath}', Namespace: '{options.Namespace}'). {hint}{ex.Message}";
    }

    private static string BuildRemediationHint(
        OpenBaoConfigurationOptions options,
        string authMode,
        Exception ex)
    {
        if (ex is TaskCanceledException or OperationCanceledException or TimeoutException)
        {
            return $"Request timed out after {(int)DefaultTimeout.TotalSeconds}s; verify network connectivity and endpoint availability. ";
        }

        if (ex is VaultApiException vaultEx &&
            (vaultEx.HttpStatusCode == HttpStatusCode.Forbidden ||
             (authMode == "AppRole" && vaultEx.HttpStatusCode == HttpStatusCode.BadRequest)))
        {
            var appRoleMount = string.IsNullOrWhiteSpace(options.AppRoleMountPoint)
                ? "approle"
                : options.AppRoleMountPoint;

            return authMode == "AppRole"
                ? $"Verify that AppRole is enabled at mount '{appRoleMount}', OPENBAO_ROLE_ID/OPENBAO_SECRET_ID are valid, and the attached policy grants 'read' on '{options.MountPoint}/data/{options.SecretPath}'. "
                : $"Verify that OPENBAO_TOKEN is valid and not expired (or configure AppRole via OPENBAO_ROLE_ID and OPENBAO_SECRET_ID), and that its policy grants 'read' on '{options.MountPoint}/data/{options.SecretPath}'. ";
        }

        return string.Empty;
    }

    private async Task LoadAsync(VaultClientSettings settings)
    {
        var secretDictionary = await _readSecretsAsync(settings, _options).ConfigureAwait(false);

        if (secretDictionary is not null)
        {
            foreach (var (key, value) in secretDictionary)
            {
                if (ExtractValue(value) is { } extracted)
                {
                    Data[key] = extracted;
                }
            }
        }
    }

    private static async Task<IDictionary<string, object>?> ReadSecretsFromVaultAsync(
        VaultClientSettings settings,
        OpenBaoConfigurationOptions options)
    {
        var client = new VaultClient(settings);

        var secret = await client.V1.Secrets.KeyValue.V2.ReadSecretAsync(
            path: options.SecretPath,
            mountPoint: options.MountPoint
        ).ConfigureAwait(false);

        return secret?.Data?.Data;
    }

    private static string? ExtractValue(object? value)
    {
        if (value is null)
        {
            return null;
        }

        if (value is JsonElement jsonElement)
        {
            return jsonElement.ValueKind switch
            {
                JsonValueKind.String => jsonElement.GetString(),
                JsonValueKind.Null => null,
                _ => jsonElement.GetRawText()
            };
        }

        return value.ToString();
    }
}

/// <summary>
/// Extension methods for registering the OpenBao configuration provider.
/// </summary>
public static class OpenBaoConfigurationExtensions
{
    public static IConfigurationBuilder AddOpenBaoConfiguration(
        this IConfigurationBuilder builder
    )
    {
        ArgumentNullException.ThrowIfNull(builder);

        var tempConfig = builder.Build();
        var options = BuildOptions(tempConfig);

        return builder.Add(new OpenBaoConfigurationSource(options));
    }

    internal static OpenBaoConfigurationOptions BuildOptions(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var endpoint = GetFirstNonWhiteSpace(
            configuration["OPENBAO_ADDR"],
            configuration["VAULT_ADDR"],
            configuration["OpenBao:Endpoint"]);

        var token = GetFirstNonWhiteSpace(
            configuration["OPENBAO_TOKEN"],
            configuration["VAULT_TOKEN"],
            configuration["OpenBao:Token"]);

        var roleId = GetFirstNonWhiteSpace(
            configuration["OPENBAO_ROLE_ID"],
            configuration["VAULT_ROLE_ID"],
            configuration["OpenBao:RoleId"]);

        var secretId = GetFirstNonWhiteSpace(
            configuration["OPENBAO_SECRET_ID"],
            configuration["VAULT_SECRET_ID"],
            configuration["OpenBao:SecretId"]);

        var appRoleMountPoint = GetFirstNonWhiteSpace(
            configuration["OPENBAO_APPROLE_MOUNT"],
            configuration["VAULT_APPROLE_MOUNT"],
            configuration["OpenBao:AppRoleMountPoint"]) ?? "approle";

        var ns = GetFirstNonWhiteSpace(
            configuration["OPENBAO_NAMESPACE"],
            configuration["VAULT_NAMESPACE"],
            configuration["OpenBao:Namespace"]);

        var mountPoint = GetFirstNonWhiteSpace(
            configuration["OPENBAO_MOUNT"],
            configuration["VAULT_MOUNT"],
            configuration["OpenBao:MountPoint"]) ?? "secret";

        var secretPath = GetFirstNonWhiteSpace(
            configuration["OPENBAO_PATH"],
            configuration["VAULT_PATH"],
            configuration["OpenBao:SecretPath"]) ?? "bot";

        var hasEndpoint = !string.IsNullOrWhiteSpace(endpoint);
        var hasAppRole = !string.IsNullOrWhiteSpace(roleId) && !string.IsNullOrWhiteSpace(secretId);
        var hasPartialAppRole = !string.IsNullOrWhiteSpace(roleId) ^ !string.IsNullOrWhiteSpace(secretId);
        var hasToken = !string.IsNullOrWhiteSpace(token);

        var isConfigured = hasEndpoint && (hasAppRole || hasPartialAppRole || hasToken);

        return new OpenBaoConfigurationOptions
        {
            Endpoint = endpoint,
            Token = token,
            RoleId = roleId,
            SecretId = secretId,
            AppRoleMountPoint = appRoleMountPoint,
            Namespace = ns,
            MountPoint = mountPoint,
            SecretPath = secretPath,
            Optional = !isConfigured
        };
    }

    private static string? GetFirstNonWhiteSpace(params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
