using GitcgEngine.Cards.Handlers;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;

namespace GitcgEngine.Cards.Packs;

/// <summary>
/// Current-version card pack covering the selected tournament decks from Issue #110
/// plus requested extensions (e.g. Furina 1211/1212 + 212111, Scions of the Canopy 321024).
/// Official card balance stats are sourced from HoYoLAB decode_card_code / Wiki;
/// resolution order and ported card rules are derived from piovium/genius-invokation
/// (Copyright (C) Guyutongxue / Piovium Labs, AGPL-3.0-or-later; see THIRD_PARTY_NOTICES.md).
/// </summary>
public static class MvpCurrentPack
{
    public const string Version = "current";

    // Generated / token card IDs matching official HoYo internal IDs (Moondrift Harmony uses piovium ID 211; excluded from registry.Actions count)
    public const int AedonCardId = 116121;
    public const int MoondriftHarmonyCardId = 211;
    public const int UnderseaTreasureCardId = 303230;
    public const int LumiImpressiveStrikeCardId = 116143;
    public const int LumiSuperDuperStrikeCardId = 116144;
    public const int FlamestriderFullThrottleCardId = 113156;
    public const int FlamestriderSoaringAscentCardId = 113154;
    public const int FlamestriderBlazingTrailCardId = 113155;
    public const int LavaBlessingTurnfireCardId = 303071;
    public const int LavaBlessingRemeltingCardId = 303072;
    public const int OverloadedPursuingFireCardId = 303121;
    public const int OverloadedThunderstrikeCardId = 303122;
    public const int Countdown2CardId = 332033;
    public const int Countdown1CardId = 332034;
    public const int SilverCapybaraCardId = 116149;
    public const int FriendlyCompanionCardId = 116146;
    public const int FierceCompanionCardId = 116147;
    public const int SeatsSacredAndSecularCardId = 112113;

    // Team & character statuses
    public const string LeaveItToMeStatus = "leave_it_to_me";
    public const string ChangingShiftsStatus = "changing_shifts";
    public const string LotusFlowerCrispStatus = "lotus_flower_crisp";
    public const string NorthernSmokedChickenStatus = "northern_smoked_chicken";
    public const string FishAndChipsStatus = "fish_and_chips";
    public const string SingYourHeartOutStatus = "sing_your_heart_out";
    public const string LakkaberryPieStatus = "lakkaberry_pie";
    public const string ChonghuaFrostFieldStatus = "chonghua_frost_field";
    public const string GravityRippleStatus = "gravity_ripple";
    public const string GravityInterferenceStatus = "gravity_interference";
    public const string LunarDomainStatus = "lunar_domain";
    public const string PropSurplusStatus = "prop_surplus";
    public const string NightsoulBlessingStatus = "nightsoul_blessing";
    public const string FlamestriderFullThrottleInEffectStatus = "flamestrider_full_throttle_in_effect";
    public const string CrucibleOfDeathAndLifeStatus = "crucible_of_death_and_life";
    public const string AllFireArmamentsStatus = "all_fire_armaments";
    public const string TheWolfWithinStatus = "the_wolf_within";
    public const string TenkoThunderboltsStatus = "tenko_thunderbolts";
    public const string ThunderConvergenceStatus = "thunder_convergence";
    public const string TwilightMeditationStatus = "twilight_meditation";
    public const string SturmUndDrangStatus = "sturm_und_drang";
    public const string NightingalesSongStatus = "nightingales_song";
    public const string SummonDmgIncreaseStatus = "summon_dmg_increase";
    public const string FlyingSwirlStatus = "flying_swirl";
    public const string GoldflameStateStatus = "goldflame_state";
    public const string StoneFacetsAbsorptionStatus = "stone_facets_absorption";
    public const string StoneFacetsCrystallizationStatus = "stone_facets_crystallization";
    public const string GamblersEarringsStatus = "gamblers_earrings";
    public const string ShadowOfTheSandKingStatus = "shadow_of_the_sand_king";
    public const string FlowingRingsStatus = "flowing_rings";
    public const string HeartOfKhvarenaStatus = "heart_of_khvarena";
    public const string GoldenTroupesRewardStatus = "golden_troupes_reward";
    public const string GladiatorsTriumphusStatus = "gladiators_triumphus";
    public const string ConductorsTopHatStatus = "conductors_top_hat";
    public const string ConductorsDiscountStatus = "conductors_discount";
    public const string LyresongDiscountStatus = "lyresong_discount";
    public const string BoarPrincessStatus = "boar_princess";
    public const string LoseMoneyStatus = "lose_money_myself";
    public const string AwesomeBroStatus = "awesome_bro";
    public const string PowerOfResearchStatus = "power_of_research";
    public const string StreamingSongStatus = "streaming_song";
    public const string VarkaSwirlBuffAnemoStatus = "varka_swirl_buff_anemo";
    public const string VarkaSwirlBuffElementStatus = "varka_swirl_buff_element";
    public const string VarkaNorthwindAvatarStatus = "varka_northwind_avatar_in_effect";
    public const string VarkaPendingWindboundStatus = "varka_pending_windbound";
    public const string LavaTurnfireCountStatus = "lava_turnfire_count";
    public const string OverloadPursuingCountStatus = "overload_pursuing_count";
    public const string OverloadThunderBonusStatus = "overload_thunder_bonus";
    public const string SurgeOfLightningStatus = "surge_of_lightning";
    public const string HumanitysNameUnfetteredStatus = "humanitys_name_unfettered";
    public const string FreedomOfSongStatus = "freedom_of_song";
    public const string MasterAdventurerStatus = "master_adventurer";
    public const string LunarCyclesUnendingStatus = "lunar_cycles_unending";
    public const string UniversalRevelryStatus = "universal_revelry";
    public const string RevelryStatus = "revelry";
    public const string CenterOfAttentionStatus = "center_of_attention";
    public const string FurinaTalentStatus = "hear_me_chalice_of_love";
    public const string ElectroSigilStatus = "electro_sigil";
    public const string GoldenFlameFormStatus = "golden_flame_form";

