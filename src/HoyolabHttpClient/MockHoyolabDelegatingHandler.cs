using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HoyolabHttpClient.Configuration;
using Microsoft.Extensions.Options;

namespace HoyolabHttpClient;

/// <summary>
/// Intercepts non-production HoYoLAB requests carrying mock token cookies while forwarding real requests untouched.
/// </summary>
public sealed class MockHoyolabDelegatingHandler : DelegatingHandler
{
    private readonly HoyolabMockOptions _options;
    private readonly bool _isProduction;

    public MockHoyolabDelegatingHandler(
        IOptions<HoyolabMockOptions> options,
        bool isProduction = true
    )
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        _isProduction = isProduction;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(request);

        if (_isProduction || !_options.Enabled)
        {
            return base.SendAsync(request, cancellationToken);
        }

        var path = request.RequestUri?.AbsolutePath.TrimStart('/') ?? string.Empty;
        var hasMockCookie = HasMockCookie(request);

        if (hasMockCookie || (_options.MockDictionaryEndpoints && IsDictionaryPath(path)))
        {
            var json = CreateMockJson(path);
            if (json is not null)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    RequestMessage = request,
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                });
            }
        }

        return base.SendAsync(request, cancellationToken);
    }

    private bool HasMockCookie(HttpRequestMessage request)
    {
        if (string.IsNullOrWhiteSpace(_options.MockTokenPrefix))
        {
            return false;
        }

        if (!request.Headers.TryGetValues("Cookie", out var cookieHeaders))
        {
            return false;
        }

        foreach (var header in cookieHeaders)
        {
            foreach (var segment in header.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var eqIndex = segment.IndexOf('=');
                if (eqIndex <= 0)
                {
                    continue;
                }

                var key = segment[..eqIndex].Trim();
                var value = segment[(eqIndex + 1)..].Trim();

                if ((key.Equals("ltoken_v2", StringComparison.OrdinalIgnoreCase)
                     || key.Equals("ltoken", StringComparison.OrdinalIgnoreCase))
                    && value.StartsWith(_options.MockTokenPrefix, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsDictionaryPath(string path)
        => path.StartsWith("event/cardsquare/", StringComparison.OrdinalIgnoreCase);

    private string? CreateMockJson(string path)
    {
        if (path.Equals("event/game_record/card/wapi/getGameRecordCard", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                retcode = 0,
                message = "OK",
                data = new
                {
                    list = new[]
                    {
                        new
                        {
                            game_id = 2,
                            game_name = "Genshin Impact",
                            game_role_id = _options.MockGameRoleId,
                            nickname = _options.MockNickname,
                            level = 60,
                            region = _options.MockRegion,
                            region_name = "Asia Server",
                            has_role = true,
                            is_public = true,
                            background_color = "#1f2937",
                            background_image = string.Empty,
                            background_image_v2 = string.Empty,
                            logo = string.Empty,
                            url = string.Empty,
                            data = Array.Empty<object>(),
                            data_switches = Array.Empty<object>(),
                            h5_data_switches = Array.Empty<object>()
                        }
                    }
                }
            });
        }

        if (path.Equals("event/game_record/genshin/api/gcg/basicInfo", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                retcode = 0,
                message = "OK",
                data = new
                {
                    level = 10,
                    nickname = _options.MockNickname,
                    avatar_card_num_gained = 30,
                    avatar_card_num_total = 90,
                    action_card_num_gained = 120,
                    action_card_num_total = 240,
                    covers = Array.Empty<object>(),
                    replays = CreateMockReplays(),
                    is_hide_covers = false,
                    is_hide_replays = false
                }
            });
        }

        if (path.Equals("event/game_record/genshin/api/gcg/cardList", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                retcode = 0,
                message = "OK",
                data = new
                {
                    is_last = true,
                    next_offset = 0,
                    stats = new
                    {
                        level = 10,
                        nickname = _options.MockNickname,
                        avatar_card_num_gained = 30,
                        avatar_card_num_total = 90,
                        action_card_num_gained = 120,
                        action_card_num_total = 240
                    },
                    card_list = CreateMockCardList()
                }
            });
        }

        if (path.Equals("event/game_record/genshin/api/gcg/deckList", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                retcode = 0,
                message = "OK",
                data = new
                {
                    role_id = _options.MockGameRoleId,
                    level = 60,
                    nickname = _options.MockNickname,
                    deck_list = new[]
                    {
                        new
                        {
                            name = "Mock Vaporize Deck",
                            share_code = "MOCKSHARE0001",
                            avatar_cards = new[]
                            {
                                new { id = 1101, name = "Ganyu" },
                                new { id = 1201, name = "Barbara" },
                                new { id = 1303, name = "Klee" }
                            }
                        }
                    }
                }
            });
        }

        if (path.Equals("event/game_record/genshin/api/gcg/matchList", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                retcode = 0,
                message = "OK",
                data = new
                {
                    recent_matches = CreateMockReplays(),
                    favourite_matches = Array.Empty<object>()
                }
            });
        }

        if (path.Equals("event/cardsquare/roles", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                retcode = 0,
                message = "OK",
                data = new
                {
                    roles = new[]
                    {
                        new
                        {
                            basic = new
                            {
                                item_id = 1101,
                                name = "Ganyu",
                                icon = string.Empty,
                                icon_small = string.Empty,
                                is_hidden = false,
                                cost_type = 1,
                                rank_id = 1101
                            },
                            element = 1,
                            hp = 10,
                            skill_cost = 3
                        }
                    }
                }
            });
        }

        if (path.Equals("event/cardsquare/actions", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                retcode = 0,
                message = "OK",
                data = new
                {
                    actions = new[]
                    {
                        new
                        {
                            basic = new
                            {
                                item_id = 311101,
                                name = "Skyward Harp",
                                icon = string.Empty,
                                icon_small = string.Empty,
                                is_hidden = false,
                                cost_type = 1,
                                rank_id = 311101
                            },
                            card_tag = new[] { "Weapon", "Bow" },
                            skill_element = "GCG_COST_DICE_SAME",
                            skill_value = 3,
                            energy_cost = 0,
                            card_type = 3,
                            skill_element2 = string.Empty,
                            skill_value2 = 0
                        }
                    }
                }
            });
        }

        if (path.Equals("event/cardsquare/encode_card_code", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                retcode = 0,
                message = "OK",
                data = new { code = "MOCKSHARE0001" }
            });
        }

        if (path.Equals("event/cardsquare/decode_card_code", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                retcode = 0,
                message = "OK",
                data = new
                {
                    role_cards = Array.Empty<object>(),
                    action_cards = Array.Empty<object>()
                }
            });
        }

        if (path.Equals("event/cardsquare/role/skill", StringComparison.OrdinalIgnoreCase)
            || path.Equals("event/cardsquare/action/skill", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                retcode = 0,
                message = "OK",
                data = new { }
            });
        }

        return null;
    }

    private object[] CreateMockReplays()
    {
        var now = DateTimeOffset.UtcNow;
        return
        [
            new
            {
                game_id = "mock-game-001",
                self = new
                {
                    name = _options.MockNickname,
                    linups = new[] { string.Empty, string.Empty, string.Empty },
                    is_overflow = false
                },
                opposite = new
                {
                    name = "MockOpponent",
                    linups = new[] { string.Empty, string.Empty, string.Empty },
                    is_overflow = false
                },
                match_type = "Matching Mode",
                match_time = new
                {
                    year = now.Year,
                    month = now.Month,
                    day = now.Day,
                    hour = now.Hour,
                    minute = now.Minute,
                    second = now.Second
                },
                is_win = true
            }
        ];
    }

    private static IReadOnlyList<object> CreateMockCardList()
        =>
        [
            new
            {
                id = 1101,
                name = "Ganyu",
                image = string.Empty,
                desc = "Mock character card",
                card_type = "CardTypeCharacter",
                num = 1,
                tags = new[] { "Cryo", "Bow" },
                proficiency = 12,
                use_count = 42,
                hp = 10,
                card_skills = Array.Empty<object>(),
                action_cost = Array.Empty<object>(),
                card_sources = Array.Empty<string>(),
                rank_id = 1101,
                deck_recommend = string.Empty,
                card_wiki = string.Empty,
                icon = string.Empty,
                large_icon = string.Empty,
                category = string.Empty
            },
            new
            {
                id = 311101,
                name = "Skyward Harp",
                image = string.Empty,
                desc = "Mock action card",
                card_type = "CardTypeModify",
                num = 2,
                tags = new[] { "Weapon", "Bow" },
                proficiency = 0,
                use_count = 35,
                hp = 0,
                card_skills = Array.Empty<object>(),
                action_cost = Array.Empty<object>(),
                card_sources = Array.Empty<string>(),
                rank_id = 311101,
                deck_recommend = string.Empty,
                card_wiki = string.Empty,
                icon = string.Empty,
                large_icon = string.Empty,
                category = string.Empty
            }
        ];
}
