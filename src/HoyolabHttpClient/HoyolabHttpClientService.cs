using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Responses;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HoyolabHttpClient.Responses.WebLoginByPassword;
using Data = HoyolabHttpClient.Responses.GcgBasicInfo.Data;

namespace HoyolabHttpClient;

public class HoyolabHttpClientService
{
    private const string LoginKeyCert =
        """
        -----BEGIN PUBLIC KEY-----
        MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEA4PMS2JVMwBsOIrYWRluY
        wEiFZL7Aphtm9z5Eu/anzJ09nB00uhW+ScrDWFECPwpQto/GlOJYCUwVM/raQpAj
        /xvcjK5tNVzzK94mhk+j9RiQ+aWHaTXmOgurhxSp3YbwlRDvOgcq5yPiTz0+kSeK
        ZJcGeJ95bvJ+hJ/UMP0Zx2qB5PElZmiKvfiNqVUk8A8oxLJdBB5eCpqWV6CUqDKQ
        KSQP4sM0mZvQ1Sr4UcACVcYgYnCbTZMWhJTWkrNXqI8TMomekgny3y+d6NX/cFa6
        6jozFIF4HCX5aW8bp8C8vq2tFvFbleQ/Q3CU56EWWKMrOcpmFtRmC18s9biZBVR/
        8QIDAQAB
        -----END PUBLIC KEY-----
        """;

    private const string PassportBaseAddress = "https://sg-public-api.hoyolab.com/";
    private const string WebLoginByPasswordUri = "account/ma-passport/api/webLoginByPassword";
    private const string GetActionTicketInfoUri = "account/ma-verifier/api/getActionTicketInfo";
    private const string CreateEmailCaptchaByActionTicketUri = "account/ma-verifier/api/createEmailCaptchaByActionTicket";
    private const string VerifyActionTicketPartlyUri = "account/ma-verifier/api/verifyActionTicketPartly";
    private const string VerifyActionTypeComponent = "verify_for_component";

    private const string GetGameRecordCardUri = "event/game_record/card/wapi/getGameRecordCard";

    private const string DeckListUri = "event/game_record/genshin/api/gcg/deckList";
    private const string GcgBasicInfoUri = "event/game_record/genshin/api/gcg/basicInfo";
    private const string GcgMatchListUri = "event/game_record/genshin/api/gcg/matchList";
    private const string GcgCardListUri = "event/game_record/genshin/api/gcg/cardList";

    private const string RoleSkillUri = "event/cardsquare/role/skill";
    private const string ActionSkillUri = "event/cardsquare/action/skill";

    private const string CardRolesUri = "event/cardsquare/roles";
    private const string CardActionsUri = "event/cardsquare/actions";

    private const string EncodeCardCodeUri = "event/cardsquare/encode_card_code";
    private const string DecodeCardCodeUri = "event/cardsquare/decode_card_code";

    private readonly HoyolabAuthorize? _defaultAuthorize;
    private readonly HttpClient _httpClient;
    private readonly IHttpClientFactory _httpClientFactory;

    public HoyolabHttpClientService(
        IOptions<HoyolabHttpClientOptions> options,
        HttpClient httpClient,
        IHttpClientFactory httpClientFactory
    )
    {
        _httpClient = httpClient;
        _httpClientFactory = httpClientFactory;
        _defaultAuthorize = options.Value.DefaultAuthorize;

        _httpClient.BaseAddress = new Uri(
            //uriString: "https://sg-public-api.hoyolab.com" // out of date
            uriString: "https://sg-act-public-api.hoyolab.com"
        );

        if (_defaultAuthorize == null)
            return;

        ConfigAuthorizeClient(
            client: _httpClient,
            authorize: _defaultAuthorize
        );
    }

    //public async Task<IEnumerable<IGrouping<int, Role>>>
    //    GetRolesGroupByElement(string lang)
    //{
    //    var roles = await GetRolesAsync(lang);
    //    var rolesGroupByElement = roles
    //        .GroupBy(role => role.Element);
    //    return rolesGroupByElement;
    //}

