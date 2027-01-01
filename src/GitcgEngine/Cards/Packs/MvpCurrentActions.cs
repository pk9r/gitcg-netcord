using GitcgEngine.Cards.Handlers;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;

namespace GitcgEngine.Cards.Packs;

/// <summary>
/// Action handlers for the current card pack plus generated/virtual token cards.
/// Rules derived from HoYoLAB live data and piovium/genius-invokation (AGPL-3.0-or-later).
/// faithfully matching official HoYoLAB Wiki wording.
/// </summary>
internal static class MvpCurrentActions
{
    public static void Register(CardDefinitionRegistry r)
    {
        RegisterTalents(r);
        RegisterArtifactsAndTechniques(r);
        RegisterSupports(r);
        RegisterArcaneLegends(r);
        RegisterTransfigurationAndResonance(r);
        RegisterEvents(r);
        RegisterFood(r);
        RegisterVirtualCards(r);
    }

    private static void RegisterTalents(CardDefinitionRegistry r)
    {
        // 213151 - "Humanity's Name" Unfettered (Mavuika Talent, 1 Pyro, Fast)
        r.RegisterActionHandler(MvpCurrentPack.Version, 213151, new DelegateActionCardRuleHandler(ctx =>
        {
            EquipTalent(ctx, 1315, 213151, MvpCurrentPack.HumanitysNameUnfetteredStatus);
            ctx.PromptChoice($"mavuika_talent_pick_{ctx.CommandSeq}", ChoiceKind.CardFromOptions, 1, 1, [1, 2, 3], "mavuika_flamestrider");
        }));

        // 214022 - Surge of Lightning (Razor Talent, 2 Electro, Combat Action)
        r.RegisterActionHandler(MvpCurrentPack.Version, 214022, new DelegateActionCardRuleHandler(ctx =>
        {
            var slot = EquipTalent(ctx, 1402, 214022, MvpCurrentPack.SurgeOfLightningStatus);
            if (slot >= 0)
            {
                var ch = ctx.State.GetPlayer(ctx.Player).Characters[slot];
                if (!ch.EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.TheWolfWithinStatus))
                {
                    ctx.AddCharacterStatus(slot, MvpCurrentPack.TheWolfWithinStatus, new CounterState(CounterKind.DurationRounds, 1));
                }
            }
        }));

        // 215171 - "For None May Take From Us Our Freedom of Song" (Varka Talent, 3 Anemo, Combat Action)
        r.RegisterActionHandler(MvpCurrentPack.Version, 215171, new DelegateActionCardRuleHandler(ctx =>
        {
            var slot = EquipTalent(ctx, 1517, 215171, MvpCurrentPack.FreedomOfSongStatus);
            if (slot >= 0)
            {
                // Immediately use Windbound Execution once
                var spec = r.GetSkill(1517, 1);
                spec?.Resolve?.Invoke(ctx);
            }
        }));

        // 212111 - "Hear Me — Let Us Raise the Chalice of Love!" (Furina Talent, 3 Hydro, Combat Action)
        // Ported from piovium/genius-invokation characters/hydro/furina.gts (AGPL-3.0-or-later)
        r.RegisterActionHandler(MvpCurrentPack.Version, 212111, new DelegateActionCardRuleHandler(ctx =>
        {
            var p = ctx.State.GetPlayer(ctx.Player);
            var activeSlot = p.ActiveCharacterIndex;
            if (activeSlot < 0 || activeSlot >= p.Characters.Count || p.Characters[activeSlot].CardId is not (1211 or 1212))
            {
                return;
            }

            var furinaId = p.Characters[activeSlot].CardId;
            var chars = p.Characters.ToList();
            chars[activeSlot] = chars[activeSlot] with { TalentCardId = 212111 };
            ctx.State = ctx.State.WithPlayer(p with { Characters = chars });
            ctx.AddCharacterStatus(activeSlot, MvpCurrentPack.FurinaTalentStatus);

            var spec = r.GetSkill(furinaId, 1);
            spec?.Resolve?.Invoke(ctx);
            ctx.AddCharacterStatus(activeSlot, MvpCurrentPack.CenterOfAttentionStatus, new CounterState(CounterKind.Usage, 1));
        }));

        // 216141 - Master Adventurer (Linnea Talent, 1 Geo + 1 Unaligned, Combat Action)
        r.RegisterActionHandler(MvpCurrentPack.Version, 216141, new DelegateActionCardRuleHandler(ctx =>
        {
            var slot = EquipTalent(ctx, 1614, 216141, MvpCurrentPack.MasterAdventurerStatus);
            // Summon 1 Rare-Colored Capybara on the opposing side
            var opp = ctx.Player.Opponent();
            RuleInvariants.TryAddOrRefreshSummon(
                ctx.State, opp, 216141, MvpCurrentPack.RareColoredCapybaraSummon,
                ElementType.Physical, new CounterState(CounterKind.Usage, 2), 2,
                ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, out var updated,
                triggers: ctx.Triggers, combat: ctx.Combat, ruleProvider: ctx.RuleProvider, rng: ctx.Rng);
            ctx.State = updated;
            if (slot >= 0)
            {
                // Immediately use Capture Protocol once
                var spec = r.GetSkill(1614, 0);
                spec?.Resolve?.Invoke(ctx);
                TriggerLinneaTalentAfterNa(ctx, slot);
            }
        }));