    // Summons
    public const string GrinMalkinHatSummon = "grin_malkin_hat";
    public const string SesshouSakuraSummon = "sesshou_sakura";
    public const string ThundercloudSummon = "thundercloud";
    public const string MoondriftSummon = "moondrift";
    public const string FellDragonSummon = "fell_dragon";
    public const string ToyGuardSummon = "toy_guard";
    public const string RareColoredCapybaraSummon = "rare_colored_capybara";
    public const string LumiStandardPowerSummon = "lumi_standard_power_form";
    public const string LumiSuperPowerSummon = "lumi_super_power_form";
    public const string FierceCompanionSummon = "fierce_companion";
    public const string SilverCapybaraSummon = "silver_capybara";
    public const string WolfSoulSummon = "wolf_soul";
    public const string GravityRippleSummon = "gravity_ripple";
    public const string SalonMembersSummon = "salon_members";
    public const string SingerOfManyWatersSummon = "singer_of_many_waters";

    // Supports
    public const string ChinjuForestSupport = "chinju_forest";
    public const string StormterrorsLairSupport = "stormterrors_lair";
    public const string ChangTheNinthSupport = "chang_the_ninth";
    public const string ZeitlindSupport = "zeitlind";
    public const string TreasureSeekingSeelieSupport = "treasure_seeking_seelie";
    public const string ScionsOfTheCanopySupport = "scions_of_the_canopy";
    public const string LavaBlessingSupport = "lava_blessing";
    public const string LavaTurnfireSupport = "lava_blessing_turnfire";
    public const string LavaRemeltingSupport = "lava_blessing_remelting";
    public const string OverloadBlessingSupport = "overload_blessing";
    public const string OverloadPursuingSupport = "overload_pursuing_fire";
    public const string OverloadThunderSupport = "overload_thunderstrike";

    // Used-this-round keys
    internal const string KeyColumbinaMoonsign = "columbina_moonsign_dmg";
    internal const string KeyColumbinaNaBounce = "columbina_na_bounce";
    internal const string KeyFurinaNaSeats = "furina_na_seats";
    internal const string KeyIllugaPassive = "illuga_passive_cost_red";
    internal const string KeyLinneaPassive = "linnea_passive_summon_inc";
    internal const string KeyStormterrorsLair = "stormterrors_lair_discount";
    internal const string KeyShadowOfSandKing = "shadow_of_sand_king_draw";
    internal const string KeyFlowingRings = "flowing_rings_draw";
    internal const string KeyHeartOfKhvarena = "heart_of_khvarena_draw";
    internal const string KeyGladiatorsTriumphus = "gladiators_triumphus_disc";
    internal const string KeyConductorsTopHat = "conductors_top_hat_trig";
    internal const string KeyZeitlindPrefix = "zeitlind_heal";
    internal const string KeyMavuikaTalent = "mavuika_talent_ns";
    internal const string KeyVarkaTalent = "varka_talent_swirl";
    internal const string KeyLinneaTalent = "linnea_talent_na";
    internal const string KeyLavaTurnfirePrefix = "lava_turnfire_dmg";
    internal const string KeyLavaRemelting = "lava_remelting_shield";
    internal const string KeyStreamingSongDmgPrefix = "streaming_song_dmg";
    internal const string KeyStreamingSongHealPrefix = "streaming_song_heal";

    internal static readonly DiceType[] BasicDiceTypes =
    [
        DiceType.Cryo, DiceType.Hydro, DiceType.Pyro, DiceType.Electro,
        DiceType.Anemo, DiceType.Geo, DiceType.Dendro
    ];

    public static CardDefinitionRegistry CreateRegistry()
    {
        var registry = new CardDefinitionRegistry(Version).LoadEmbeddedMetadata(Version);
        MvpCurrentRoles.Register(registry);
        MvpCurrentActions.Register(registry);
        MvpCurrentPackTriggers.Register(registry);
        RegisterMatchStart(registry);
        RegisterSummonEndPhases(registry);
        RegisterTechniques(registry);
        RegisterSkillCostOverrides(registry);
        RegisterActionFilters(registry);
        RegisterDeckValidators(registry);
        RegisterChoiceResolvers(registry);
        return registry;
    }

    private static void RegisterDeckValidators(CardDefinitionRegistry r)
    {
        r.RegisterDeckValidator(deck =>
        {
            // Max 1 Arcane Legend card per deck
            var legendCount = deck.ActionCardIds.Count(id => r.IsCardType(id, ActionCardType.ArcaneLegend));
            if (legendCount > 1)
            {
                return (false, "ARCANE_LEGEND_DECK_LIMIT", $"Deck may contain at most 1 Arcane Legend card, found {legendCount}.");
            }

            // Elemental Transfiguration requires both corresponding character elements in team
            var elements = deck.RoleCardIds
                .Select(r.GetCharacterElement)
                .Where(e => e.HasValue)
                .Select(e => e!.Value)
                .ToHashSet();

            if (deck.ActionCardIds.Contains(331007) && (!elements.Contains(ElementType.Pyro) || !elements.Contains(ElementType.Geo)))
            {
                return (false, "TRANSFIGURATION_ELEMENT_MISMATCH", "Elemental Transfiguration: Lava Blessing requires both Pyro and Geo characters.");
            }

            if (deck.ActionCardIds.Contains(331012) && (!elements.Contains(ElementType.Pyro) || !elements.Contains(ElementType.Electro)))
            {
                return (false, "TRANSFIGURATION_ELEMENT_MISMATCH", "Elemental Transfiguration: Overload Blessing requires both Pyro and Electro characters.");
            }

            return (true, null, null);
        });
    }