    public async Task<Result>
        WebLoginByPasswordAsync(string account, string password, CancellationToken cancellationToken = default)
    {
        var attempt = await WebLoginByPasswordAttemptAsync(
            new WebLoginByPasswordRequest(account, password),
            cancellationToken
        );

        if (attempt.Status != WebLoginAttemptStatus.Succeeded || attempt.Authorize is null || attempt.Data is null)
        {
            throw new InvalidOperationException(
                $"Hoyolab login failed with status '{attempt.Status}' (Retcode: {attempt.Retcode}, Message: {attempt.Message})."
            );
        }

        return new Result(attempt.Authorize, attempt.Data);
    }

    public async Task<WebLoginAttemptResult> WebLoginByPasswordAttemptAsync(
        WebLoginByPasswordRequest request,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(request);

        var payload = new
        {
            account = LoginEncrypt(request.Account),
            password = LoginEncrypt(request.Password),
            token_type = 6
        };

        var extraHeaders = BuildWebLoginHeaders(request);

        using var passportResult = await SendPassportPostAsync<Response>(
            WebLoginByPasswordUri,
            payload,
            request.DeviceId,
            extraHeaders,
            cancellationToken
        );

        return MapWebLoginAttemptResult(passportResult);
    }

    private static Dictionary<string, string> BuildWebLoginHeaders(WebLoginByPasswordRequest request)
    {
        var extraHeaders = new Dictionary<string, string>();
        if (request.RiskVerifySolution is not null)
        {
            extraHeaders["x-rpc-verify"] = request.RiskVerifySolution.ToHeaderValue();
        }
        else if (request.AigisSolution is not null)
        {
            extraHeaders["x-rpc-aigis"] = request.AigisSolution.ToHeaderValue();
        }

        return extraHeaders;
    }

    private static WebLoginAttemptResult MapWebLoginAttemptResult(PassportPostResult<Response> passportResult)
    {
        var aigisChallenge = AigisChallengeResult.TryParse(passportResult.AigisHeader);
        var verifyChallenge = RiskVerifyChallenge.TryParse(passportResult.VerifyHeader);
        var parsed = passportResult.Parsed;

        if (!passportResult.IsSuccessStatusCode || parsed is null)
        {
            return MapHttpOrParseFailure(passportResult, aigisChallenge, verifyChallenge);
        }

        if (parsed.Retcode == 0 && parsed.Data is not null)
        {
            return MapSuccessfulWebLogin(passportResult, parsed);
        }

        return MapNonSuccessWebLogin(passportResult, parsed, aigisChallenge, verifyChallenge);
    }

    private static WebLoginAttemptResult MapNonSuccessWebLogin(
        PassportPostResult<Response> passportResult,
        Response parsed,
        AigisChallengeResult? aigisChallenge,
        RiskVerifyChallenge? verifyChallenge
    )
    {
        if (IsVerificationChallenge(parsed.Retcode, verifyChallenge))
        {
            return CreateWebLoginAttemptResult(
                passportResult,
                WebLoginAttemptStatus.VerificationRequired,
                parsed.Retcode,
                parsed.Message,
                verifyChallenge: verifyChallenge,
                rawResponseBody: passportResult.RawBody
            );
        }

        if (aigisChallenge is not null)
        {
            return CreateWebLoginAttemptResult(
                passportResult,
                WebLoginAttemptStatus.CaptchaRequired,
                parsed.Retcode,
                parsed.Message,
                challenge: aigisChallenge,
                rawResponseBody: passportResult.RawBody
            );
        }

        return CreateWebLoginAttemptResult(
            passportResult,
            WebLoginAttemptStatus.Failed,
            parsed.Retcode,
            parsed.Message,
            rawResponseBody: passportResult.RawBody
        );
    }

    private static bool IsVerificationChallenge(int retcode, RiskVerifyChallenge? verifyChallenge) =>
        verifyChallenge is not null || retcode == -3239 || retcode == -3205;

    private static WebLoginAttemptResult MapHttpOrParseFailure(
        PassportPostResult<Response> passportResult,
        AigisChallengeResult? aigisChallenge,
        RiskVerifyChallenge? verifyChallenge
    )
    {
        var status = aigisChallenge is not null
            ? WebLoginAttemptStatus.CaptchaRequired
            : verifyChallenge is not null
                ? WebLoginAttemptStatus.VerificationRequired
                : WebLoginAttemptStatus.Failed;

        var parsed = passportResult.Parsed;
        return CreateWebLoginAttemptResult(
            passportResult,
            status,
            parsed?.Retcode,
            parsed?.Message ?? passportResult.ReasonPhrase,
            challenge: aigisChallenge,
            verifyChallenge: verifyChallenge,
            rawResponseBody: passportResult.RawBody
        );
    }