        // 226022 - Lunar Cycles Unending (Azhdaha Talent, 2 Same, Combat Action)
        r.RegisterActionHandler(MvpCurrentPack.Version, 226022, new DelegateActionCardRuleHandler(ctx =>
        {
            var slot = EquipTalent(ctx, 2602, 226022, MvpCurrentPack.LunarCyclesUnendingStatus);
            if (slot >= 0)
            {
                ctx.AddCharacterStatus(slot, MvpCurrentPack.StoneFacetsCrystallizationStatus);
            }
            // Create 1 Elemental Die for each Elemental Type your characters have
            var elements = ctx.State.GetPlayer(ctx.Player).Characters
                .Select(c => ctx.RuleProvider?.GetCharacterElement(c.CardId))
                .Where(e => e.HasValue && e.Value is not (ElementType.None or ElementType.Physical))
                .Select(e => DicePaymentValidator.ToDiceType(e!.Value))
                .Distinct()
                .ToArray();
            if (elements.Length > 0)
            {
                ctx.GenerateDice(elements);
            }
        }));
    }

    private static void RegisterArtifactsAndTechniques(CardDefinitionRegistry r)
    {
        // Artifacts (max 1 per character; replacing old artifact fires OnCardDiscarded for Boar Princess!)
        r.RegisterActionHandler(MvpCurrentPack.Version, 312004, new DelegateActionCardRuleHandler(ctx =>
            EquipArtifact(ctx, 312004, MvpCurrentPack.GamblersEarringsStatus)));

        r.RegisterActionHandler(MvpCurrentPack.Version, 312017, new DelegateActionCardRuleHandler(ctx =>
        {
            EquipArtifact(ctx, 312017, MvpCurrentPack.ShadowOfTheSandKingStatus);
            ctx.DrawCards(1); // When played: Draw a card
        }));

        r.RegisterActionHandler(MvpCurrentPack.Version, 312019, new DelegateActionCardRuleHandler(ctx =>
            EquipArtifact(ctx, 312019, MvpCurrentPack.FlowingRingsStatus)));

        r.RegisterActionHandler(MvpCurrentPack.Version, 312021, new DelegateActionCardRuleHandler(ctx =>
            EquipArtifact(ctx, 312021, MvpCurrentPack.HeartOfKhvarenaStatus)));

        r.RegisterActionHandler(MvpCurrentPack.Version, 312025, new DelegateActionCardRuleHandler(ctx =>
            EquipArtifact(ctx, 312025, MvpCurrentPack.GoldenTroupesRewardStatus, new CounterState(CounterKind.Stack, 0))));

        r.RegisterActionHandler(MvpCurrentPack.Version, 312029, new DelegateActionCardRuleHandler(ctx =>
            EquipArtifact(ctx, 312029, MvpCurrentPack.GladiatorsTriumphusStatus)));

        r.RegisterActionHandler(MvpCurrentPack.Version, 312030, new DelegateActionCardRuleHandler(ctx =>
            EquipArtifact(ctx, 312030, MvpCurrentPack.ConductorsTopHatStatus)));

        // 313001 - Xenochromatic Hunter's Ray (Technique, Usage 2)
        r.RegisterActionHandler(MvpCurrentPack.Version, 313001, new DelegateActionCardRuleHandler(ctx =>
            EquipTechnique(ctx, 313001, usages: 2)));
    }

    private static void RegisterSupports(CardDefinitionRegistry r)
    {
        // 321012 - Chinju Forest (2 Same, Usage 4)
        r.RegisterActionHandler(MvpCurrentPack.Version, 321012, new DelegateActionCardRuleHandler(ctx =>
            ctx.AddSupport(MvpCurrentPack.ChinjuForestSupport, new CounterState(CounterKind.Usage, 4), replaceSlotIndex: GetReplaceSlot(ctx))));

        // 321015 - Stormterror's Lair (2 Same, Usage 3, When played: draw random Talent from deck)
        r.RegisterActionHandler(MvpCurrentPack.Version, 321015, new DelegateActionCardRuleHandler(ctx =>
        {
            ctx.AddSupport(MvpCurrentPack.StormterrorsLairSupport, new CounterState(CounterKind.Usage, 3), replaceSlotIndex: GetReplaceSlot(ctx));
            DrawSpecificCardFromDeck(ctx, c => c.CardId.TryGetValue(out var cid) && (ctx.RuleProvider?.IsTalentCard(cid) ?? false));
        }));

        // 322009 - Chang the Ninth (0, Inspiration stack 0..3 -> discard & draw 2)
        r.RegisterActionHandler(MvpCurrentPack.Version, 322009, new DelegateActionCardRuleHandler(ctx =>
            ctx.AddSupport(MvpCurrentPack.ChangTheNinthSupport, new CounterState(CounterKind.Stack, 0), replaceSlotIndex: GetReplaceSlot(ctx))));

        // 322035 - Zeitlind (1 Same, when opp plays card not in initial deck: heal most injured 1 HP, twice/round)
        r.RegisterActionHandler(MvpCurrentPack.Version, 322035, new DelegateActionCardRuleHandler(ctx =>
            ctx.AddSupport(MvpCurrentPack.ZeitlindSupport, null, replaceSlotIndex: GetReplaceSlot(ctx))));

        // 323004 - Treasure-Seeking Seelie (1 Same, Treasure Clue stack 0..3 -> discard & draw 3)
        r.RegisterActionHandler(MvpCurrentPack.Version, 323004, new DelegateActionCardRuleHandler(ctx =>
            ctx.AddSupport(MvpCurrentPack.TreasureSeekingSeelieSupport, new CounterState(CounterKind.Stack, 0), replaceSlotIndex: GetReplaceSlot(ctx))));

        // 321024 - "Scions of the Canopy" (0, starts at Daredevil Count = 1; non-initial card with original cost >= point -> +1 random basic die & point +1)
        r.RegisterActionHandler(MvpCurrentPack.Version, 321024, new DelegateActionCardRuleHandler(ctx =>
            ctx.AddSupport(MvpCurrentPack.ScionsOfTheCanopySupport, new CounterState(CounterKind.Stack, 1), replaceSlotIndex: GetReplaceSlot(ctx))));
    }

    private static void RegisterArcaneLegends(CardDefinitionRegistry r)
    {
        // 330012 - Lost Legacies in the Sand (0, Select Disperse / Sanctify)
        r.RegisterActionHandler(MvpCurrentPack.Version, 330012, new DelegateActionCardRuleHandler(ctx =>
            ctx.PromptChoice($"lost_legacies_{ctx.CommandSeq}", ChoiceKind.CardFromOptions, 1, 1, [1, 2], "lost_legacies_choice")));

        // 330013 - The Other Side of the Frostmoon (0, now & start of each Action Phase: Cost Reduction to random non-free hand card)
        r.RegisterActionHandler(MvpCurrentPack.Version, 330013, new DelegateActionCardRuleHandler(ctx =>
        {
            ctx.AddTeamStatus("the_other_side_of_the_frostmoon", new CounterState(CounterKind.Stack, 1), maxValue: 1, addValue: false);
            MvpCurrentPack.ApplyCostReductionToRandomHandCard(ctx.State, ctx.Player, 1, ctx.Rng, out var updated, ctx.RuleProvider);
            ctx.State = updated;
        }));

        // 330015 - Streaming Song (2 Same; requires 3 different elements; convert 3 dice to Omni; Roll Phase always 3 Omni; reaction +1 DMG & heal most injured 1 HP)
        r.RegisterActionHandler(MvpCurrentPack.Version, 330015, new DelegateActionCardRuleHandler(ctx =>
        {
            ctx.AddTeamStatus(MvpCurrentPack.StreamingSongStatus, new CounterState(CounterKind.Stack, 1), maxValue: 1, addValue: false);
            MvpCurrentPack.ConvertDiceToOmni(ctx, ctx.Player, 3);
        }));
    }

    private static void RegisterTransfigurationAndResonance(CardDefinitionRegistry r)
    {
        // 331007 - Elemental Transfiguration: Lava Blessing (2 Same)
        r.RegisterActionHandler(MvpCurrentPack.Version, 331007, new DelegateActionCardRuleHandler(ctx =>
            ctx.AddSupport(MvpCurrentPack.LavaBlessingSupport, null, replaceSlotIndex: GetReplaceSlot(ctx))));

        // 331012 - Elemental Transfiguration: Overload Blessing (2 Same)
        r.RegisterActionHandler(MvpCurrentPack.Version, 331012, new DelegateActionCardRuleHandler(ctx =>
            ctx.AddSupport(MvpCurrentPack.OverloadBlessingSupport, null, replaceSlotIndex: GetReplaceSlot(ctx))));

        // 331301 - Elemental Resonance: Woven Flames (0, +1 Pyro Die)
        r.RegisterActionHandler(MvpCurrentPack.Version, 331301, new DelegateActionCardRuleHandler(ctx =>
            ctx.GenerateDice(DiceType.Pyro)));

        // 331721 - Moonsign: Ascendant Gleam (0, Cost Reduction to 1 random non-free hand card & top non-free card of deck)
        r.RegisterActionHandler(MvpCurrentPack.Version, 331721, new DelegateActionCardRuleHandler(ctx =>
        {
            MvpCurrentPack.ApplyCostReductionToRandomHandCard(ctx.State, ctx.Player, 1, ctx.Rng, out var updated, ctx.RuleProvider);
            ctx.State = updated;
            var p = ctx.State.GetPlayer(ctx.Player);
            if (p.Deck.Count > 0)
            {
                var deck = p.Deck.ToList();
                var pileIdx = deck.FindIndex(c =>
                    !c.CardId.TryGetValue(out var cid) ||
                    Math.Max(0, (ctx.RuleProvider?.GetActionCard(cid)?.Cost.TotalDice ?? 0) - c.CostReduction) > 0);
                if (pileIdx >= 0)
                {
                    deck[pileIdx] = deck[pileIdx] with { CostReduction = deck[pileIdx].CostReduction + 1 };
                    ctx.State = ctx.State.WithPlayer(p with { Deck = deck });
                }
            }
        }));
    }

    private static void RegisterEvents(CardDefinitionRegistry r)
    {
        // 332001 - The Bestest Travel Companion! (2 Unaligned, +2 Omni)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332001, new DelegateActionCardRuleHandler(ctx =>
            ctx.GenerateDice(DiceType.Omni, DiceType.Omni)));

        // 332002 - Changing Shifts (0, next Switch costs -1 die)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332002, new DelegateActionCardRuleHandler(ctx =>
            ctx.AddTeamStatus(MvpCurrentPack.ChangingShiftsStatus, new CounterState(CounterKind.Usage, 1), maxValue: 1, addValue: false)));

        // 332004 - Strategize (1 Same, draw 2)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332004, new DelegateActionCardRuleHandler(ctx =>
            ctx.DrawCards(2)));

        // 332006 - Leave It to Me! (0, next Switch is Fast Action)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332006, new DelegateActionCardRuleHandler(ctx =>
            ctx.AddTeamStatus(MvpCurrentPack.LeaveItToMeStatus, new CounterState(CounterKind.Usage, 1), maxValue: 1, addValue: false)));

        // 332019 - The Legend of Vennessa (3 Same, create 4 different basic Elemental Dice)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332019, new DelegateActionCardRuleHandler(ctx =>
            ctx.GenerateDice(MvpCurrentPack.PickDistinctBasicDice(4, ctx.Rng))));

        // 332024 - Lyresong (0, return equipped Artifact to Hand; next Artifact costs -1, or -2 if no other Action Card played this round)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332024, new DelegateActionCardRuleHandler(ctx =>
        {
            var p = ctx.State.GetPlayer(ctx.Player);
            var targetSlot = ctx.TargetRefs is { Count: > 0 } ? ctx.TargetRefs[0] : p.ActiveCharacterIndex;
            if (targetSlot < 0 || targetSlot >= p.Characters.Count || !p.Characters[targetSlot].ArtifactCardId.HasValue)
            {
                targetSlot = p.Characters.ToList().FindIndex(c => c.ArtifactCardId.HasValue);
            }

            if (targetSlot >= 0 && p.Characters[targetSlot].ArtifactCardId is { } artId)
            {
                var chars = p.Characters.ToList();
                chars[targetSlot] = chars[targetSlot] with { ArtifactCardId = null };
                ctx.State = ctx.State.WithPlayer(p with { Characters = chars });
                RemoveArtifactStatusByCardId(ctx, targetSlot, artId);
                ctx.AddGeneratedCardToHand(artId, $"returned_artifact_{artId}");
            }

            // CardsPlayedThisRound already incremented by 1 for Lyresong itself
            var discount = ctx.State.GetPlayer(ctx.Player).CardsPlayedThisRound <= 1 ? 2 : 1;
            ctx.AddTeamStatus(MvpCurrentPack.LyresongDiscountStatus, new CounterState(CounterKind.Stack, discount), maxValue: 2, addValue: false);
        }));

        // 332025 - The Boar Princess (0, Duration 1 Round: each Equipment discarded from ally -> +1 Omni, max 2)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332025, new DelegateActionCardRuleHandler(ctx =>
            ctx.AddTeamStatus(MvpCurrentPack.BoarPrincessStatus, new CounterState(CounterKind.Usage, 2), maxValue: 2, addValue: false)));

        // 332031 - Underwater Treasure Hunt (2 Same, shuffle 6 Undersea Treasure into deck)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332031, new DelegateActionCardRuleHandler(ctx =>
        {
            var p = ctx.State.GetPlayer(ctx.Player);
            var deck = p.Deck.ToList();
            var nextId = ctx.State.NextInstanceId;
            for (var i = 0; i < 6; i++)
            {
                deck.Add(new CardInstance(nextId++, MaybeKnown<int>.Known(MvpCurrentPack.UnderseaTreasureCardId), IsGenerated: true, OriginKey: "undersea_treasure"));
            }
            ctx.Rng?.Shuffle(deck);
            ctx.State = ctx.State with { NextInstanceId = nextId };
            ctx.State = ctx.State.WithPlayer(p with { Deck = deck });
        }));

        // 332032 - Countdown to the Show: 3 (3 Same, convert all dice to Omni & draw 4)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332032, new DelegateActionCardRuleHandler(ctx =>
        {
            var p = ctx.State.GetPlayer(ctx.Player);
            MvpCurrentPack.ConvertDiceToOmni(ctx, ctx.Player, p.Dice.Count);
            ctx.DrawCards(4);
        }));

        // 332036 - "I'd Rather Lose Money Myself..." (0, Usage 3: when opp gains die -> +1 Omni if haven't ended round else +1 Shield)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332036, new DelegateActionCardRuleHandler(ctx =>
            ctx.AddTeamStatus(MvpCurrentPack.LoseMoneyStatus, new CounterState(CounterKind.Usage, 3), maxValue: 3, addValue: false)));

        // 332050 - Awesome, Bro (1 Same, draw 1 Technique; next Technique played -> +1 Omni)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332050, new DelegateActionCardRuleHandler(ctx =>
        {
            DrawSpecificCardFromDeck(ctx, c =>
                c.CardId.TryGetValue(out var cid) &&
                (ctx.RuleProvider is CardDefinitionRegistry reg &&
                 (reg.GetActionDefinition(cid)?.Tags.Contains("technique", StringComparer.OrdinalIgnoreCase) ?? false)));
            ctx.AddTeamStatus(MvpCurrentPack.AwesomeBroStatus, new CounterState(CounterKind.Usage, 1), maxValue: 1, addValue: false);
        }));

        // 332051 - Fell Dragon's Awakening (2 Same, Usage = 1 + min(4, supports), Effect = 1 + min(4, summons))
        r.RegisterActionHandler(MvpCurrentPack.Version, 332051, new DelegateActionCardRuleHandler(ctx =>
        {
            var p = ctx.State.GetPlayer(ctx.Player);
            var usages = 1 + Math.Min(4, p.DiscardedSupportsCount);
            var effect = 1 + Math.Min(4, p.DiscardedSummonsCount);
            RuleInvariants.TryAddOrRefreshSummon(
                ctx.State, ctx.Player, 332051, MvpCurrentPack.FellDragonSummon,
                ElementType.Physical, new CounterState(CounterKind.Usage, usages), 99,
                ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, out var updated, effectValue: effect,
                triggers: ctx.Triggers, combat: ctx.Combat, ruleProvider: ctx.RuleProvider, rng: ctx.Rng);
            ctx.State = updated;
        }));

        // 332052 - Narration Footnotes (0, both sides summon 1 Toy Guard Usage 2)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332052, new DelegateActionCardRuleHandler(ctx =>
        {
            ctx.AddSummon(MvpCurrentPack.ToyGuardSummon, ElementType.Physical, new CounterState(CounterKind.Usage, 2), maxCounterValue: 2);
            var opp = ctx.Player.Opponent();
            RuleInvariants.TryAddOrRefreshSummon(
                ctx.State, opp, 332052, MvpCurrentPack.ToyGuardSummon,
                ElementType.Physical, new CounterState(CounterKind.Usage, 2), 2,
                ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, out var updated,
                triggers: ctx.Triggers, combat: ctx.Combat, ruleProvider: ctx.RuleProvider, rng: ctx.Rng);
            ctx.State = updated;
        }));

        // 332054 - "A Blessing From 'M'" (0, select summon to discard -> up to 2 different basic dice; if >=3 usages heal most injured 2 HP)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332054, new DelegateActionCardRuleHandler(ctx =>
        {
            var summons = ctx.State.GetPlayer(ctx.Player).Summons;
            if (summons.Count == 0) return;
            if (summons.Count == 1)
            {
                var s = summons[0];
                var usages = s.Counter?.Value ?? 0;
                ctx.State = RuleInvariants.RemoveSummonByInstanceId(ctx.State, ctx.Player, s.InstanceId, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, ctx.Triggers);
                var diceCount = Math.Min(2, Math.Max(0, usages));
                if (diceCount > 0) ctx.GenerateDice(MvpCurrentPack.PickDistinctBasicDice(diceCount, ctx.Rng));
                if (usages >= 3)
                {
                    var injured = RuleInvariants.FindMostInjuredSlot(ctx.State.GetPlayer(ctx.Player));
                    if (injured >= 0) ctx.Heal(injured, 2);
                }
                return;
            }
            ctx.PromptChoice($"blessing_m_{ctx.CommandSeq}", ChoiceKind.TargetSummon, 1, 1, summons.Select(s => s.InstanceId).ToArray(), "blessing_from_m_summon");
        }));

        // 332055 - "Revelrous Beats" (2 Unaligned, draw 2; +1 Omni if >1 Weapon, +1 Omni if >1 Artifact -> max +2 Omni)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332055, new DelegateActionCardRuleHandler(ctx =>
        {
            ctx.DrawCards(2);
            var p = ctx.State.GetPlayer(ctx.Player);
            var weaponCount = p.Hand.Count(c =>
                c.CardId.TryGetValue(out var cid) &&
                ctx.RuleProvider?.GetActionCard(cid)?.CardType == ActionCardType.Weapon);
            var artifactCount = p.Hand.Count(c =>
                c.CardId.TryGetValue(out var cid) &&
                ctx.RuleProvider?.GetActionCard(cid)?.CardType == ActionCardType.Artifact);
            var omniCount = (weaponCount > 1 ? 1 : 0) + (artifactCount > 1 ? 1 : 0);
            if (omniCount > 0)
            {
                ctx.GenerateDice(Enumerable.Repeat(DiceType.Omni, omniCount).ToArray());
            }
        }));

        // 332060 - Genius's Upgrade Technique (0, generate 1 Item; grant Empowerment to 2 highest current-cost non-Empowered hand cards)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332060, new DelegateActionCardRuleHandler(ctx =>
        {
            ctx.AddGeneratedCardToHand(323004, "generated_item_seelie");
            var p = ctx.State.GetPlayer(ctx.Player);
            var topIds = p.Hand
                .Where(c => c.CardId.IsKnown && !c.HasEmpowerment)
                .OrderByDescending(c =>
                {
                    var cid = c.CardId.Value;
                    var raw = ctx.RuleProvider?.GetActionCard(cid)?.Cost.TotalDice ?? 0;
                    return Math.Max(0, raw - c.CostReduction);
                })
                .Take(2)
                .Select(c => c.InstanceId)
                .ToHashSet();
            if (topIds.Count > 0)
            {
                var hand = p.Hand.Select(c => topIds.Contains(c.InstanceId) ? c with { HasEmpowerment = true } : c).ToArray();
                ctx.State = ctx.State.WithPlayer(p with { Hand = hand });
            }
        }));

        // 332062 - Cleaning Time (0, for each type of effect status applied to your Hand, +1 random basic die, max 2)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332062, new DelegateActionCardRuleHandler(ctx =>
        {
            var p = ctx.State.GetPlayer(ctx.Player);
            var effectTypes = 0;
            if (p.Hand.Any(c => c.CostReduction > 0)) effectTypes++;
            if (p.Hand.Any(c => c.HasEmpowerment)) effectTypes++;
            if (p.Hand.Any(c => c.ElectricShockStacks > 0)) effectTypes++;
            var diceCount = Math.Min(2, effectTypes);
            if (diceCount > 0)
            {
                ctx.GenerateDice(MvpCurrentPack.PickDistinctBasicDice(diceCount, ctx.Rng));
            }
        }));

        // 332064 - The Power of Research (1 Same, next 3 cards with current cost >= 3 -> +1 random basic die)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332064, new DelegateActionCardRuleHandler(ctx =>
            ctx.AddTeamStatus(MvpCurrentPack.PowerOfResearchStatus, new CounterState(CounterKind.Usage, 3), maxValue: 3, addValue: false)));

        // 332065 - Witch's Homework (1 Same, draw 1 Talent; if deck initially had >=3 Talents, Cost Reduction to highest-cost Talent in hand)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332065, new DelegateActionCardRuleHandler(ctx =>
        {
            DrawSpecificCardFromDeck(ctx, c => c.CardId.TryGetValue(out var cid) && (ctx.RuleProvider?.IsTalentCard(cid) ?? false));
            var p = ctx.State.GetPlayer(ctx.Player);
            if (p.InitialTalentCount >= 3)
            {
                var best = p.Hand
                    .Where(c => c.CardId.TryGetValue(out var cid) && (ctx.RuleProvider?.IsTalentCard(cid) ?? false))
                    .OrderByDescending(c => Math.Max(0, (ctx.RuleProvider?.GetActionCard(c.CardId.Value)?.Cost.TotalDice ?? 0) - c.CostReduction))
                    .FirstOrDefault();
                if (best is not null)
                {
                    var hand = p.Hand.Select(c => c.InstanceId == best.InstanceId ? c with { CostReduction = c.CostReduction + 1 } : c).ToArray();
                    ctx.State = ctx.State.WithPlayer(p with { Hand = hand });
                }
            }
        }));

        // 332067 - To the Moon (1 Same, draw 1 Location; gains Cost Reduction = Support Zone count)
        r.RegisterActionHandler(MvpCurrentPack.Version, 332067, new DelegateActionCardRuleHandler(ctx =>
        {
            var supportCount = ctx.State.GetPlayer(ctx.Player).Supports.Count;
            DrawSpecificCardFromDeck(
                ctx,
                c => c.CardId.TryGetValue(out var cid) && (ctx.RuleProvider?.GetActionCard(cid)?.CardType == ActionCardType.Location),
                addCostReduction: supportCount);
        }));
    }

    private static void RegisterFood(CardDefinitionRegistry r)
    {
        // 333003 - Lotus Flower Crisp (1 Same, target char takes -3 DMG next time this Round)
        r.RegisterActionHandler(MvpCurrentPack.Version, 333003, new DelegateActionCardRuleHandler(ctx =>
        {
            var slot = ctx.TargetRefs is { Count: > 0 } ? ctx.TargetRefs[0] : ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            ctx.AddCharacterStatus(slot, MvpCurrentPack.LotusFlowerCrispStatus, new CounterState(CounterKind.DurationRounds, 1));
        }));

        // 333004 - Northern Smoked Chicken (0, target char's next Normal Attack costs -1 Unaligned this Round)
        r.RegisterActionHandler(MvpCurrentPack.Version, 333004, new DelegateActionCardRuleHandler(ctx =>
        {
            var slot = ctx.TargetRefs is { Count: > 0 } ? ctx.TargetRefs[0] : ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            ctx.AddCharacterStatus(slot, MvpCurrentPack.NorthernSmokedChickenStatus, new CounterState(CounterKind.DurationRounds, 1));
        }));

        // 333013 - Fish and Chips (2 Unaligned, non-Satiated allies spend 1 less die on their next Skill this Round)
        r.RegisterActionHandler(MvpCurrentPack.Version, 333013, new DelegateActionCardRuleHandler(ctx =>
        {
            var p = ctx.State.GetPlayer(ctx.Player);
            for (var s = 0; s < p.Characters.Count; s++)
            {
                if (RuleInvariants.CanPlayFood(p.Characters[s]))
                {
                    ctx.AddCharacterStatus(s, MvpCurrentPack.FishAndChipsStatus, new CounterState(CounterKind.DurationRounds, 1));
                }
            }
        }));

        // 333027 - Sing Your Heart Out (3 Unaligned, ALL allies Satiated, Draw 2, next 2 switches cost -1 die)
        r.RegisterActionHandler(MvpCurrentPack.Version, 333027, new DelegateActionCardRuleHandler(ctx =>
        {
            ctx.DrawCards(2)
               .AddTeamStatus(MvpCurrentPack.SingYourHeartOutStatus, new CounterState(CounterKind.Usage, 2), maxValue: 2, addValue: true);
        }));

        // 333031 - Lakkaberry Pie (4 Same, target char uses 2 fewer dice on next 2 Skills this Round)
        r.RegisterActionHandler(MvpCurrentPack.Version, 333031, new DelegateActionCardRuleHandler(ctx =>
        {
            var slot = ctx.TargetRefs is { Count: > 0 } ? ctx.TargetRefs[0] : ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            ctx.AddCharacterStatus(slot, MvpCurrentPack.LakkaberryPieStatus, new CounterState(CounterKind.Usage, 2));
        }));
    }

    private static void RegisterVirtualCards(CardDefinitionRegistry r)
    {
        // 116121 - Aedon (2 Aligned Geo, Combat Action, 1 Geo DMG to chosen enemy)
        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.AedonCardId, MvpCurrentPack.Version, "aedon", "Aedon", ActionCardType.Event, ["generated"], DiceCost.Aligned(ElementType.Geo, 2), IsFastAction: false),
            new DelegateActionCardRuleHandler(ctx =>
            {
                var opp = ctx.Player.Opponent();
                var targetSlot = ctx.TargetRefs is { Count: > 0 } ? ctx.TargetRefs[0] : ctx.State.GetPlayer(opp).ActiveCharacterIndex;
                ctx.DealDamage(opp, targetSlot, ElementType.Geo, 1);
            }));

        // Moondrift Harmony (2 Geo, summons Moondrift Usage 2 Effect 1; if already on field, Effect +1 and at >= 3 deals 3 Geo & resets to 1)
        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.MoondriftHarmonyCardId, MvpCurrentPack.Version, "moondrift_harmony", "Moondrift Harmony", ActionCardType.Event, ["generated"], DiceCost.Aligned(ElementType.Geo, 2)),
            new DelegateActionCardRuleHandler(ctx =>
            {
                var existing = ctx.State.GetPlayer(ctx.Player).Summons.FirstOrDefault(s => s.SummonKey == MvpCurrentPack.MoondriftSummon);
                if (existing is null)
                {
                    RuleInvariants.TryAddOrRefreshSummon(
                        ctx.State, ctx.Player, 1217, MvpCurrentPack.MoondriftSummon,
                        ElementType.Geo, new CounterState(CounterKind.Usage, 2), 99,
                        ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, out var added, effectValue: 1,
                        triggers: ctx.Triggers, combat: ctx.Combat, ruleProvider: ctx.RuleProvider, rng: ctx.Rng);
                    ctx.State = added;
                    return;
                }

                var nextEffect = (existing.EffectValue ?? 1) + 1;
                if (nextEffect >= 3)
                {
                    var p = ctx.State.GetPlayer(ctx.Player);
                    var list = p.Summons.ToList();
                    var idx = list.FindIndex(s => s.InstanceId == existing.InstanceId);
                    if (idx >= 0)
                    {
                        list[idx] = existing with { EffectValue = 1 };
                        ctx.State = ctx.State.WithPlayer(p with { Summons = list });
                        ctx.Emit(seq => new SummonChangedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, ctx.Player, "updated", list[idx], ctx.TimestampUtc));
                    }
                    ctx.DealDamageToOpponentActive(ElementType.Geo, 3, sourceCardId: MvpCurrentPack.MoondriftHarmonyCardId);
                }
                else
                {
                    var p = ctx.State.GetPlayer(ctx.Player);
                    var list = p.Summons.ToList();
                    var idx = list.FindIndex(s => s.InstanceId == existing.InstanceId);
                    if (idx >= 0)
                    {
                        list[idx] = existing with { EffectValue = nextEffect };
                        ctx.State = ctx.State.WithPlayer(p with { Summons = list });
                        ctx.Emit(seq => new SummonChangedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, ctx.Player, "updated", list[idx], ctx.TimestampUtc));
                    }
                }
            }));

        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.UnderseaTreasureCardId, MvpCurrentPack.Version, "undersea_treasure", "Undersea Treasure", ActionCardType.Event, ["generated"], DiceCost.Zero),
            new DelegateActionCardRuleHandler(ctx =>
            {
                ctx.GenerateDice(MvpCurrentPack.PickDistinctBasicDice(1, ctx.Rng));
                var activeSlot = ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
                if (!ctx.State.GetPlayer(ctx.Player).HasUsedThisRound($"undersea_heal_{activeSlot}"))
                {
                    ctx.Heal(activeSlot, 1);
                    ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, ctx.Player, $"undersea_heal_{activeSlot}");
                }
            }));

        // 116143 - Lumi Unleashes an Impressive Strike! (cost 0, no Lumi on field, summons LumiSuperPowerForm 2 Geo / Usage 1)
        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.LumiImpressiveStrikeCardId, MvpCurrentPack.Version, "lumi_impressive_strike", "Lumi Unleashes an Impressive Strike!", ActionCardType.Event, ["generated"], DiceCost.Zero),
            new DelegateActionCardRuleHandler(ctx =>
                ctx.AddSummon(MvpCurrentPack.LumiSuperPowerSummon, ElementType.Geo, new CounterState(CounterKind.Usage, 1), maxCounterValue: 1)));

        // 116144 - Lumi Unleashes a Super-duper Impressive Strike! (cost 0, no Lumi on field, 3 Geo DMG + summons LumiStandardPowerForm 1 Geo / Usage 1)
        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.LumiSuperDuperStrikeCardId, MvpCurrentPack.Version, "lumi_super_duper_strike", "Lumi Unleashes a Super-duper Impressive Strike!", ActionCardType.Event, ["generated"], DiceCost.Zero),
            new DelegateActionCardRuleHandler(ctx =>
                ctx.DealDamageToOpponentActive(ElementType.Geo, 3)
                   .AddSummon(MvpCurrentPack.LumiStandardPowerSummon, ElementType.Geo, new CounterState(CounterKind.Usage, 1), maxCounterValue: 1)));

        // Flamestrider play costs (piovium): Full Throttle = 1 Pyro, Soaring Ascent = 3 Void, Blazing Trail = 2 Void
        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.FlamestriderFullThrottleCardId, MvpCurrentPack.Version, "flamestrider_full_throttle", "Flamestrider: Full Throttle", ActionCardType.Equipment, ["technique", "generated"], DiceCost.Aligned(ElementType.Pyro, 1), DiscardOnPlay: false),
            new DelegateActionCardRuleHandler(ctx => EquipTechnique(ctx, MvpCurrentPack.FlamestriderFullThrottleCardId, 2)));

        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.FlamestriderSoaringAscentCardId, MvpCurrentPack.Version, "flamestrider_soaring_ascent", "Flamestrider: Soaring Ascent", ActionCardType.Equipment, ["technique", "generated"], DiceCost.Any(3), DiscardOnPlay: false),
            new DelegateActionCardRuleHandler(ctx => EquipTechnique(ctx, MvpCurrentPack.FlamestriderSoaringAscentCardId, 2)));

        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.FlamestriderBlazingTrailCardId, MvpCurrentPack.Version, "flamestrider_blazing_trail", "Flamestrider: Blazing Trail", ActionCardType.Equipment, ["technique", "generated"], DiceCost.Any(2), DiscardOnPlay: false),
            new DelegateActionCardRuleHandler(ctx =>
            {
                EquipTechnique(ctx, MvpCurrentPack.FlamestriderBlazingTrailCardId, 2);
                var summons = ctx.State.GetPlayer(ctx.Player).Summons;
                if (summons.Count > 0)
                {
                    var idx = ctx.Rng?.ChooseIndex("blazing_trail_summon", summons.Count) ?? 0;
                    ctx.RuleProvider?.ExecuteSummonEndPhase(ctx, ctx.Player, summons[idx]);
                }
            }));

        // Elemental Transfiguration generated card costs (matches piovium cards__support__blessing.gts)
        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.LavaBlessingTurnfireCardId, MvpCurrentPack.Version, "lava_blessing_turnfire", "Lava Blessing: Turnfire", ActionCardType.Support, ["elemental_transfiguration", "generated"], DiceCost.Aligned(ElementType.Pyro, 2), DiscardOnPlay: false),
            new DelegateActionCardRuleHandler(ctx => ctx.AddSupport(MvpCurrentPack.LavaTurnfireSupport, null, replaceSlotIndex: GetReplaceSlot(ctx))));

        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.LavaBlessingRemeltingCardId, MvpCurrentPack.Version, "lava_blessing_remelting", "Lava Blessing: Remelting", ActionCardType.Support, ["elemental_transfiguration", "generated"], DiceCost.Aligned(ElementType.Geo, 3), DiscardOnPlay: false),
            new DelegateActionCardRuleHandler(ctx => ctx.AddSupport(MvpCurrentPack.LavaRemeltingSupport, null, replaceSlotIndex: GetReplaceSlot(ctx))));

        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.OverloadedPursuingFireCardId, MvpCurrentPack.Version, "overloaded_pursuing_fire", "Overloaded: Pursuing Fire", ActionCardType.Support, ["elemental_transfiguration", "generated"], DiceCost.Aligned(ElementType.Pyro, 1), DiscardOnPlay: false),
            new DelegateActionCardRuleHandler(ctx => ctx.AddSupport(MvpCurrentPack.OverloadPursuingSupport, null, replaceSlotIndex: GetReplaceSlot(ctx))));

        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.OverloadedThunderstrikeCardId, MvpCurrentPack.Version, "overloaded_thunderstrike", "Overloaded: Thunderstrike", ActionCardType.Support, ["elemental_transfiguration", "generated"], DiceCost.Aligned(ElementType.Electro, 2), DiscardOnPlay: false),
            new DelegateActionCardRuleHandler(ctx => ctx.AddSupport(MvpCurrentPack.OverloadThunderSupport, null, replaceSlotIndex: GetReplaceSlot(ctx))));

        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.Countdown2CardId, MvpCurrentPack.Version, "countdown_2", "Countdown to the Show: 2", ActionCardType.Event, ["generated"], DiceCost.Any(2)),
            new DelegateActionCardRuleHandler(ctx =>
            {
                MvpCurrentPack.ConvertDiceToOmni(ctx, ctx.Player, ctx.State.GetPlayer(ctx.Player).Dice.Count);
                ctx.DrawCards(3);
            }));

        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.Countdown1CardId, MvpCurrentPack.Version, "countdown_1", "Countdown to the Show: 1", ActionCardType.Event, ["generated"], DiceCost.Any(1)),
            new DelegateActionCardRuleHandler(ctx =>
            {
                MvpCurrentPack.ConvertDiceToOmni(ctx, ctx.Player, ctx.State.GetPlayer(ctx.Player).Dice.Count);
                ctx.DrawCards(2);
            }));

        // 116149 - Silver Capybara (cost 0, summons Silver Capybara Usage 2, ferocity starts at 0 and is preserved on refresh)
        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.SilverCapybaraCardId, MvpCurrentPack.Version, "silver_capybara", "Silver Capybara", ActionCardType.Event, ["generated"], DiceCost.Zero),
            new DelegateActionCardRuleHandler(ctx =>
            {
                var existing = ctx.State.GetPlayer(ctx.Player).Summons.FirstOrDefault(s => s.SummonKey == MvpCurrentPack.SilverCapybaraSummon);
                RuleInvariants.TryAddOrRefreshSummon(
                    ctx.State, ctx.Player, MvpCurrentPack.SilverCapybaraCardId, MvpCurrentPack.SilverCapybaraSummon,
                    ElementType.Physical, new CounterState(CounterKind.Usage, 2), 99,
                    ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, out var updated, effectValue: existing?.EffectValue ?? 0,
                    triggers: ctx.Triggers, combat: ctx.Combat, ruleProvider: ctx.RuleProvider, rng: ctx.Rng);
                ctx.State = updated;
            }));

        // 116146 - Friendly Companion (cost 1 Aligned Geo, target own summon -> +1 Usage & immediately trigger End Phase skill)
        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.FriendlyCompanionCardId, MvpCurrentPack.Version, "friendly_companion", "Friendly Companion", ActionCardType.Event, ["generated"], DiceCost.Aligned(ElementType.Geo, 1)),
            new DelegateActionCardRuleHandler(ctx =>
            {
                var p = ctx.State.GetPlayer(ctx.Player);
                if (p.Summons.Count == 0) return;
                var targetId = ctx.TargetRefs is { Count: > 0 } ? ctx.TargetRefs[0] : p.Summons[0].InstanceId;
                var list = p.Summons.ToList();
                var idx = list.FindIndex(s => s.InstanceId == targetId);
                if (idx < 0) idx = 0;
                var target = list[idx];
                if (target.Counter?.Kind == CounterKind.Usage)
                {
                    target = target with { Counter = target.Counter with { Value = target.Counter.Value + 1 } };
                    list[idx] = target;
                    ctx.State = ctx.State.WithPlayer(p with { Summons = list });
                    ctx.Emit(seq => new SummonChangedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, ctx.Player, "updated", target, ctx.TimestampUtc));
                }
                ctx.RuleProvider?.ExecuteSummonEndPhase(ctx, ctx.Player, target);
            }));

        // 116147 - Fierce Companion (cost 1 Aligned Geo, summons Fierce Companion Usage 1)
        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.FierceCompanionCardId, MvpCurrentPack.Version, "fierce_companion", "Fierce Companion", ActionCardType.Event, ["generated"], DiceCost.Aligned(ElementType.Geo, 1)),
            new DelegateActionCardRuleHandler(ctx =>
                ctx.AddSummon(MvpCurrentPack.FierceCompanionSummon, ElementType.Physical, new CounterState(CounterKind.Usage, 1), maxCounterValue: 1)));

        // 112113 - Seats Sacred and Secular (cost 0, Fast Action, toggles Furina 1211 <-> 1212 and Salon Members <-> Singer of Many Waters)
        r.RegisterVirtualAction(
            new ActionCardDefinition(MvpCurrentPack.SeatsSacredAndSecularCardId, MvpCurrentPack.Version, "seats_sacred_and_secular", "Seats Sacred and Secular", ActionCardType.Event, ["generated"], DiceCost.Zero, IsFastAction: true),
            new DelegateActionCardRuleHandler(ctx =>
            {
                var p = ctx.State.GetPlayer(ctx.Player);
                var fSlot = p.Characters.ToList().FindIndex(c => !c.IsDefeated && c.CardId is 1211 or 1212);
                if (fSlot < 0) return;

                var isOusia = p.Characters[fSlot].CardId == 1211;
                ctx.State = RuleInvariants.TransformCharacterCardId(ctx.State, ctx.Player, fSlot, isOusia ? 1212 : 1211);
                if (isOusia)
                {
                    ctx.State = RuleInvariants.TransformSummon(
                        ctx.State, ctx.Player,
                        MvpCurrentPack.SalonMembersSummon, MvpCurrentPack.SingerOfManyWatersSummon,
                        1212, ElementType.Hydro,
                        ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                }
                else
                {
                    ctx.State = RuleInvariants.TransformSummon(
                        ctx.State, ctx.Player,
                        MvpCurrentPack.SingerOfManyWatersSummon, MvpCurrentPack.SalonMembersSummon,
                        1211, ElementType.Hydro,
                        ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                }
            }));
    }

    internal static void TriggerLinneaTalentAfterNa(RuleExecutionContext ctx, int slot)
    {
        var opp = ctx.Player.Opponent();
        var oppSummons = ctx.State.GetPlayer(opp).Summons;
        if (oppSummons.Count == 0) return;

        var idx = ctx.Rng?.ChooseIndex("linnea_talent_summon", oppSummons.Count) ?? 0;
        var target = oppSummons[idx];
        var usagesBefore = target.Counter?.Value ?? 0;

        var updatedOpp = ctx.State.GetPlayer(opp);
        var list = updatedOpp.Summons.ToList();
        var nextCounter = RuleInvariants.DecrementCounter(target.Counter, CounterKind.Usage, 1);
        if (nextCounter is null)
        {
            ctx.State = RuleInvariants.RemoveSummonByInstanceId(ctx.State, opp, target.InstanceId, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, ctx.Triggers);
            if (target.Counter?.Kind == CounterKind.Usage && ctx.RuleProvider is not null)
            {
                var disposeCtx = new RuleExecutionContext
                {
                    State = ctx.State,
                    Player = opp,
                    CommandSeq = ctx.CommandSeq,
                    TimestampUtc = ctx.TimestampUtc,
                    EmittedEvents = ctx.EmittedEvents,
                    Combat = ctx.Combat,
                    Triggers = ctx.Triggers,
                    SourceCardId = target.SourceCardId,
                    Rng = ctx.Rng,
                    RuleProvider = ctx.RuleProvider
                };
                ctx.RuleProvider.OnSummonDisposedAtZeroUsage(disposeCtx, opp, target with { Counter = target.Counter with { Value = 0 } });
                ctx.State = disposeCtx.State;
            }
        }
        else
        {
            list[idx] = target with { Counter = nextCounter };
            ctx.State = ctx.State.WithPlayer(updatedOpp with { Summons = list });
            ctx.Emit(seq => new SummonChangedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, opp, "updated", list[idx], ctx.TimestampUtc));
        }

        if (target.SummonKey == MvpCurrentPack.RareColoredCapybaraSummon)
            ctx.AddGeneratedCardToHand(MvpCurrentPack.SilverCapybaraCardId, "silver_capybara");
        else if (usagesBefore >= 2)
            ctx.AddGeneratedCardToHand(MvpCurrentPack.FriendlyCompanionCardId, "friendly_companion");
        else
            ctx.AddGeneratedCardToHand(MvpCurrentPack.FierceCompanionCardId, "fierce_companion");
    }

    private static int EquipTalent(RuleExecutionContext ctx, int expectedRoleCardId, int talentCardId, string statusKey)
    {
        var p = ctx.State.GetPlayer(ctx.Player);
        var slot = p.ActiveCharacterIndex;
        if (slot < 0 || slot >= p.Characters.Count) return -1;
        if (p.Characters[slot].CardId != expectedRoleCardId)
        {
            slot = p.Characters.ToList().FindIndex(c => c.CardId == expectedRoleCardId && !c.IsDefeated);
            if (slot < 0) return -1;
        }

        var chars = p.Characters.ToList();
        chars[slot] = chars[slot] with { HasTalentEquipped = true, TalentCardId = talentCardId };
        ctx.State = ctx.State.WithPlayer(p with { Characters = chars });
        ctx.AddCharacterStatus(slot, statusKey, null, talentCardId);
        return slot;
    }

    private static void EquipArtifact(RuleExecutionContext ctx, int artifactCardId, string statusKey, CounterState? counter = null)
    {
        var p = ctx.State.GetPlayer(ctx.Player);
        var slot = ctx.TargetRefs is { Count: > 0 } ? ctx.TargetRefs[0] : p.ActiveCharacterIndex;
        if (slot < 0 || slot >= p.Characters.Count) slot = p.ActiveCharacterIndex;

        var ch = p.Characters[slot];
        if (ch.ArtifactCardId is { } oldArtId)
        {
            RemoveArtifactStatusByCardId(ctx, slot, oldArtId);
            // Fire OnCardDiscarded for The Boar Princess!
            var dCtx = new TriggerContext
            {
                Hook = TriggerHook.OnCardDiscarded,
                State = ctx.State, EmittedEvents = ctx.EmittedEvents,
                CommandSeq = ctx.CommandSeq, TimestampUtc = ctx.TimestampUtc,
                Player = ctx.Player, DiscardReason = "equipment_replaced",
                Combat = ctx.Combat, Triggers = ctx.Triggers, RuleProvider = ctx.RuleProvider, Rng = ctx.Rng
            };
            ctx.Triggers.Fire(dCtx);
            ctx.State = dCtx.State;
        }

        p = ctx.State.GetPlayer(ctx.Player);
        var chars = p.Characters.ToList();
        chars[slot] = chars[slot] with { ArtifactCardId = artifactCardId };
        ctx.State = ctx.State.WithPlayer(p with { Characters = chars });
        ctx.AddCharacterStatus(slot, statusKey, counter, artifactCardId);
    }

    private static void EquipTechnique(RuleExecutionContext ctx, int techCardId, int usages)
    {
        var p = ctx.State.GetPlayer(ctx.Player);
        var slot = ctx.TargetRefs is { Count: > 0 } ? ctx.TargetRefs[0] : p.ActiveCharacterIndex;
        if (slot < 0 || slot >= p.Characters.Count) slot = p.ActiveCharacterIndex;

        var chars = p.Characters.ToList();
        if (chars[slot].TechniqueCardId.HasValue)
        {
            var dCtx = new TriggerContext
            {
                Hook = TriggerHook.OnCardDiscarded,
                State = ctx.State, EmittedEvents = ctx.EmittedEvents,
                CommandSeq = ctx.CommandSeq, TimestampUtc = ctx.TimestampUtc,
                Player = ctx.Player, DiscardReason = "equipment_replaced",
                Combat = ctx.Combat, Triggers = ctx.Triggers, RuleProvider = ctx.RuleProvider, Rng = ctx.Rng
            };
            ctx.Triggers.Fire(dCtx);
            ctx.State = dCtx.State;
            p = ctx.State.GetPlayer(ctx.Player);
            chars = p.Characters.ToList();
        }

        chars[slot] = chars[slot] with { TechniqueCardId = techCardId, TechniqueUsages = usages };
        ctx.State = ctx.State.WithPlayer(p with { Characters = chars });
    }

    private static void RemoveArtifactStatusByCardId(RuleExecutionContext ctx, int slot, int artCardId)
    {
        var key = artCardId switch
        {
            312004 => MvpCurrentPack.GamblersEarringsStatus,
            312017 => MvpCurrentPack.ShadowOfTheSandKingStatus,
            312019 => MvpCurrentPack.FlowingRingsStatus,
            312021 => MvpCurrentPack.HeartOfKhvarenaStatus,
            312025 => MvpCurrentPack.GoldenTroupesRewardStatus,
            312029 => MvpCurrentPack.GladiatorsTriumphusStatus,
            312030 => MvpCurrentPack.ConductorsTopHatStatus,
            _ => null
        };
        if (key is not null)
        {
            ctx.State = RuleInvariants.RemoveCharacterStatus(ctx.State, ctx.Player, slot, key, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
        }
    }

    private static void DrawSpecificCardFromDeck(RuleExecutionContext ctx, Func<CardInstance, bool> predicate, int addCostReduction = 0)
    {
        var p = ctx.State.GetPlayer(ctx.Player);
        var idx = p.Deck.ToList().FindIndex(c => predicate(c));
        if (idx < 0) return;

        var deck = p.Deck.ToList();
        var card = deck[idx];
        deck.RemoveAt(idx);
        if (addCostReduction > 0)
        {
            card = card with { CostReduction = card.CostReduction + addCostReduction };
        }
        ctx.State = ctx.State.WithPlayer(p with { Deck = deck });
        ctx.State = RuleInvariants.AddCardToHand(ctx.State, ctx.Player, card, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, out _);
    }

    private static int? GetReplaceSlot(RuleExecutionContext ctx) =>
        ctx.TargetRefs is { Count: > 0 } ? ctx.TargetRefs[0] : null;
}