    private static void RegisterSkillCostOverrides(CardDefinitionRegistry r)
    {
        // Azhdaha (2602) skill 3 costs 3 of the currently absorbed element
        r.RegisterSkillCostOverride(2602, 3, ch =>
            ch.AbsorbedElement is ElementType.Cryo or ElementType.Hydro or ElementType.Pyro or ElementType.Electro
                ? DiceCost.Aligned(ch.AbsorbedElement.Value, 3)
                : null);
    }

    private static void RegisterActionFilters(CardDefinitionRegistry r)
    {
        // Sing Your Heart Out (333027): satiatedFilter "allNot" - playable ONLY when NO alive ally is Satiated
        r.RegisterActionCardFilter(333027, (state, playerId, _) =>
        {
            var p = state.GetPlayer(playerId);
            if (p.Characters.Any(c => !c.IsDefeated && c.IsFullThisRound))
            {
                return (false, "CHARACTER_FULL", "Sing Your Heart Out requires no ally character to be Satiated.");
            }
            return (true, null, null);
        });

        // Lumi virtual cards (116143 / 116144): only playable when no Lumi summon is on field
        static (bool, string?, string?) CheckNoLumi(GameState state, PlayerId playerId, IReadOnlyList<int>? _)
        {
            var hasLumi = state.GetPlayer(playerId).Summons.Any(s =>
                s.SummonKey is LumiStandardPowerSummon or LumiSuperPowerSummon);
            return hasLumi
                ? (false, "LUMI_ALREADY_ON_FIELD", "Cannot play this card while a Lumi summon is already on the field.")
                : (true, null, null);
        }

        r.RegisterActionCardFilter(LumiImpressiveStrikeCardId, CheckNoLumi);
        r.RegisterActionCardFilter(LumiSuperDuperStrikeCardId, CheckNoLumi);

        // Changing Shifts (332002) & Leave It to Me! (332006): require at least 1 alive standby ally
        static (bool, string?, string?) CheckHasStandby(GameState state, PlayerId playerId, IReadOnlyList<int>? _)
        {
            var p = state.GetPlayer(playerId);
            var hasStandby = p.Characters.Any(c => !c.IsDefeated && c.SlotIndex != p.ActiveCharacterIndex);
            return hasStandby
                ? (true, null, null)
                : (false, "NO_STANDBY_CHARACTER", "Requires at least one alive standby character.");
        }

        r.RegisterActionCardFilter(332002, CheckHasStandby);
        r.RegisterActionCardFilter(332006, CheckHasStandby);

        // Lyresong (332024): require at least 1 ally with an Artifact equipped
        r.RegisterActionCardFilter(332024, (state, playerId, _) =>
        {
            var hasArtifact = state.GetPlayer(playerId).Characters.Any(c => c.ArtifactCardId.HasValue);
            return hasArtifact
                ? (true, null, null)
                : (false, "NO_ARTIFACT_EQUIPPED", "Lyresong requires an ally character with an Artifact equipped.");
        });

        // Seats Sacred and Secular (112113): requires Furina (1211 or 1212) alive on team
        r.RegisterActionCardFilter(SeatsSacredAndSecularCardId, (state, playerId, _) =>
        {
            var hasFurina = state.GetPlayer(playerId).Characters.Any(c => !c.IsDefeated && c.CardId is 1211 or 1212);
            return hasFurina
                ? (true, null, null)
                : (false, "FURINA_REQUIRED", "Seats Sacred and Secular requires Furina on your team.");
        });

        // A Blessing From 'M' (332054): require at least 1 summon on own field
        r.RegisterActionCardFilter(332054, (state, playerId, _) =>
        {
            var hasSummon = state.GetPlayer(playerId).Summons.Count > 0;
            return hasSummon
                ? (true, null, null)
                : (false, "NO_SUMMON_ON_FIELD", "A Blessing From 'M' requires at least one summon on your field.");
        });

        // Streaming Song (330015): require >= 3 distinct character elements in team (including defeated)
        r.RegisterActionCardFilter(330015, (state, playerId, _) =>
        {
            var p = state.GetPlayer(playerId);
            var distinct = p.Characters
                .Select(c => r.GetCharacterElement(c.CardId))
                .Where(e => e.HasValue && e.Value is not (ElementType.None or ElementType.Physical))
                .Select(e => e!.Value)
                .Distinct()
                .Count();
            return distinct >= 3
                ? (true, null, null)
                : (false, "ELEMENT_DIVERSITY_REQUIRED", "Streaming Song requires at least 3 characters of different Elemental Types.");
        });
    }