    private static WebLoginAttemptResult MapSuccessfulWebLogin(
        PassportPostResult<Response> passportResult,
        Response parsed
    )
    {
        var cookies = ExtractResponseCookies(passportResult.Response);
        var authorize = TryExtractAuthorizeCookies(cookies);
        if (authorize is null)
        {
            return CreateWebLoginAttemptResult(
                passportResult,
                WebLoginAttemptStatus.Failed,
                parsed.Retcode,
                "Login succeeded (retcode 0), but ltuid_v2/ltoken_v2 cookies were missing from Set-Cookie.",
                data: parsed.Data,
                cookies: cookies
            );
        }

        return CreateWebLoginAttemptResult(
            passportResult,
            WebLoginAttemptStatus.Succeeded,
            parsed.Retcode,
            parsed.Message,
            authorize: authorize,
            data: parsed.Data,
            cookies: cookies
        );
    }

    private static WebLoginAttemptResult CreateWebLoginAttemptResult(
        PassportPostResult<Response> passportResult,
        WebLoginAttemptStatus status,
        int? retcode,
        string? message,
        HoyolabAuthorize? authorize = null,
        HoyolabHttpClient.Responses.WebLoginByPassword.Data? data = null,
        AigisChallengeResult? challenge = null,
        RiskVerifyChallenge? verifyChallenge = null,
        string? rawResponseBody = null,
        IReadOnlyDictionary<string, string>? cookies = null
    )
    {
        return new WebLoginAttemptResult(
            Status: status,
            HttpStatusCode: passportResult.HttpStatusCode,
            Retcode: retcode,
            Message: message,
            Authorize: authorize,
            Data: data,
            Challenge: challenge,
            VerifyChallenge: verifyChallenge,
            DiagnosticHeaders: passportResult.DiagnosticHeaders,
            RawResponseBody: rawResponseBody,
            Cookies: cookies
        );
    }

    public Task<VerifierActionResult> GetActionTicketInfoAsync(
        string actionTicket,
        string? deviceId = null,
        CancellationToken cancellationToken = default
    )
    {
        return ExecuteVerifierPostAsync(
            GetActionTicketInfoUri,
            new { action_type = VerifyActionTypeComponent, action_ticket = actionTicket },
            deviceId,
            aigisSolution: null,
            cancellationToken
        );
    }

    public Task<VerifierActionResult> CreateEmailCaptchaByActionTicketAsync(
        string actionTicket,
        string? deviceId = null,
        AigisSolution? aigisSolution = null,
        CancellationToken cancellationToken = default
    )
    {
        return ExecuteVerifierPostAsync(
            CreateEmailCaptchaByActionTicketUri,
            new { action_type = VerifyActionTypeComponent, action_ticket = actionTicket },
            deviceId,
            aigisSolution,
            cancellationToken
        );
    }

    public Task<VerifierActionResult> VerifyEmailOtpByActionTicketAsync(
        string actionTicket,
        string emailCaptcha,
        string? deviceId = null,
        CancellationToken cancellationToken = default
    )
    {
        return ExecuteVerifierPostAsync(
            VerifyActionTicketPartlyUri,
            new
            {
                action_type = VerifyActionTypeComponent,
                action_ticket = actionTicket,
                verify_method = 2,
                email_captcha = emailCaptcha.Trim()
            },
            deviceId,
            aigisSolution: null,
            cancellationToken
        );
    }


    public async Task<Data>
        GetGcgBasicInfoAsync(
            string server, // Region, e.g. "os_asia", "os_europe", "os_america"
            string roleId, // Genshin Impact UID 
            HoyolabAuthorize? authorize = null
        )
    {
        return await GetGcgEndpointAsync<Responses.GcgBasicInfo.Response, Data>(
            GcgBasicInfoUri, server, roleId, authorize
        );
    }

    public async Task<Responses.GcgMatchList.Data>
        GetGcgMatchListAsync(
            string server, // Region, e.g. "os_asia", "os_europe", "os_america"
            string roleId, // Genshin Impact UID
            HoyolabAuthorize? authorize = null,
            System.Threading.CancellationToken cancellationToken = default
        )
    {
        return await GetGcgEndpointAsync<Responses.GcgMatchList.Response, Responses.GcgMatchList.Data>(
            GcgMatchListUri, server, roleId, authorize, cancellationToken
        );
    }

    private async Task<TData> GetGcgEndpointAsync<TResponse, TData>(
        string baseUri,
        string server,
        string roleId,
        HoyolabAuthorize? authorize,
        System.Threading.CancellationToken cancellationToken = default
    ) where TResponse : HoyolabResponseBase<TData>
    {
        var httpClient = _httpClient;
        if (authorize != null)
        {
            httpClient = CreateHttpClient();
            ConfigAuthorizeClient(httpClient, authorize);
        }

        var uri = baseUri;
        uri = QueryHelpers.AddQueryString(uri, "server", server);
        uri = QueryHelpers.AddQueryString(uri, "role_id", roleId);

        using var response = await httpClient.GetAsync(uri, cancellationToken);

        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<TResponse>(cancellationToken: cancellationToken);

        ThrowIfNotSuccess(result);

        return result.Data!;
    }

    public async Task<Responses.GcgCardList.Data>
        GetGcgCardListAsync(
            string server, // Region, e.g. "os_asia", "os_europe", "os_america"
            string roleId, // Genshin Impact UID
            bool needAvatar = true,
            bool needAction = true,
            bool needStats = true,
            int offset = 0,
            int limit = 5000,
            HoyolabAuthorize? authorize = null
        )
    {
        var httpClient = _httpClient;
        if (authorize != null)
        {
            httpClient = CreateHttpClient();
            ConfigAuthorizeClient(httpClient, authorize);
        }

        var uri = GcgCardListUri;
        uri = QueryHelpers.AddQueryString(uri, "server", server);
        uri = QueryHelpers.AddQueryString(uri, "role_id", roleId);
        uri = QueryHelpers.AddQueryString(uri, "need_avatar",
            needAvatar.ToString().ToLowerInvariant());
        uri = QueryHelpers.AddQueryString(uri, "need_action",
            needAction.ToString().ToLowerInvariant());
        uri = QueryHelpers.AddQueryString(uri, "need_stats",
            needStats.ToString().ToLowerInvariant());
        uri = QueryHelpers.AddQueryString(uri, "offset", offset.ToString());
        uri = QueryHelpers.AddQueryString(uri, "limit", limit.ToString());

        using var response = await httpClient.GetAsync(uri);

        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<Responses.GcgCardList.Response>();

        ThrowIfNotSuccess(result);

        return result.Data!;
    }

    public async Task<Responses.DeckList.Data>
        GetDeckListAsync(
            HoyolabAuthorize authorize,
            string roleId, // Genshin Impact UID 
            string server // Region, e.g. "os_asia", "os_europe", "os_america"
        )
    {
        var uri = DeckListUri;
        uri = QueryHelpers.AddQueryString(uri, "role_id", roleId);
        uri = QueryHelpers.AddQueryString(uri, "server", server);

        var httpClient = CreateHttpClient();

        ConfigAuthorizeClient(httpClient, authorize);

        using var response = await httpClient.GetAsync(uri);

        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<Responses.DeckList.Response>();

        ThrowIfNotSuccess(result);

        return result.Data!;
    }

    public async Task<Responses.GameRecordCard.Data>
        GetGameRecordCardAsync(HoyolabAuthorize authorize, CancellationToken cancellationToken = default)
    {
        var uri = GetGameRecordCardUri;
        uri = QueryHelpers.AddQueryString(uri, "uid", authorize.HoyolabUserId);

        var httpClient = CreateHttpClient();

        httpClient.DefaultRequestHeaders.Add(
            name: "Cookie",
            value: GetCookieAuthorize(authorize)
        );

        using var response = await httpClient.GetAsync(uri, cancellationToken);

        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<Responses.GameRecordCard.Response>(cancellationToken: cancellationToken);

        ThrowIfNotSuccess(result);

        return result.Data!;
    }