    private static void RegisterMatchStart(CardDefinitionRegistry r)
    {
        r.RegisterMatchStartedHandler(ctx =>
        {
            foreach (var pid in new[] { PlayerId.P1, PlayerId.P2 })
            {
                var p = ctx.State.GetPlayer(pid);
                var chars = p.Characters.ToList();
                var changed = false;
                for (var i = 0; i < chars.Count; i++)
                {
                    if (chars[i].CardId == 1315 && chars[i].FightingSpirit is null)
                    {
                        chars[i] = chars[i] with { FightingSpirit = 0 };
                        changed = true;
                    }
                    else if (chars[i].CardId == 2602 && !chars[i].EffectiveStatuses.Any(s => s.StatusKey == StoneFacetsAbsorptionStatus))
                    {
                        ctx.State = RuleInvariants.AddOrRefreshCharacterStatus(
                            ctx.State, pid, i, 2602, StoneFacetsAbsorptionStatus, null,
                            ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                        p = ctx.State.GetPlayer(pid);
                        chars = p.Characters.ToList();
                    }
                }

                if (changed)
                {
                    ctx.State = ctx.State.WithPlayer(ctx.State.GetPlayer(pid) with { Characters = chars });
                }
            }
        });
    }

    private static void RegisterSummonEndPhases(CardDefinitionRegistry r)
    {
        r.RegisterSummonEndPhase(GrinMalkinHatSummon, (ctx, owner, _) =>
            DealSummonDamageToOppActive(ctx, owner, ElementType.Pyro, 1, 1310));

        // Yae Miko Sesshou Sakura deals EffectValue (1, or 2 when re-summoned while on field)
        r.RegisterSummonEndPhase(SesshouSakuraSummon, (ctx, owner, summon) =>
            DealSummonDamageToOppActive(ctx, owner, ElementType.Electro, Math.Clamp(summon.EffectValue ?? 1, 1, 2), 1408));

        r.RegisterSummonEndPhase(ThundercloudSummon, (ctx, owner, _) =>
        {
            var hasLunarDomain = ctx.State.GetPlayer(owner).TeamStatuses.Any(s => s.StatusKey == LunarDomainStatus);
            DealSummonDamageToOppActive(ctx, owner, ElementType.Electro, hasLunarDomain ? 3 : 2, 1217);
        });

        // Moondrift: Usage 2, deals EffectValue (1..3) Geo DMG
        r.RegisterSummonEndPhase(MoondriftSummon, (ctx, owner, summon) =>
        {
            var dmg = Math.Max(1, summon.EffectValue ?? 1);
            DealSummonDamageToOppActive(ctx, owner, ElementType.Geo, dmg, 1217);
        });

        // Fell Dragon: deals EffectValue (1 + min(4, discarded summons)) Piercing DMG
        r.RegisterSummonEndPhase(FellDragonSummon, (ctx, owner, summon) =>
        {
            var dmg = summon.EffectValue ?? (1 + Math.Min(4, ctx.State.GetPlayer(owner).DiscardedSummonsCount));
            DealSummonDamageToOppActive(ctx, owner, ElementType.Physical, Math.Max(1, dmg), 332051, isPiercing: true);
        });

        r.RegisterSummonEndPhase(ToyGuardSummon, (ctx, owner, _) =>
            DealSummonDamageToOppActive(ctx, owner, ElementType.Physical, 1, 332052));

        // Linnea summons
        r.RegisterSummonEndPhase(LumiStandardPowerSummon, (ctx, owner, _) =>
            DealSummonDamageToOppActive(ctx, owner, ElementType.Geo, 1, LumiSuperDuperStrikeCardId));

        r.RegisterSummonEndPhase(LumiSuperPowerSummon, (ctx, owner, _) =>
            DealSummonDamageToOppActive(ctx, owner, ElementType.Geo, 2, LumiImpressiveStrikeCardId));

        r.RegisterSummonEndPhase(FierceCompanionSummon, (ctx, owner, self) =>
        {
            DealSummonDamageToOppActive(ctx, owner, ElementType.Physical, 2, FierceCompanionCardId);
            var others = ctx.State.GetPlayer(owner).Summons.Where(s => s.InstanceId != self.InstanceId).ToArray();
            foreach (var other in others)
            {
                if (ctx.State.Phase == GamePhase.Finished) break;
                ctx.RuleProvider?.ExecuteSummonEndPhase(ctx, owner, other);
            }
        });

        r.RegisterSummonEndPhase(SilverCapybaraSummon, (ctx, owner, _) =>
        {
            var injured = RuleInvariants.FindMostInjuredSlot(ctx.State.GetPlayer(owner));
            if (injured >= 0)
            {
                ctx.State = ctx.Combat.HealCharacter(ctx.State, owner, injured, 1, owner, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, triggers: ctx.Triggers, ruleProvider: ctx.RuleProvider);
            }
        });

        // Furina: Salon Members (112111) -> 1 Hydro DMG; if any alive ally has HP >= 6, deal 1 Piercing to least-injured ally + 1 Hydro DMG
        r.RegisterSummonEndPhase(SalonMembersSummon, (ctx, owner, _) =>
        {
            DealSummonDamageToOppActive(ctx, owner, ElementType.Hydro, 1, 1211);
            var ownerState = ctx.State.GetPlayer(owner);
            if (ctx.State.Phase != GamePhase.Finished && ownerState.Characters.Any(c => !c.IsDefeated && c.Hp >= 6))
            {
                var leastInjured = RuleInvariants.FindLeastInjuredSlot(ownerState);
                if (leastInjured >= 0)
                {
                    ctx.State = ctx.Combat.DealDamage(
                        ctx.State,
                        new DamageRequest(owner, owner, leastInjured, ElementType.Physical, 1, IsPiercing: true, SourceCardId: 1211, IsSummonDamage: true),
                        ctx.Triggers,
                        ctx.CommandSeq,
                        ctx.TimestampUtc,
                        ctx.EmittedEvents,
                        ruleProvider: ctx.RuleProvider
                    );
                }
                if (ctx.State.Phase != GamePhase.Finished)
                {
                    DealSummonDamageToOppActive(ctx, owner, ElementType.Hydro, 1, 1211);
                }
            }
        });

        // Furina: Singer of Many Waters (112112) -> heal all alive allies 1 HP; if any alive ally has HP <= 5, heal most-injured +1 HP
        r.RegisterSummonEndPhase(SingerOfManyWatersSummon, (ctx, owner, _) =>
        {
            var ownerState = ctx.State.GetPlayer(owner);
            for (var slot = 0; slot < ownerState.Characters.Count; slot++)
            {
                if (!ctx.State.GetPlayer(owner).Characters[slot].IsDefeated)
                {
                    ctx.State = ctx.Combat.HealCharacter(ctx.State, owner, slot, 1, owner, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, triggers: ctx.Triggers, ruleProvider: ctx.RuleProvider);
                }
            }

            ownerState = ctx.State.GetPlayer(owner);
            if (ownerState.Characters.Any(c => !c.IsDefeated && c.Hp <= 5))
            {
                var mostInjured = RuleInvariants.FindMostInjuredSlot(ownerState);
                if (mostInjured >= 0)
                {
                    ctx.State = ctx.Combat.HealCharacter(ctx.State, owner, mostInjured, 1, owner, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, triggers: ctx.Triggers, ruleProvider: ctx.RuleProvider);
                }
            }
        });

        // Silver Capybara disposed at 0 usage deals ferocity (EffectValue) Physical DMG (even at 0, matching piovium so bonuses/shatter/log events apply)
        r.RegisterSummonDisposedAtZeroUsage(SilverCapybaraSummon, (ctx, owner, summon) =>
        {
            var ferocity = summon.EffectValue ?? 0;
            DealSummonDamageToOppActive(ctx, owner, ElementType.Physical, ferocity, SilverCapybaraCardId);
        });
    }

    private static void RegisterTechniques(CardDefinitionRegistry r)
    {
        // 313001 - Xenochromatic Hunter's Ray -> cost 2 Void, 2 Physical DMG (not a Skill!)
        r.RegisterTechniqueHandler(313001, DiceCost.Any(2), (ctx, _) =>
            ctx.DealDamageToOpponentActive(ElementType.Physical, 2, sourceCardId: 313001));

        // 113156 - Flamestrider: Full Throttle -> cost 2 Void, requires Nightsoul, consume 1 Nightsoul, prepare 2 Omni Dice at next Action Phase; draw 4 at 0 usage
        r.RegisterTechniqueFilter(FlamestriderFullThrottleCardId, (state, playerId, slot) =>
        {
            var hasNs = state.GetPlayer(playerId).Characters[slot].EffectiveStatuses.Any(s => s.StatusKey == NightsoulBlessingStatus);
            return hasNs
                ? (true, null, null)
                : (false, "NIGHTSOUL_REQUIRED", "Full Throttle requires Nightsoul's Blessing.");
        });
        r.RegisterTechniqueHandler(FlamestriderFullThrottleCardId, DiceCost.Any(2), (ctx, slot) =>
        {
            ConsumeNightsoulPoint(ctx, ctx.Player, slot);
            ctx.PrepareSkill(slot, 0, 1, "flamestrider_full_throttle");
        });
        r.RegisterPreparedSkillHandler("flamestrider_full_throttle", (ctx, _) =>
            ctx.AddTeamStatus(FlamestriderFullThrottleInEffectStatus, new CounterState(CounterKind.Usage, 1), maxValue: 1, addValue: false));
        r.RegisterTechniqueDepletedHandler(FlamestriderFullThrottleCardId, (ctx, _) =>
            ctx.DrawCards(4));

        // 113154 - Flamestrider: Soaring Ascent -> cost 1 Void, requires Nightsoul, consume 1 Nightsoul, 4 Pyro DMG
        r.RegisterTechniqueFilter(FlamestriderSoaringAscentCardId, (state, playerId, slot) =>
        {
            var hasNs = state.GetPlayer(playerId).Characters[slot].EffectiveStatuses.Any(s => s.StatusKey == NightsoulBlessingStatus);
            return hasNs
                ? (true, null, null)
                : (false, "NIGHTSOUL_REQUIRED", "Soaring Ascent requires Nightsoul's Blessing.");
        });
        r.RegisterTechniqueHandler(FlamestriderSoaringAscentCardId, DiceCost.Any(1), (ctx, slot) =>
        {
            ConsumeNightsoulPoint(ctx, ctx.Player, slot);
            ctx.DealDamageToOpponentActive(ElementType.Pyro, 4, sourceCardId: FlamestriderSoaringAscentCardId);
        });

        // 113155 - Flamestrider: Blazing Trail -> cost 0, switch to next character, convert 2 dice to Omni (Fast only if !opp.declaredEnd)
        r.RegisterTechniqueHandler(FlamestriderBlazingTrailCardId, DiceCost.Zero, (ctx, _) =>
        {
            var p = ctx.State.GetPlayer(ctx.Player);
            var nextSlot = RuleInvariants.FindNextAliveStandbySlot(p, p.ActiveCharacterIndex);
            ctx.ForceSwitch(ctx.Player, nextSlot);
            ConvertDiceToOmni(ctx, ctx.Player, 2);
            ctx.ForceFastAction = !ctx.State.GetPlayer(ctx.Player.Opponent()).HasDeclaredRoundEnd;
        });
    }

    private static void RegisterChoiceResolvers(CardDefinitionRegistry r)
    {
        // Mavuika Flamestrider choice: 1 = Full Throttle, 2 = Soaring Ascent, 3 = Blazing Trail
        r.RegisterChoiceResolver("mavuika_flamestrider", (ctx, _, selectedOptionIds) =>
        {
            var picked = selectedOptionIds.Count > 0 ? selectedOptionIds[0] : 1;
            var (cardId, originKey) = picked switch
            {
                2 => (FlamestriderSoaringAscentCardId, "flamestrider_ascent"),
                3 => (FlamestriderBlazingTrailCardId, "flamestrider_trail"),
                _ => (FlamestriderFullThrottleCardId, "flamestrider_throttle")
            };
            ctx.AddGeneratedCardToHand(cardId, originKey);
            ctx.Emit(seq => new EffectTriggeredEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, ctx.Player, 1315, "choice", $"flamestrider:{picked}", ctx.TimestampUtc));
        });

        // Lost Legacies in the Sand: 1 = Disperse the Calamity, 2 = Sanctify the Defiled
        r.RegisterChoiceResolver("lost_legacies_choice", (ctx, _, selectedOptionIds) =>
        {
            var picked = selectedOptionIds.Count > 0 ? selectedOptionIds[0] : 2;
            if (picked == 1)
            {
                var opp = ctx.Player.Opponent();
                var oppState = ctx.State.GetPlayer(opp);
                var highest = FindHighestCostHandCard(oppState, ctx.RuleProvider);
                if (highest is not null)
                {
                    var oppHand = oppState.Hand.ToList();
                    var oppDeck = oppState.Deck.ToList();
                    oppHand.RemoveAll(c => c.InstanceId == highest.InstanceId);
                    oppDeck.Add(highest);
                    ctx.State = ctx.State.WithPlayer(oppState with { Hand = oppHand, Deck = oppDeck });
                    ctx.Emit(seq => new CardDiscardedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, opp, highest.InstanceId, highest.CardId, "to_deck_bottom", ctx.TimestampUtc));
                }
            }
            else
            {
                var p = ctx.State.GetPlayer(ctx.Player);
                var handCount = p.Hand.Count;
                var deck = p.Deck.ToList();
                deck.AddRange(p.Hand);
                ctx.State = ctx.State.WithPlayer(p with { Hand = [], Deck = deck });
                ctx.DrawCards(handCount + 1);
            }
        });

        // Lava Blessing choice: 1 = Turnfire, 2 = Remelting
        r.RegisterChoiceResolver("lava_blessing_choice", (ctx, _, selectedOptionIds) =>
        {
            var picked = selectedOptionIds.Count > 0 ? selectedOptionIds[0] : 1;
            if (picked == 2)
                ctx.AddGeneratedCardToHand(LavaBlessingRemeltingCardId, "lava_remelting");
            else
                ctx.AddGeneratedCardToHand(LavaBlessingTurnfireCardId, "lava_turnfire");
        });

        // Overload Blessing choice: 1 = Pursuing Fire, 2 = Thunderstrike
        r.RegisterChoiceResolver("overload_blessing_choice", (ctx, _, selectedOptionIds) =>
        {
            var picked = selectedOptionIds.Count > 0 ? selectedOptionIds[0] : 1;
            if (picked == 2)
                ctx.AddGeneratedCardToHand(OverloadedThunderstrikeCardId, "overload_thunderstrike");
            else
                ctx.AddGeneratedCardToHand(OverloadedPursuingFireCardId, "overload_pursuing");
        });

        // Varka Windbound Execution choice: schedule 1 = Four Winds' Ascension (6 Anemo) or 2 = Azure Devour (2x infused) for start of NEXT round's Action Phase
        r.RegisterChoiceResolver("varka_windbound_choice", (ctx, _, selectedOptionIds) =>
        {
            var picked = selectedOptionIds.Count > 0 ? selectedOptionIds[0] : 1;
            var p = ctx.State.GetPlayer(ctx.Player);
            var tList = p.TeamStatuses.ToList();
            tList.RemoveAll(s => s.StatusKey == VarkaPendingWindboundStatus);
            tList.Add(new StatusInstance(ctx.State.NextInstanceId, 1517, VarkaPendingWindboundStatus, new CounterState(CounterKind.Usage, 1), picked));
            ctx.State = ctx.State with { NextInstanceId = ctx.State.NextInstanceId + 1 };
            ctx.State = ctx.State.WithPlayer(p with { TeamStatuses = tList });
        });