    public async Task<Responses.Skills.Data>
        GetRoleSkillAsync(int id, string lang = "en-us")
    {
        var uri = RoleSkillUri;
        AddQueryStringToUri(ref uri, "id", id.ToString());
        AddLangQueryToUri(ref uri, lang);

        using var response = await _httpClient.GetAsync(uri);

        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<Responses.Skills.Response>();

        ThrowIfNotSuccess(result);

        return result.Data!;
    }

    public async Task<Responses.ActionSkill.Data>
        GetActionSkillAsync(int id, string lang = "en-us")
    {
        var uri = ActionSkillUri;
        AddQueryStringToUri(ref uri, "id", id.ToString());
        AddQueryStringToUri(ref uri, "lang", lang);

        using var response = await _httpClient.GetAsync(uri);

        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<Responses.ActionSkill.Response>();

        ThrowIfNotSuccess(result);

        return result.Data!;
    }

    public async Task<Responses.CardRoles.Data>
        GetCardRolesAsync(string lang = "en-us")
    {
        var uri = CardRolesUri;
        AddLangQueryToUri(ref uri, lang);

        using var response = await _httpClient.GetAsync(uri);

        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<Responses.CardRoles.Response>();

        ThrowIfNotSuccess(result);

        return result.Data!;
    }

    public async Task<Responses.CardActions.Data>
        GetCardActionsAsync(
            IEnumerable<int> roleIds,
            string lang = "en-us"
        )
    {
        var uri = CardActionsUri;
        AddLangQueryToUri(ref uri, lang);

        var value = new { role_ids = roleIds };

        using var response = await _httpClient
            .PostAsJsonAsync(requestUri: uri, value: value);

        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<Responses.CardActions.Response>();

        ThrowIfNotSuccess(result);

        return result.Data!;
    }

    public async Task<Responses.EncodeCardCode.Data>
        EncodeCardCodeAsync(
            IEnumerable<int> roleCards,
            IEnumerable<int> actionCards,
            string lang = "en-us"
        )
    {
        var uri = EncodeCardCodeUri;
        AddLangQueryToUri(ref uri, lang);

        var value = new
        {
            role_cards = roleCards, //
            action_cards = actionCards //
        };

        using var response = await _httpClient
            .PostAsJsonAsync(uri, value);

        response.EnsureSuccessStatusCode();

        var result = await response.Content
            .ReadFromJsonAsync<
                Responses.EncodeCardCode.Response
            >();

        ThrowIfNotSuccess(result);

        return result.Data!;
    }

    public async Task<Responses.DecodeCardCode.Result>
        DecodeCardCodeAsync(
            string code,
            string lang = "en-us"
        )
    {
        var resultBuilder = new ValidateOptionsResultBuilder();

        var uri = DecodeCardCodeUri;
        AddLangQueryToUri(ref uri, lang);

        var value = new { code };

        using var response = await _httpClient
            .PostAsJsonAsync(requestUri: uri, value: value);

        if (!response.IsSuccessStatusCode)
        {
            resultBuilder.AddError(
                error: $"Failed to decode card code: {response.ReasonPhrase}"
            );

            return new Responses.DecodeCardCode.Result(
                Validate: resultBuilder.Build()
            );
        }

        var result = (await response.Content
            .ReadFromJsonAsync<Responses.DecodeCardCode.Response>())!;

        // ThrowIfNotSuccess(result);
        if (result.Retcode != 0)
        {
            resultBuilder.AddError(
                error: $"Hoyolab API return non-zero Retcode: {result.Retcode}. Message: {result.Message}."
            );

            return new Responses.DecodeCardCode.Result(
                Validate: resultBuilder.Build()
            );
        }

        return new Responses.DecodeCardCode.Result(
            Validate: resultBuilder.Build(),
            Data: result.Data!
        );
    }

    private static void AddQueryStringToUri(
        ref string uri,
        string name,
        string value
    )
    {
        uri = QueryHelpers.AddQueryString(
            uri: uri,
            name: name,
            value: value
        );
    }

    private static void AddLangQueryToUri(
        ref string uri, string lang
    )
    {
        AddQueryStringToUri(ref uri, "lang", lang);
    }

    private static void ThrowIfNotSuccess(
        [NotNull] HoyolabResponseBase? response
    )
    {
        ArgumentNullException.ThrowIfNull(response);

        if (response.Retcode == 0)
            return;

        var message =
            $"""
             Hoyolab API return non-zero Retcode: {response.Retcode}.
             Message: {response.Message}.
             """;

        throw new Exception(message);
    }

    private static string LoginEncrypt(string source)
    {
        var rsa = RSA.Create();
        rsa.ImportFromPem(LoginKeyCert);

        var data = Encoding.UTF8.GetBytes(source);
        var encryptedData = rsa.Encrypt(
            data: data,
            padding: RSAEncryptionPadding.Pkcs1
        );

        return Convert.ToBase64String(encryptedData);
    }

    private static string GetCookieAuthorize(HoyolabAuthorize authorize)
    {
        return $"ltuid_v2={authorize.HoyolabUserId}; ltoken_v2={authorize.Token}";
    }

    private static void ConfigAuthorizeClient(
        HttpClient client,
        HoyolabAuthorize authorize
    )
    {
        var cookieBuilder = new StringBuilder();
        cookieBuilder.Append(GetCookieAuthorize(authorize));

        client.DefaultRequestHeaders.Add(
            name: "Cookie",
            value: cookieBuilder.ToString()
        );
        client.DefaultRequestHeaders.Add(
            name: "x-rpc-language",
            value: "en-us"
        );
    }

    private HttpClient CreateHttpClient()
    {
        var httpClient = _httpClientFactory
            .CreateClient("HoyolabHttpClient");
        httpClient.BaseAddress = _httpClient.BaseAddress;

        return httpClient;
    }

    private async Task<VerifierActionResult> ExecuteVerifierPostAsync(
        string requestUri,
        object payload,
        string? deviceId,
        AigisSolution? aigisSolution,
        CancellationToken cancellationToken
    )
    {
        var extraHeaders = aigisSolution is null
            ? null
            : new Dictionary<string, string> { ["x-rpc-aigis"] = aigisSolution.ToHeaderValue() };

        using var passportResult = await SendPassportPostAsync<HoyolabResponseBase>(
            requestUri,
            payload,
            deviceId,
            extraHeaders,
            cancellationToken
        );

        var aigisChallenge = AigisChallengeResult.TryParse(passportResult.AigisHeader);
        var parsed = passportResult.Parsed;

        var status = !passportResult.IsSuccessStatusCode || parsed is null
            ? (aigisChallenge is not null ? WebLoginAttemptStatus.CaptchaRequired : WebLoginAttemptStatus.Failed)
            : parsed.Retcode == 0
                ? WebLoginAttemptStatus.Succeeded
                : aigisChallenge is not null
                    ? WebLoginAttemptStatus.CaptchaRequired
                    : WebLoginAttemptStatus.Failed;

        return new VerifierActionResult(
            Status: status,
            HttpStatusCode: passportResult.HttpStatusCode,
            Retcode: parsed?.Retcode,
            Message: parsed?.Message ?? passportResult.ReasonPhrase,
            Challenge: aigisChallenge,
            DiagnosticHeaders: passportResult.DiagnosticHeaders,
            RawResponseBody: status == WebLoginAttemptStatus.Succeeded ? null : passportResult.RawBody,
            MaskedEmail: TryExtractMaskedEmail(passportResult.RawBody)
        );
    }

    private static string? TryExtractMaskedEmail(string? rawBody)
    {
        if (string.IsNullOrWhiteSpace(rawBody))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
                return null;

            if (data.TryGetProperty("account_info", out var accountInfo)
                && accountInfo.ValueKind == JsonValueKind.Object
                && accountInfo.TryGetProperty("email", out var accountEmail)
                && accountEmail.ValueKind == JsonValueKind.String)
            {
                var value = accountEmail.GetString();
                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }

            if (data.TryGetProperty("email", out var directEmail) && directEmail.ValueKind == JsonValueKind.String)
            {
                var value = directEmail.GetString();
                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }
        }
        catch (JsonException)
        {
            // Ignore malformed JSON while extracting optional masked email hint.
        }