        // A Blessing From 'M': discard selected summon instance -> dice (+heal if usage >= 3)
        r.RegisterChoiceResolver("blessing_from_m_summon", (ctx, _, selectedOptionIds) =>
        {
            if (selectedOptionIds.Count == 0) return;
            var summonId = selectedOptionIds[0];
            var p = ctx.State.GetPlayer(ctx.Player);
            var summon = p.Summons.FirstOrDefault(s => s.InstanceId == summonId);
            if (summon is null) return;
            var usages = summon.Counter?.Value ?? 0;
            ctx.State = RuleInvariants.RemoveSummonByInstanceId(ctx.State, ctx.Player, summon.InstanceId, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, ctx.Triggers);
            var diceToGen = Math.Min(2, Math.Max(0, usages));
            if (diceToGen > 0)
            {
                var types = PickDistinctBasicDice(diceToGen, ctx.Rng);
                ctx.GenerateDice(types);
            }
            if (usages >= 3)
            {
                var injured = RuleInvariants.FindMostInjuredSlot(ctx.State.GetPlayer(ctx.Player));
                if (injured >= 0) ctx.Heal(injured, 2);
            }
        });
    }

    internal static void DealSummonDamageToOppActive(
        RuleExecutionContext ctx,
        PlayerId owner,
        ElementType element,
        int baseAmount,
        int sourceCardId,
        bool isPiercing = false
    )
    {
        var opp = owner.Opponent();
        var oppSlot = ctx.State.GetPlayer(opp).ActiveCharacterIndex;
        if (oppSlot < 0) return;
        ctx.State = ctx.Combat.DealDamage(
            ctx.State,
            new DamageRequest(owner, opp, oppSlot, element, baseAmount, isPiercing, sourceCardId, IsSummonDamage: true),
            ctx.Triggers,
            ctx.CommandSeq,
            ctx.TimestampUtc,
            ctx.EmittedEvents,
            ruleProvider: ctx.RuleProvider
        );
    }

    internal static bool ConsumeNightsoulPoint(RuleExecutionContext ctx, PlayerId playerId, int slotIndex)
    {
        var p = ctx.State.GetPlayer(playerId);
        if (slotIndex < 0 || slotIndex >= p.Characters.Count) return false;
        var ch = p.Characters[slotIndex];

        // Crucible of Death and Life prevents consuming Nightsoul points (Usage 2)
        if (ch.EffectiveStatuses.Any(s => s.StatusKey == CrucibleOfDeathAndLifeStatus))
        {
            ctx.State = RuleInvariants.DecrementOrRemoveCharacterStatus(
                ctx.State, playerId, slotIndex, CrucibleOfDeathAndLifeStatus, 1,
                ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, out _);
            return false;
        }

        ctx.State = RuleInvariants.DecrementOrRemoveCharacterStatus(
            ctx.State, playerId, slotIndex, NightsoulBlessingStatus, 1,
            ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, out var consumed);
        if (consumed)
        {
            GainFightingSpirit(ctx, playerId, 1);
            // Check if Mavuika exited Nightsoul's Blessing -> remove All-Fire Armaments
            var updated = ctx.State.GetPlayer(playerId).Characters[slotIndex];
            if (!updated.EffectiveStatuses.Any(s => s.StatusKey == NightsoulBlessingStatus))
            {
                ctx.State = RuleInvariants.RemoveTeamStatus(ctx.State, playerId, AllFireArmamentsStatus, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
            }
        }
        return consumed;
    }

    internal static void GainFightingSpirit(RuleExecutionContext ctx, PlayerId playerId, int amount)
    {
        var p = ctx.State.GetPlayer(playerId);
        var chars = p.Characters.ToList();
        var mIdx = chars.FindIndex(c => c.CardId == 1315 && !c.IsDefeated);
        if (mIdx < 0) return;
        var current = chars[mIdx].FightingSpirit ?? 0;
        var next = Math.Min(6, current + amount);
        if (next == current) return;
        chars[mIdx] = chars[mIdx] with { FightingSpirit = next };
        ctx.State = ctx.State.WithPlayer(p with { Characters = chars });
        ctx.Emit(seq => new EnergyChangedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, playerId, mIdx, 1315, current, next, "fighting_spirit", ctx.TimestampUtc));
    }

    internal static void GainFightingSpirit(TriggerContext ctx, PlayerId playerId, int amount)
    {
        var p = ctx.State.GetPlayer(playerId);
        var chars = p.Characters.ToList();
        var mIdx = chars.FindIndex(c => c.CardId == 1315 && !c.IsDefeated);
        if (mIdx < 0) return;
        var current = chars[mIdx].FightingSpirit ?? 0;
        var next = Math.Min(6, current + amount);
        if (next == current) return;
        chars[mIdx] = chars[mIdx] with { FightingSpirit = next };
        ctx.State = ctx.State.WithPlayer(p with { Characters = chars });
        ctx.Emit(seq => new EnergyChangedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, playerId, mIdx, 1315, current, next, "fighting_spirit", ctx.TimestampUtc));
    }

    internal static void ConvertDiceToOmni(RuleExecutionContext ctx, PlayerId playerId, int count)
    {
        var p = ctx.State.GetPlayer(playerId);
        var dice = p.Dice.ToList();
        var converted = 0;
        for (var i = 0; i < dice.Count && converted < count; i++)
        {
            if (dice[i].Type != DiceType.Omni)
            {
                dice[i] = dice[i] with { Type = DiceType.Omni };
                converted++;
            }
        }
        if (converted > 0)
        {
            ctx.State = ctx.State.WithPlayer(p with { Dice = RuleInvariants.SortDice(p, dice, ctx.RuleProvider) });
        }
    }

    internal static void ConvertDiceToOmni(TriggerContext ctx, PlayerId playerId, int count)
    {
        var p = ctx.State.GetPlayer(playerId);
        var dice = p.Dice.ToList();
        var converted = 0;
        for (var i = 0; i < dice.Count && converted < count; i++)
        {
            if (dice[i].Type != DiceType.Omni)
            {
                dice[i] = dice[i] with { Type = DiceType.Omni };
                converted++;
            }
        }
        if (converted > 0)
        {
            ctx.State = ctx.State.WithPlayer(p with { Dice = RuleInvariants.SortDice(p, dice, ctx.RuleProvider) });
        }
    }

    internal static void ApplyCostReductionToRandomHandCard(
        GameState state,
        PlayerId playerId,
        int stacks,
        GitcgEngine.Rng.IMatchRng? rng,
        out GameState updatedState,
        IMatchRuleProvider? ruleProvider = null
    )
    {
        updatedState = state;
        var p = state.GetPlayer(playerId);
        if (p.Hand.Count == 0 || stacks <= 0) return;

        // Match piovium myHandsNotFree: filter to cards whose current dice cost > 0 when ruleProvider is known
        var candidateIndices = new List<int>(p.Hand.Count);
        for (var i = 0; i < p.Hand.Count; i++)
        {
            var card = p.Hand[i];
            if (ruleProvider is not null && card.CardId.TryGetValue(out var cid))
            {
                var raw = ruleProvider.GetActionCard(cid)?.Cost.TotalDice ?? 0;
                if (raw - card.CostReduction <= 0) continue;
            }
            candidateIndices.Add(i);
        }

        if (candidateIndices.Count == 0) return;
        var pick = rng?.ChooseIndex("cost_reduction_card", candidateIndices.Count) ?? 0;
        var idx = candidateIndices[pick];
        var hand = p.Hand.ToList();
        hand[idx] = hand[idx] with { CostReduction = hand[idx].CostReduction + stacks };
        updatedState = state.WithPlayer(p with { Hand = hand });
    }

    internal static void ApplyElectricShockToRandomHandCard(
        GameState state,
        PlayerId targetPlayerId,
        int count,
        GitcgEngine.Rng.IMatchRng? rng,
        out GameState updatedState
    )
    {
        updatedState = state;
        var p = state.GetPlayer(targetPlayerId);
        if (p.Hand.Count == 0 || count <= 0) return;
        var hand = p.Hand.ToList();
        var pool = Enumerable.Range(0, hand.Count).ToList();
        rng?.Shuffle(pool);
        var take = Math.Min(count, pool.Count);
        for (var i = 0; i < take; i++)
        {
            var idx = pool[i];
            hand[idx] = hand[idx] with { ElectricShockStacks = hand[idx].ElectricShockStacks + 1 };
        }
        updatedState = state.WithPlayer(p with { Hand = hand });
    }

    internal static ElementType? ResolveVarkaInfusion(PlayerState player, IMatchRuleProvider? ruleProvider)
    {
        if (ruleProvider is null) return null;
        ElementType[] priority = [ElementType.Pyro, ElementType.Hydro, ElementType.Electro, ElementType.Cryo];
        foreach (var elem in priority)
        {
            if (player.Characters.Any(c => !c.IsDefeated && ruleProvider.GetCharacterElement(c.CardId) == elem))
            {
                return elem;
            }
        }
        return null;
    }

    internal static CardInstance? FindHighestCostHandCard(PlayerState player, IMatchRuleProvider? ruleProvider, bool useCurrentCost = false)
    {
        CardInstance? best = null;
        var bestCost = -1;
        foreach (var card in player.Hand)
        {
            if (!card.CardId.TryGetValue(out var cid)) continue;
            var spec = ruleProvider?.GetActionCard(cid);
            var cost = spec?.Cost.TotalDice ?? 0;
            if (useCurrentCost)
            {
                cost = Math.Max(0, cost - card.CostReduction);
            }
            if (cost > bestCost)
            {
                bestCost = cost;
                best = card;
            }
        }
        return best;
    }

    internal static DiceType[] PickDistinctBasicDice(int count, GitcgEngine.Rng.IMatchRng? rng)
    {
        var pool = BasicDiceTypes.ToList();
        if (rng is not null)
        {
            rng.Shuffle(pool);
        }
        return pool.Take(Math.Min(count, pool.Count)).ToArray();
    }

    internal static bool IsCardNotInInitialDeck(PlayerState player, int cardId, CardInstance? instance)
    {
        if (instance?.IsGenerated == true) return true;
        return cardId > 0 && player.EffectiveInitialDeckActionCardIds.Count > 0 &&
               !player.EffectiveInitialDeckActionCardIds.Contains(cardId);
    }

    internal static bool TryConsumeTeamStatus(TriggerContext ctx, PlayerId playerId, string statusKey)
    {
        var player = ctx.State.GetPlayer(playerId);
        var statuses = player.TeamStatuses.ToList();
        var idx = statuses.FindIndex(s => string.Equals(s.StatusKey, statusKey, StringComparison.Ordinal));
        if (idx < 0) return false;

        var removed = statuses[idx];
        statuses.RemoveAt(idx);
        ctx.State = ctx.State.WithPlayer(player with { TeamStatuses = statuses });
        ctx.Emit(seq => new StatusChangedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, playerId, "removed", removed, null, ctx.TimestampUtc));
        return true;
    }

    internal static bool TryConsumeCharacterStatus(TriggerContext ctx, PlayerId playerId, int slotIndex, string statusKey)
    {
        var player = ctx.State.GetPlayer(playerId);
        if (slotIndex < 0 || slotIndex >= player.Characters.Count) return false;
        var characters = player.Characters.ToList();
        var ch = characters[slotIndex];
        var statuses = ch.EffectiveStatuses.ToList();
        var idx = statuses.FindIndex(s => string.Equals(s.StatusKey, statusKey, StringComparison.Ordinal));
        if (idx < 0) return false;

        var removed = statuses[idx];
        statuses.RemoveAt(idx);
        characters[slotIndex] = ch with { Statuses = statuses };
        ctx.State = ctx.State.WithPlayer(player with { Characters = characters });
        ctx.Emit(seq => new StatusChangedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, playerId, "removed", removed, slotIndex, ctx.TimestampUtc));
        return true;
    }

    internal static bool TryDecrementTeamStatus(TriggerContext ctx, PlayerId playerId, string statusKey, int amount = 1)
    {
        ctx.State = RuleInvariants.DecrementOrRemoveTeamStatus(
            ctx.State, playerId, statusKey, amount, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, out var consumed);
        return consumed;
    }

    internal static bool TryDecrementCharacterStatus(TriggerContext ctx, PlayerId playerId, int slotIndex, string statusKey, int amount = 1)
    {
        ctx.State = RuleInvariants.DecrementOrRemoveCharacterStatus(
            ctx.State, playerId, slotIndex, statusKey, amount, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, out var consumed);
        return consumed;
    }

    internal static bool TryDecrementSupportUsage(TriggerContext ctx, PlayerId playerId, string supportKey, int amount = 1)
    {
        var p = ctx.State.GetPlayer(playerId);
        var supports = p.Supports.ToList();
        var idx = supports.FindIndex(s => string.Equals(s.SupportKey, supportKey, StringComparison.Ordinal));
        if (idx < 0) return false;

        var existing = supports[idx];
        var nextCounter = RuleInvariants.DecrementCounter(existing.Counter, CounterKind.Usage, amount);
        if (nextCounter is null && existing.Counter?.Kind == CounterKind.Usage)
        {
            ctx.State = RuleInvariants.RemoveSupportByInstanceId(ctx.State, playerId, existing.InstanceId, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, ctx.Triggers);
        }
        else
        {
            var updated = existing with { Counter = nextCounter };
            supports[idx] = updated;
            ctx.State = ctx.State.WithPlayer(p with { Supports = supports });
            ctx.Emit(seq => new SupportChangedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, playerId, "updated", updated, ctx.TimestampUtc));
        }
        return true;
    }
}