        return null;
    }

    private async Task<PassportPostResult<TResponse>> SendPassportPostAsync<TResponse>(
        string requestUri,
        object payload,
        string? deviceId,
        IReadOnlyDictionary<string, string>? extraHeaders,
        CancellationToken cancellationToken
    ) where TResponse : class
    {
        var httpClient = CreatePassportHttpClient();
        var effectiveDeviceId = string.IsNullOrWhiteSpace(deviceId)
            ? Guid.NewGuid().ToString()
            : deviceId.Trim();

        httpClient.DefaultRequestHeaders.Add("x-rpc-app_id", "c9oqaq3s3gu8");
        httpClient.DefaultRequestHeaders.Add("x-rpc-device_id", effectiveDeviceId);
        httpClient.DefaultRequestHeaders.Add("Referer", "https://account.hoyolab.com/");

        if (extraHeaders is not null)
        {
            foreach (var (key, value) in extraHeaders)
            {
                httpClient.DefaultRequestHeaders.Add(key, value);
            }
        }

        var response = await httpClient.PostAsJsonAsync(
            requestUri: requestUri,
            value: payload,
            cancellationToken: cancellationToken
        );

        var rawBody = await response.Content.ReadAsStringAsync(cancellationToken);
        var diagnosticHeaders = ExtractDiagnosticHeaders(response);
        var aigisHeader = response.Headers.TryGetValues("X-Rpc-Aigis", out var aigisValues)
            ? aigisValues.FirstOrDefault()
            : null;
        var verifyHeader = response.Headers.TryGetValues("X-Rpc-Verify", out var verifyValues)
            ? verifyValues.FirstOrDefault()
            : null;

        TResponse? parsed = null;
        if (!string.IsNullOrWhiteSpace(rawBody))
        {
            try
            {
                parsed = JsonSerializer.Deserialize<TResponse>(rawBody);
            }
            catch (JsonException)
            {
                // Non-JSON error body is preserved in RawBody for diagnostics.
            }
        }

        return new PassportPostResult<TResponse>(
            response,
            (int)response.StatusCode,
            response.IsSuccessStatusCode,
            response.ReasonPhrase,
            parsed,
            rawBody,
            aigisHeader,
            verifyHeader,
            diagnosticHeaders
        );
    }

    private sealed record PassportPostResult<TResponse>(
        HttpResponseMessage Response,
        int HttpStatusCode,
        bool IsSuccessStatusCode,
        string? ReasonPhrase,
        TResponse? Parsed,
        string? RawBody,
        string? AigisHeader,
        string? VerifyHeader,
        IReadOnlyDictionary<string, string> DiagnosticHeaders
    ) : IDisposable
    {
        public void Dispose() => Response.Dispose();
    }

    private HttpClient CreatePassportHttpClient()
    {
        var httpClient = _httpClientFactory
            .CreateClient("HoyolabHttpClient");
        httpClient.BaseAddress = new Uri(PassportBaseAddress);

        return httpClient;
    }

    private static IReadOnlyDictionary<string, string> ExtractResponseCookies(HttpResponseMessage response)
    {
        var cookies = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!response.Headers.TryGetValues("Set-Cookie", out var cookieHeaders))
            return cookies;

        foreach (var header in cookieHeaders)
        {
            var valuePart = header.Split(';', 2)[0];
            var eqIndex = valuePart.IndexOf('=');
            if (eqIndex <= 0)
                continue;

            var name = valuePart[..eqIndex].Trim();
            var value = valuePart[(eqIndex + 1)..];
            if (!string.IsNullOrEmpty(name))
            {
                cookies[name] = value;
            }
        }

        return cookies;
    }

    private static HoyolabAuthorize? TryExtractAuthorizeCookies(IReadOnlyDictionary<string, string> cookies)
    {
        cookies.TryGetValue("ltuid_v2", out var uid);
        cookies.TryGetValue("ltoken_v2", out var token);

        return string.IsNullOrWhiteSpace(uid) || string.IsNullOrWhiteSpace(token)
            ? null
            : new HoyolabAuthorize(uid, token);
    }

    private static IReadOnlyDictionary<string, string> ExtractDiagnosticHeaders(HttpResponseMessage response)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var header in response.Headers)
        {
            if (header.Key.StartsWith("X-Rpc-", StringComparison.OrdinalIgnoreCase)
                || header.Key.Equals("X-Trace-Id", StringComparison.OrdinalIgnoreCase))
            {
                result[header.Key] = string.Join(", ", header.Value);
            }
        }

        return result;
    }
}