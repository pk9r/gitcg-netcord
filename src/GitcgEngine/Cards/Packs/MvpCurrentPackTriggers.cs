using GitcgEngine.Cards.Handlers;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;

namespace GitcgEngine.Cards.Packs;

/// <summary>
/// TriggerBus registrations for the current card pack matching HoYoLAB live data and piovium/genius-invokation (AGPL-3.0-or-later).
/// Every cost-reduction trigger respects <see cref="TriggerContext.IsDryRun"/> so UI cost previews
/// never mutate state or consume once-per-round flags.
/// </summary>
internal static class MvpCurrentPackTriggers
{
    public static void Register(CardDefinitionRegistry r)
    {
        r.RegisterTrigger(bus =>
        {
            RegisterDiceCostTriggers(bus);
            RegisterSwitchTriggers(bus);
            RegisterDamageModifiers(bus);
            RegisterReactionTriggers(bus);
            RegisterSkillAndCardLifecycleTriggers(bus);
            RegisterRoundAndEndPhaseTriggers(bus);
            RegisterPassiveAndEquipmentTriggers(bus);
        });
    }

    private static void RegisterDiceCostTriggers(TriggerBus bus)
    {
        // Fish and Chips (333013) -> each ally's next Skill this Round spends 1 less die
        bus.Register(TriggerHook.OnBeforeDiceSpend, MvpCurrentPack.FishAndChipsStatus, ctx =>
        {
            if (ctx.SpendKind != DiceSpendKind.Skill || !ctx.Player.HasValue || !ctx.CharacterSlotIndex.HasValue) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            var slot = ctx.CharacterSlotIndex.Value;
            if (!p.Characters[slot].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.FishAndChipsStatus)) return;

            ctx.DiceCostReduction += 1;
            if (!ctx.IsDryRun)
            {
                MvpCurrentPack.TryConsumeCharacterStatus(ctx, ctx.Player.Value, slot, MvpCurrentPack.FishAndChipsStatus);
            }
        }, priority: 40);

        // Lakkaberry Pie (333031) -> target char's next 2 Skills this Round spend 2 fewer dice
        bus.Register(TriggerHook.OnBeforeDiceSpend, MvpCurrentPack.LakkaberryPieStatus, ctx =>
        {
            if (ctx.SpendKind != DiceSpendKind.Skill || !ctx.Player.HasValue || !ctx.CharacterSlotIndex.HasValue) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            var slot = ctx.CharacterSlotIndex.Value;
            if (!p.Characters[slot].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.LakkaberryPieStatus)) return;

            ctx.DiceCostReduction += 2;
            if (!ctx.IsDryRun)
            {
                MvpCurrentPack.TryDecrementCharacterStatus(ctx, ctx.Player.Value, slot, MvpCurrentPack.LakkaberryPieStatus, 1);
            }
        }, priority: 41);

        // Northern Smoked Chicken (333004) -> target char's next Normal Attack costs 1 less Unaligned die
        bus.Register(TriggerHook.OnBeforeDiceSpend, MvpCurrentPack.NorthernSmokedChickenStatus, ctx =>
        {
            if (ctx.SpendKind != DiceSpendKind.Skill || ctx.SkillType != SkillType.NormalAttack || !ctx.Player.HasValue || !ctx.CharacterSlotIndex.HasValue) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            var slot = ctx.CharacterSlotIndex.Value;
            if (!p.Characters[slot].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.NorthernSmokedChickenStatus)) return;

            ctx.UnalignedReduction += 1;
            if (!ctx.IsDryRun)
            {
                MvpCurrentPack.TryConsumeCharacterStatus(ctx, ctx.Player.Value, slot, MvpCurrentPack.NorthernSmokedChickenStatus);
            }
        }, priority: 42);

        // Sethos Twilight Meditation -> NA costs 1 less Unaligned die
        bus.Register(TriggerHook.OnBeforeDiceSpend, MvpCurrentPack.TwilightMeditationStatus, ctx =>
        {
            if (ctx.SpendKind != DiceSpendKind.Skill || ctx.SkillType != SkillType.NormalAttack || !ctx.Player.HasValue || !ctx.CharacterSlotIndex.HasValue) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            if (!p.Characters[ctx.CharacterSlotIndex.Value].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.TwilightMeditationStatus)) return;

            ctx.UnalignedReduction += 1;
        }, priority: 43);

        // Linnea Master Adventurer (216141) -> Capture Protocol spends 2 fewer Unaligned dice (Once per Round)
        bus.Register(TriggerHook.OnBeforeDiceSpend, MvpCurrentPack.MasterAdventurerStatus, ctx =>
        {
            if (ctx.SpendKind != DiceSpendKind.Skill || ctx.SkillType != SkillType.NormalAttack || !ctx.Player.HasValue || !ctx.CharacterSlotIndex.HasValue) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            var ch = p.Characters[ctx.CharacterSlotIndex.Value];
            if (ch.CardId != 1614 || ch.TalentCardId != 216141 || p.HasUsedThisRound(MvpCurrentPack.KeyLinneaTalent)) return;

            ctx.UnalignedReduction += 2;
            if (!ctx.IsDryRun)
            {
                ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, ctx.Player.Value, MvpCurrentPack.KeyLinneaTalent);
            }
        }, priority: 44);

        // Chinju Forest (321012) -> uses CanChargedThisAction captured before action start (Usage 4)
        bus.Register(TriggerHook.OnBeforeDiceSpend, MvpCurrentPack.ChinjuForestSupport, ctx =>
        {
            if (ctx.SpendKind != DiceSpendKind.Skill || ctx.SkillType != SkillType.NormalAttack || !ctx.Player.HasValue) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            if (!p.Supports.Any(s => s.SupportKey == MvpCurrentPack.ChinjuForestSupport)) return;
            // Fallback to live parity only when CanChargedThisAction was never captured (e.g. direct test setup)
            var isCharged = ctx.State.LastAcceptedCommandSequence == 0
                ? p.Dice.Count % 2 == 0
                : p.CanChargedThisAction;
            if (!isCharged) return;

            ctx.UnalignedReduction += 1;
            if (!ctx.IsDryRun)
            {
                MvpCurrentPack.TryDecrementSupportUsage(ctx, ctx.Player.Value, MvpCurrentPack.ChinjuForestSupport, 1);
            }
        }, priority: 45);

        // Gladiator's Triumphus (312029) -> NA spends 1 less die if Hand <= 2 (Once per Round)
        bus.Register(TriggerHook.OnBeforeDiceSpend, MvpCurrentPack.GladiatorsTriumphusStatus, ctx =>
        {
            if (ctx.SpendKind != DiceSpendKind.Skill || ctx.SkillType != SkillType.NormalAttack || !ctx.Player.HasValue || !ctx.CharacterSlotIndex.HasValue) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            if (!p.Characters[ctx.CharacterSlotIndex.Value].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.GladiatorsTriumphusStatus)) return;
            if (p.Hand.Count > 2 || p.HasUsedThisRound(MvpCurrentPack.KeyGladiatorsTriumphus)) return;

            ctx.DiceCostReduction += 1;
            if (!ctx.IsDryRun)
            {
                ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, ctx.Player.Value, MvpCurrentPack.KeyGladiatorsTriumphus);
            }
        }, priority: 46);

        // Stormterror's Lair (321015) -> Talent card or Skill with original cost >= 4 spends 1 less die (Once per Round, Usage 3)
        bus.Register(TriggerHook.OnBeforeDiceSpend, MvpCurrentPack.StormterrorsLairSupport, ctx =>
        {
            if (!ctx.Player.HasValue) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            if (!p.Supports.Any(s => s.SupportKey == MvpCurrentPack.StormterrorsLairSupport)) return;
            if (p.HasUsedThisRound(MvpCurrentPack.KeyStormterrorsLair)) return;

            var currentCost = Math.Max(0, ctx.OriginalDiceCost - ctx.DiceCostReduction - ctx.UnalignedReduction);
            var applies =
                (ctx.SpendKind == DiceSpendKind.Card && ctx.CardType == ActionCardType.Talent) ||
                (ctx.SpendKind == DiceSpendKind.Skill && currentCost >= 4);
            if (!applies) return;

            ctx.DiceCostReduction += 1;
            if (!ctx.IsDryRun)
            {
                ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, ctx.Player.Value, MvpCurrentPack.KeyStormterrorsLair);
                MvpCurrentPack.TryDecrementSupportUsage(ctx, ctx.Player.Value, MvpCurrentPack.StormterrorsLairSupport, 1);
            }
        }, priority: 47);

        // Golden Troupe's Reward (312025) -> consume Recompense points on Talent or Elemental Skill
        bus.Register(TriggerHook.OnBeforeDiceSpend, MvpCurrentPack.GoldenTroupesRewardStatus, ctx =>
        {
            if (!ctx.Player.HasValue || !ctx.CharacterSlotIndex.HasValue) return;
            var applies =
                (ctx.SpendKind == DiceSpendKind.Skill && ctx.SkillType == SkillType.ElementalSkill) ||
                (ctx.SpendKind == DiceSpendKind.Card && ctx.CardType == ActionCardType.Talent);
            if (!applies) return;

            var p = ctx.State.GetPlayer(ctx.Player.Value);
            var status = p.Characters[ctx.CharacterSlotIndex.Value].EffectiveStatuses
                .FirstOrDefault(s => s.StatusKey == MvpCurrentPack.GoldenTroupesRewardStatus);
            var recompense = status?.Counter?.Value ?? 0;
            if (recompense <= 0) return;

            var currentCost = Math.Max(0, ctx.OriginalDiceCost - ctx.DiceCostReduction - ctx.UnalignedReduction);
            var deduced = Math.Min(recompense, currentCost);
            if (deduced <= 0) return;

            ctx.DiceCostReduction += deduced;
            if (!ctx.IsDryRun)
            {
                ctx.State = RuleInvariants.AddOrRefreshCharacterStatus(
                    ctx.State, ctx.Player.Value, ctx.CharacterSlotIndex.Value, 312025,
                    MvpCurrentPack.GoldenTroupesRewardStatus, new CounterState(CounterKind.Stack, recompense - deduced),
                    ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
            }
        }, priority: 48);

        // Conductor's Top Hat discount -> next Skill or Talent costs 1 less die
        bus.Register(TriggerHook.OnBeforeDiceSpend, MvpCurrentPack.ConductorsDiscountStatus, ctx =>
        {
            if (!ctx.Player.HasValue) return;
            var applies = ctx.SpendKind == DiceSpendKind.Skill || (ctx.SpendKind == DiceSpendKind.Card && ctx.CardType == ActionCardType.Talent);
            if (!applies) return;
            if (!ctx.State.GetPlayer(ctx.Player.Value).TeamStatuses.Any(s => s.StatusKey == MvpCurrentPack.ConductorsDiscountStatus)) return;

            ctx.DiceCostReduction += 1;
            if (!ctx.IsDryRun)
            {
                MvpCurrentPack.TryConsumeTeamStatus(ctx, ctx.Player.Value, MvpCurrentPack.ConductorsDiscountStatus);
            }
        }, priority: 49);

        // Lyresong (332024) -> next Artifact card played this round spends 1 (or 2) fewer dice
        bus.Register(TriggerHook.OnBeforeDiceSpend, MvpCurrentPack.LyresongDiscountStatus, ctx =>
        {
            if (ctx.SpendKind != DiceSpendKind.Card || ctx.CardType != ActionCardType.Artifact || !ctx.Player.HasValue) return;
            var status = ctx.State.GetPlayer(ctx.Player.Value).TeamStatuses
                .FirstOrDefault(s => s.StatusKey == MvpCurrentPack.LyresongDiscountStatus);
            if (status is null) return;

            ctx.DiceCostReduction += status.Counter?.Value ?? 1;
            if (!ctx.IsDryRun)
            {
                MvpCurrentPack.TryConsumeTeamStatus(ctx, ctx.Player.Value, MvpCurrentPack.LyresongDiscountStatus);
            }
        }, priority: 50);
    }

    private static void RegisterSwitchTriggers(TriggerBus bus)
    {
        // Leave It to Me! (332006) -> next switch is Fast Action
        bus.Register(TriggerHook.OnBeforeSwitch, MvpCurrentPack.LeaveItToMeStatus, ctx =>
        {
            if (!ctx.Player.HasValue) return;
            if (!ctx.State.GetPlayer(ctx.Player.Value).TeamStatuses.Any(s => s.StatusKey == MvpCurrentPack.LeaveItToMeStatus)) return;
            ctx.IsFastAction = true;
            if (!ctx.IsDryRun)
            {
                MvpCurrentPack.TryConsumeTeamStatus(ctx, ctx.Player.Value, MvpCurrentPack.LeaveItToMeStatus);
            }
        }, priority: 50);

        // Changing Shifts (332002) -> next switch costs 1 less die
        bus.Register(TriggerHook.OnBeforeSwitch, MvpCurrentPack.ChangingShiftsStatus, ctx =>
        {
            if (!ctx.Player.HasValue) return;
            if (!ctx.State.GetPlayer(ctx.Player.Value).TeamStatuses.Any(s => s.StatusKey == MvpCurrentPack.ChangingShiftsStatus)) return;
            ctx.DiceCostReduction += 1;
            if (!ctx.IsDryRun)
            {
                MvpCurrentPack.TryConsumeTeamStatus(ctx, ctx.Player.Value, MvpCurrentPack.ChangingShiftsStatus);
            }
        }, priority: 60);

        // Sing Your Heart Out (333027) -> next 2 switches cost 1 less die
        bus.Register(TriggerHook.OnBeforeSwitch, MvpCurrentPack.SingYourHeartOutStatus, ctx =>
        {
            if (!ctx.Player.HasValue) return;
            if (!ctx.State.GetPlayer(ctx.Player.Value).TeamStatuses.Any(s => s.StatusKey == MvpCurrentPack.SingYourHeartOutStatus)) return;
            ctx.DiceCostReduction += 1;
            if (!ctx.IsDryRun)
            {
                MvpCurrentPack.TryDecrementTeamStatus(ctx, ctx.Player.Value, MvpCurrentPack.SingYourHeartOutStatus, 1);
            }
        }, priority: 61);

        // Conductor's Top Hat (312030) -> After switching to attached char (requires hand > 0): discard current highest-cost card, convert 2 dice to Omni, -1 die next Skill/Talent (Once/Round)
        bus.Register(TriggerHook.OnAfterSwitch, MvpCurrentPack.ConductorsTopHatStatus, ctx =>
        {
            if (!ctx.Player.HasValue || !ctx.TargetCharacterSlotIndex.HasValue) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            var slot = ctx.TargetCharacterSlotIndex.Value;
            if (!p.Characters[slot].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.ConductorsTopHatStatus)) return;
            if (p.HasUsedThisRound(MvpCurrentPack.KeyConductorsTopHat)) return;
            if (p.Hand.Count == 0) return;

            var highest = MvpCurrentPack.FindHighestCostHandCard(p, ctx.RuleProvider, useCurrentCost: true);
            if (highest is not null)
            {
                var hand = p.Hand.ToList();
                var discard = p.DiscardPile.ToList();
                hand.RemoveAll(c => c.InstanceId == highest.InstanceId);
                discard.Add(highest);
                ctx.State = ctx.State.WithPlayer(p with { Hand = hand, DiscardPile = discard });
                ctx.Emit(seq => new CardDiscardedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, ctx.Player, highest.InstanceId, highest.CardId, "conductors_top_hat", ctx.TimestampUtc));

                var dCtx = new TriggerContext
                {
                    Hook = TriggerHook.OnCardDiscarded, State = ctx.State, EmittedEvents = ctx.EmittedEvents,
                    CommandSeq = ctx.CommandSeq, TimestampUtc = ctx.TimestampUtc, Player = ctx.Player,
                    DiscardedCard = highest, DiscardReason = "conductors_top_hat",
                    Combat = ctx.Combat, Triggers = ctx.Triggers, RuleProvider = ctx.RuleProvider, Rng = ctx.Rng
                };
                ctx.Triggers?.Fire(dCtx);
                ctx.State = dCtx.State;
            }

            MvpCurrentPack.ConvertDiceToOmni(ctx, ctx.Player.Value, 2);
            ctx.State = RuleInvariants.AddOrRefreshTeamStatus(
                ctx.State, ctx.Player.Value, 312030, MvpCurrentPack.ConductorsDiscountStatus,
                new CounterState(CounterKind.DurationRounds, 1), 1, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, addValue: false);
            ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, ctx.Player.Value, MvpCurrentPack.KeyConductorsTopHat);
        }, priority: 50);

        // Overloaded: Pursuing Fire -> increment switchCount on opponent switch; triggers on owner's next beforeAction when >= 3 (matches piovium)
        bus.Register(TriggerHook.OnAfterSwitch, MvpCurrentPack.OverloadPursuingSupport, ctx =>
        {
            if (!ctx.Player.HasValue) return;
            var owner = ctx.Player.Value.Opponent();
            var ownerState = ctx.State.GetPlayer(owner);
            if (!ownerState.Supports.Any(s => s.SupportKey == MvpCurrentPack.OverloadPursuingSupport)) return;

            var existing = ownerState.TeamStatuses.FirstOrDefault(s => s.StatusKey == MvpCurrentPack.OverloadPursuingCountStatus);
            var next = (existing?.Counter?.Value ?? 0) + 1;
            ctx.State = RuleInvariants.AddOrRefreshTeamStatus(
                ctx.State, owner, MvpCurrentPack.OverloadedPursuingFireCardId, MvpCurrentPack.OverloadPursuingCountStatus,
                new CounterState(CounterKind.Stack, next), 99, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, addValue: false);
        }, priority: 69);

        // Overloaded: Thunderstrike -> after opponent switches, deal 1..2 Piercing DMG (increments per round up to 2, resets to 1 at End Phase)
        bus.Register(TriggerHook.OnAfterSwitch, MvpCurrentPack.OverloadThunderSupport, ctx =>
        {
            if (!ctx.Player.HasValue || ctx.Combat is null || ctx.Triggers is null) return;
            var owner = ctx.Player.Value.Opponent();
            var ownerState = ctx.State.GetPlayer(owner);
            if (!ownerState.Supports.Any(s => s.SupportKey == MvpCurrentPack.OverloadThunderSupport)) return;

            var existing = ownerState.TeamStatuses.FirstOrDefault(s => s.StatusKey == MvpCurrentPack.OverloadThunderBonusStatus);
            var dmg = Math.Clamp(existing?.Counter?.Value ?? 1, 1, 2);
            var oppActive = ctx.State.GetPlayer(ctx.Player.Value).ActiveCharacterIndex;
            ctx.State = ctx.Combat.DealDamage(
                ctx.State,
                new DamageRequest(owner, ctx.Player.Value, oppActive, ElementType.Physical, dmg, IsPiercing: true, SourceCardId: MvpCurrentPack.OverloadedThunderstrikeCardId),
                ctx.Triggers, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
            var nextDmg = Math.Min(2, dmg + 1);
            ctx.State = RuleInvariants.AddOrRefreshTeamStatus(
                ctx.State, owner, MvpCurrentPack.OverloadedThunderstrikeCardId, MvpCurrentPack.OverloadThunderBonusStatus,
                new CounterState(CounterKind.Stack, nextDmg), 2, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, addValue: false);
        }, priority: 70);
    }

    private static void RegisterDamageModifiers(TriggerBus bus)
    {
        // Chonghua's Frost Field -> Sword/Claymore/Polearm allies convert Physical DMG to Cryo DMG (modifyDamage0)
        bus.Register(TriggerHook.OnConvertDamageElement, MvpCurrentPack.ChonghuaFrostFieldStatus, ctx =>
        {
            if (!ctx.Player.HasValue || ctx.Element != ElementType.Physical || ctx.IsSummonDamage) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            if (!p.TeamStatuses.Any(s => s.StatusKey == MvpCurrentPack.ChonghuaFrostFieldStatus)) return;
            if (p.ActiveCharacterIndex < 0) return;
            var tags = ctx.RuleProvider?.GetCharacterTags(p.Characters[p.ActiveCharacterIndex].CardId) ?? [];
            if (tags.Contains("sword") || tags.Contains("claymore") || tags.Contains("polearm"))
            {
                ctx.ConvertPhysicalToElement = true;
                ctx.ConvertedElement = ElementType.Cryo;
            }
        }, priority: 20);

        // Varka Infusion -> Sturm und Drang infused element (modifyDamage0)
        bus.Register(TriggerHook.OnConvertDamageElement, MvpCurrentPack.SturmUndDrangStatus, ctx =>
        {
            if (!ctx.Player.HasValue || ctx.Element != ElementType.Physical || ctx.IsSummonDamage) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            if (p.ActiveCharacterIndex < 0) return;
            var ch = p.Characters[p.ActiveCharacterIndex];
            if (ch.CardId == 1517 && ch.InfusedElement.HasValue && ch.EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.SturmUndDrangStatus))
            {
                ctx.ConvertPhysicalToElement = true;
                ctx.ConvertedElement = ch.InfusedElement.Value;
            }
        }, priority: 21);

        // Sethos Twilight Meditation -> NA Phys converted to Electro (modifyDamage0), +1 DMG (modifyDamage1)
        bus.Register(TriggerHook.OnConvertDamageElement, MvpCurrentPack.TwilightMeditationStatus, ctx =>
        {
            if (!ctx.Player.HasValue || ctx.SkillType != SkillType.NormalAttack) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            if (p.ActiveCharacterIndex < 0) return;
            if (!p.Characters[p.ActiveCharacterIndex].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.TwilightMeditationStatus)) return;

            ctx.ConvertPhysicalToElement = true;
            ctx.ConvertedElement = ElementType.Electro;
        }, priority: 22);

        // Furina Center of Attention (112116) -> NA Physical converted to Hydro;
        // Ousia (1211) heals all alive standby allies 1 HP; Pneuma (1212) gains +2 DMG (self-piercing runs in NA skill handler).
        // Ported from piovium/genius-invokation characters/hydro/furina.gts (AGPL-3.0-or-later).
        bus.Register(TriggerHook.OnConvertDamageElement, MvpCurrentPack.CenterOfAttentionStatus, ctx =>
        {
            if (!ctx.Player.HasValue || ctx.SkillType != SkillType.NormalAttack || ctx.Element != ElementType.Physical || ctx.IsSummonDamage) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            if (p.ActiveCharacterIndex < 0) return;
            if (!p.Characters[p.ActiveCharacterIndex].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.CenterOfAttentionStatus)) return;

            ctx.ConvertPhysicalToElement = true;
            ctx.ConvertedElement = ElementType.Hydro;
        }, priority: 23);

        bus.Register(TriggerHook.OnModifyOutgoingDamage, MvpCurrentPack.CenterOfAttentionStatus, ctx =>
        {
            if (!ctx.Player.HasValue || !ctx.IsSkillAction || ctx.SkillType != SkillType.NormalAttack || ctx.IsSummonDamage) return;
            var pid = ctx.Player.Value;
            var p = ctx.State.GetPlayer(pid);
            var activeSlot = p.ActiveCharacterIndex;
            if (activeSlot < 0) return;
            var ch = p.Characters[activeSlot];
            if (!MvpCurrentPack.TryDecrementCharacterStatus(ctx, pid, activeSlot, MvpCurrentPack.CenterOfAttentionStatus, 1)) return;

            if (ch.CardId == 1211 && ctx.Combat is not null)
            {
                for (var slot = 0; slot < p.Characters.Count; slot++)
                {
                    if (slot != activeSlot && !ctx.State.GetPlayer(pid).Characters[slot].IsDefeated)
                    {
                        ctx.State = ctx.Combat.HealCharacter(ctx.State, pid, slot, 1, pid, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, triggers: ctx.Triggers, ruleProvider: ctx.RuleProvider);
                    }
                }
            }
            else if (ch.CardId == 1212)
            {
                ctx.DamageModifier += 2;
            }
        }, priority: 33);

        bus.Register(TriggerHook.OnModifyOutgoingDamage, MvpCurrentPack.TwilightMeditationStatus, ctx =>
        {
            if (!ctx.Player.HasValue || ctx.SkillType != SkillType.NormalAttack) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            if (p.ActiveCharacterIndex < 0) return;
            if (!p.Characters[p.ActiveCharacterIndex].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.TwilightMeditationStatus)) return;

            ctx.DamageModifier += 1;
        }, priority: 22);

        // Mavuika Crucible of Death and Life -> all allies' Normal Attacks deal +1 DMG (consumes 1 Usage!)
        bus.Register(TriggerHook.OnModifyOutgoingDamage, MvpCurrentPack.CrucibleOfDeathAndLifeStatus, ctx =>
        {
            if (!ctx.Player.HasValue || ctx.SkillType != SkillType.NormalAttack) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            var holderSlot = p.Characters.ToList().FindIndex(c => !c.IsDefeated && c.EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.CrucibleOfDeathAndLifeStatus));
            if (holderSlot >= 0)
            {
                ctx.DamageModifier += 1;
                MvpCurrentPack.TryDecrementCharacterStatus(ctx, ctx.Player.Value, holderSlot, MvpCurrentPack.CrucibleOfDeathAndLifeStatus, 1);
            }
        }, priority: 30);

        // Illuga Nightingale's Song -> +1 Geo DMG (Usage)
        bus.Register(TriggerHook.OnModifyOutgoingDamage, MvpCurrentPack.NightingalesSongStatus, ctx =>
        {
            if (!ctx.Player.HasValue || ctx.Element != ElementType.Geo) return;
            if (MvpCurrentPack.TryDecrementTeamStatus(ctx, ctx.Player.Value, MvpCurrentPack.NightingalesSongStatus, 1))
            {
                ctx.DamageModifier += 1;
            }
        }, priority: 31);

        // Linnea Summon DMG Increase -> +1 DMG next time a summon deals DMG
        bus.Register(TriggerHook.OnModifyOutgoingDamage, MvpCurrentPack.SummonDmgIncreaseStatus, ctx =>
        {
            if (!ctx.Player.HasValue || !ctx.IsSummonDamage) return;
            if (MvpCurrentPack.TryDecrementTeamStatus(ctx, ctx.Player.Value, MvpCurrentPack.SummonDmgIncreaseStatus, 1))
            {
                ctx.DamageModifier += 1;
            }
        }, priority: 32);

        // Furina Revelry (112115) -> +1 outgoing DMG (Usage 1, stackable uncapped)
        bus.Register(TriggerHook.OnModifyOutgoingDamage, MvpCurrentPack.RevelryStatus, ctx =>
        {
            if (!ctx.Player.HasValue) return;
            if (MvpCurrentPack.TryDecrementTeamStatus(ctx, ctx.Player.Value, MvpCurrentPack.RevelryStatus, 1))
            {
                ctx.DamageModifier += 1;
            }
        }, priority: 32);

        // Lava Blessing: Turnfire -> if Shield present, +1 Pyro/Geo DMG (3 times per Round)
        bus.Register(TriggerHook.OnModifyOutgoingDamage, MvpCurrentPack.LavaTurnfireSupport, ctx =>
        {
            if (!ctx.Player.HasValue || ctx.Element is not (ElementType.Pyro or ElementType.Geo)) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            if (!p.Supports.Any(s => s.SupportKey == MvpCurrentPack.LavaTurnfireSupport)) return;
            if (!p.TeamStatuses.Any(s => s.StatusKey == CoreStatusKeys.CrystallizeShield)) return;
            if (RuleInvariants.CountUsedThisRound(p, MvpCurrentPack.KeyLavaTurnfirePrefix) >= 3) return;

            ctx.DamageModifier += 1;
            ctx.State = RuleInvariants.MarkUsedThisRoundIndexed(ctx.State, ctx.Player.Value, MvpCurrentPack.KeyLavaTurnfirePrefix, out _);
        }, priority: 33);

        // Varka Talent swirl buffs -> next Anemo DMG +1, next swirled element DMG +1
        bus.Register(TriggerHook.OnModifyOutgoingDamage, MvpCurrentPack.VarkaSwirlBuffAnemoStatus, ctx =>
        {
            if (!ctx.Player.HasValue || ctx.Element != ElementType.Anemo) return;
            if (MvpCurrentPack.TryConsumeTeamStatus(ctx, ctx.Player.Value, MvpCurrentPack.VarkaSwirlBuffAnemoStatus))
            {
                ctx.DamageModifier += 1;
            }
        }, priority: 34);

        bus.Register(TriggerHook.OnModifyOutgoingDamage, MvpCurrentPack.VarkaSwirlBuffElementStatus, ctx =>
        {
            if (!ctx.Player.HasValue || ctx.Reaction != ReactionType.None) return;
            var st = ctx.State.GetPlayer(ctx.Player.Value).TeamStatuses
                .FirstOrDefault(s => s.StatusKey == MvpCurrentPack.VarkaSwirlBuffElementStatus);
            if (st?.Value is int elemVal && (ElementType)elemVal == ctx.Element)
            {
                MvpCurrentPack.TryConsumeTeamStatus(ctx, ctx.Player.Value, MvpCurrentPack.VarkaSwirlBuffElementStatus);
                ctx.DamageModifier += 1;
            }
        }, priority: 35);

        // Lotus Flower Crisp -> reduce incoming non-piercing DMG by 3 (once)
        bus.Register(TriggerHook.OnModifyIncomingDamage, MvpCurrentPack.LotusFlowerCrispStatus, ctx =>
        {
            if (!ctx.TargetPlayer.HasValue || !ctx.TargetCharacterSlotIndex.HasValue || ctx.IsPiercing) return;
            if (MvpCurrentPack.TryConsumeCharacterStatus(ctx, ctx.TargetPlayer.Value, ctx.TargetCharacterSlotIndex.Value, MvpCurrentPack.LotusFlowerCrispStatus))
            {
                ctx.ShieldReduction += 3;
            }
        }, priority: 50);

        // Goldflame Flying Swirl -> reduce incoming non-piercing DMG by 1 (Usage 1, stackable)
        bus.Register(TriggerHook.OnModifyIncomingDamage, MvpCurrentPack.FlyingSwirlStatus, ctx =>
        {
            if (!ctx.TargetPlayer.HasValue || !ctx.TargetCharacterSlotIndex.HasValue || ctx.IsPiercing) return;
            if (MvpCurrentPack.TryDecrementCharacterStatus(ctx, ctx.TargetPlayer.Value, ctx.TargetCharacterSlotIndex.Value, MvpCurrentPack.FlyingSwirlStatus, 1))
            {
                ctx.ShieldReduction += 1;
            }
        }, priority: 51);
    }

    private static void RegisterReactionTriggers(TriggerBus bus)
    {
        // Moonsign Benediction (Columbina 1217 & Linnea 1614) -> convert reactions to Lunar
        bus.Register(TriggerHook.OnReactionOverride, "moonsign_lunar_override", ctx =>
        {
            if (!ctx.Player.HasValue) return;
            var attacker = ctx.State.GetPlayer(ctx.Player.Value);
            var hasColumbina = attacker.Characters.Any(c => c.CardId == 1217 && !c.IsDefeated);
            var hasLinnea = attacker.Characters.Any(c => c.CardId == 1614 && !c.IsDefeated);

            if (attacker.TeamStatuses.Any(s => s.StatusKey == MvpCurrentPack.StreamingSongStatus) &&
                RuleInvariants.CountUsedThisRound(attacker, MvpCurrentPack.KeyStreamingSongDmgPrefix) < 3)
            {
                ctx.DamageModifier += 1;
                ctx.State = RuleInvariants.MarkUsedThisRoundIndexed(ctx.State, ctx.Player.Value, MvpCurrentPack.KeyStreamingSongDmgPrefix, out _);
            }

            if (hasColumbina && ctx.Reaction == ReactionType.ElectroCharged)
            {
                ctx.CustomReactionKey = "lunar_charged";
                ctx.ReplaceDefaultReactionSecondary = true;
                var hasDomain = attacker.TeamStatuses.Any(s => s.StatusKey == MvpCurrentPack.LunarDomainStatus);
                if (hasDomain) ctx.DamageModifier += 2;
            }
            else if (hasColumbina && ctx.Reaction == ReactionType.Bloom)
            {
                ctx.CustomReactionKey = "lunar_bloom";
            }
            else if ((hasColumbina || hasLinnea) && ctx.Reaction == ReactionType.Crystallize &&
                     (ctx.Element == ElementType.Hydro || ctx.AuraElement == ElementType.Hydro))
            {
                ctx.CustomReactionKey = "lunar_crystallize";
            }
        }, priority: 20);

        // Post-reaction triggers (Lunar secondary effects, Columbina bonus, Sethos, Shadow of the Sand King, Streaming Song heal, Varka Talent, Transfiguration)
        bus.Register(TriggerHook.OnAfterReaction, "mvp_after_reaction", ctx =>
        {
            if (!ctx.Player.HasValue) return;
            var attackerId = ctx.Player.Value;
            var attacker = ctx.State.GetPlayer(attackerId);

            // Lunar secondary effects
            if (ctx.CustomReactionKey is "lunar_charged" or "lunar_bloom" or "lunar_crystallize")
            {
                ctx.State = ctx.State.WithPlayer(attacker with { LunarReactionsTriggered = attacker.LunarReactionsTriggered + 1 });
                attacker = ctx.State.GetPlayer(attackerId);
                var hasDomain = attacker.TeamStatuses.Any(s => s.StatusKey == MvpCurrentPack.LunarDomainStatus);

                if (ctx.CustomReactionKey == "lunar_charged")
                {
                    RuleInvariants.TryAddOrRefreshSummon(ctx.State, attackerId, 1217, MvpCurrentPack.ThundercloudSummon,
                        ElementType.Electro, new CounterState(CounterKind.Usage, 1), 99,
                        ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, out var st,
                        triggers: ctx.Triggers, combat: ctx.Combat, ruleProvider: ctx.RuleProvider, rng: ctx.Rng);
                    ctx.State = st;
                    MvpCurrentPack.ApplyElectricShockToRandomHandCard(ctx.State, attackerId.Opponent(), hasDomain ? 3 : 1, ctx.Rng, out st);
                    ctx.State = st;
                }
                else if (ctx.CustomReactionKey == "lunar_bloom")
                {
                    MvpCurrentPack.ApplyCostReductionToRandomHandCard(ctx.State, attackerId, hasDomain ? 3 : 1, ctx.Rng, out var st, ctx.RuleProvider);
                    ctx.State = st;
                }
                else if (ctx.CustomReactionKey == "lunar_crystallize" && ctx.Combat is not null && ctx.Triggers is not null)
                {
                    var exec = CreateExec(ctx, attackerId);
                    var count = hasDomain ? 3 : 1;
                    for (var i = 0; i < count; i++) exec.AddGeneratedCardToHand(MvpCurrentPack.MoondriftHarmonyCardId, "moondrift_harmony");
                    ctx.State = exec.State;
                }

                // Columbina passive bonus 1 DMG (once/round)
                if (attacker.Characters.Any(c => c.CardId == 1217 && !c.IsDefeated) &&
                    !attacker.HasUsedThisRound(MvpCurrentPack.KeyColumbinaMoonsign) &&
                    ctx.Combat is not null && ctx.Triggers is not null && ctx.TargetPlayer.HasValue && ctx.TargetCharacterSlotIndex.HasValue)
                {
                    var bonusElem = ctx.CustomReactionKey switch
                    {
                        "lunar_charged" => ElementType.Electro,
                        "lunar_bloom" => ElementType.Dendro,
                        _ => ElementType.Geo
                    };
                    ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, attackerId, MvpCurrentPack.KeyColumbinaMoonsign);
                    ctx.State = ctx.Combat.DealDamage(ctx.State, new DamageRequest(attackerId, ctx.TargetPlayer.Value, ctx.TargetCharacterSlotIndex.Value, bonusElem, 1, AllowBonusModifiers: false),
                        ctx.Triggers, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                }
            }

            // (Sethos Thunder Convergence is checked in OnAfterSkill to match piovium: only triggers on useSkill with an Electro-related reaction)

            // (Shadow of the Sand King is handled in OnCharacterDamaged to require actual reaction DMG > 0 to enemy)

            // Streaming Song (330015) -> heal most injured ally 1 HP after reaction (max 3 times per Round)
            attacker = ctx.State.GetPlayer(attackerId);
            if (attacker.TeamStatuses.Any(s => s.StatusKey == MvpCurrentPack.StreamingSongStatus) &&
                RuleInvariants.CountUsedThisRound(attacker, MvpCurrentPack.KeyStreamingSongHealPrefix) < 3 &&
                ctx.Combat is not null)
            {
                var injured = RuleInvariants.FindMostInjuredSlot(attacker);
                if (injured >= 0)
                {
                    ctx.State = RuleInvariants.MarkUsedThisRoundIndexed(ctx.State, attackerId, MvpCurrentPack.KeyStreamingSongHealPrefix, out _);
                    ctx.State = ctx.Combat.HealCharacter(ctx.State, attackerId, injured, 1, attackerId, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                }
            }

            // Varka Talent (215171) -> after Swirl while active & equipped (Once/Round)
            attacker = ctx.State.GetPlayer(attackerId);
            if (ctx.Reaction == ReactionType.Swirl && ctx.SwirledElement != ElementType.None &&
                attacker.ActiveCharacterIndex >= 0 &&
                attacker.Characters[attacker.ActiveCharacterIndex].TalentCardId == 215171 &&
                !attacker.HasUsedThisRound(MvpCurrentPack.KeyVarkaTalent))
            {
                ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, attackerId, MvpCurrentPack.KeyVarkaTalent);
                ctx.State = RuleInvariants.AddOrRefreshTeamStatus(ctx.State, attackerId, 215171, MvpCurrentPack.VarkaSwirlBuffAnemoStatus, new CounterState(CounterKind.Usage, 1), 1, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, addValue: false);
                var st = new StatusInstance(ctx.State.NextInstanceId, 215171, MvpCurrentPack.VarkaSwirlBuffElementStatus, new CounterState(CounterKind.Usage, 1), (int)ctx.SwirledElement);
                ctx.State = ctx.State with { NextInstanceId = ctx.State.NextInstanceId + 1 };
                var p2 = ctx.State.GetPlayer(attackerId);
                var tList = p2.TeamStatuses.ToList();
                tList.Add(st);
                ctx.State = ctx.State.WithPlayer(p2 with { TeamStatuses = tList });
            }

            // Elemental Transfiguration: Lava Blessing (331007) -> after Pyro Crystallize: discard & choose Turnfire/Remelting
            attacker = ctx.State.GetPlayer(attackerId);
            var lavaSupport = attacker.Supports.FirstOrDefault(s => s.SupportKey == MvpCurrentPack.LavaBlessingSupport);
            if (lavaSupport is not null &&
                ctx.Reaction == ReactionType.Crystallize &&
                (ctx.Element == ElementType.Pyro || ctx.AuraElement == ElementType.Pyro) &&
                ctx.Combat is not null && ctx.Triggers is not null)
            {
                ctx.State = RuleInvariants.RemoveSupportByInstanceId(ctx.State, attackerId, lavaSupport.InstanceId, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, ctx.Triggers);
                var exec = CreateExec(ctx, attackerId);
                exec.PromptChoice($"lava_choice_{ctx.CommandSeq}", ChoiceKind.CardFromOptions, 1, 1, [1, 2], "lava_blessing_choice");
                ctx.State = exec.State;
            }

            // Elemental Transfiguration: Overload Blessing (331012) -> after Overloaded: discard & choose Pursuing Fire/Thunderstrike
            attacker = ctx.State.GetPlayer(attackerId);
            var ovSupport = attacker.Supports.FirstOrDefault(s => s.SupportKey == MvpCurrentPack.OverloadBlessingSupport);
            if (ovSupport is not null && ctx.Reaction == ReactionType.Overloaded && ctx.Combat is not null && ctx.Triggers is not null)
            {
                ctx.State = RuleInvariants.RemoveSupportByInstanceId(ctx.State, attackerId, ovSupport.InstanceId, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, ctx.Triggers);
                var exec = CreateExec(ctx, attackerId);
                exec.PromptChoice($"overload_choice_{ctx.CommandSeq}", ChoiceKind.CardFromOptions, 1, 1, [1, 2], "overload_blessing_choice");
                ctx.State = exec.State;
            }
        }, priority: 40);
    }

    private static void RegisterSkillAndCardLifecycleTriggers(TriggerBus bus)
    {
        // Sethos passive Black Kite's Enigma -> NA doesn't generate Energy
        bus.Register(TriggerHook.OnBeforeSkill, "sethos_passive_no_energy", ctx =>
        {
            if (!ctx.Player.HasValue || !ctx.CharacterSlotIndex.HasValue || ctx.SkillType != SkillType.NormalAttack) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            if (p.Characters[ctx.CharacterSlotIndex.Value].CardId == 1413)
            {
                ctx.SuppressEnergyGain = true;
            }
        }, priority: 20);

        // After Skill: Mavuika Fighting Spirit, All-Fire Armaments, Razor The Wolf Within, Flowing Rings,
        // Sethos Black Kite + Twilight Meditation, Varka Sturm und Drang, Chang the Ninth, Treasure-Seeking Seelie, Linnea Talent
        bus.Register(TriggerHook.OnAfterSkill, "mvp_after_skill", ctx =>
        {
            if (!ctx.Player.HasValue || !ctx.CharacterSlotIndex.HasValue || ctx.Combat is null || ctx.Triggers is null) return;
            var pid = ctx.Player.Value;
            var slot = ctx.CharacterSlotIndex.Value;
            var p = ctx.State.GetPlayer(pid);
            var ch = p.Characters[slot];
            var opp = pid.Opponent();
            var oppActive = ctx.State.GetPlayer(opp).ActiveCharacterIndex;

            if (ctx.SkillType == SkillType.NormalAttack)
            {
                // Mavuika gains 1 Fighting Spirit on any ally's Normal Attack
                MvpCurrentPack.GainFightingSpirit(ctx, pid, 1);

                // All-Fire Armaments: Ring of Searing Radiance (another ally uses NA -> consume 1 Nightsoul, 1 Pyro DMG)
                p = ctx.State.GetPlayer(pid);
                if (ch.CardId != 1315 && p.TeamStatuses.Any(s => s.StatusKey == MvpCurrentPack.AllFireArmamentsStatus))
                {
                    var mSlot = p.Characters.ToList().FindIndex(c => c.CardId == 1315 && !c.IsDefeated);
                    if (mSlot >= 0)
                    {
                        var exec = CreateExec(ctx, pid);
                        MvpCurrentPack.ConsumeNightsoulPoint(exec, pid, mSlot);
                        exec.DealDamageToOpponentActive(ElementType.Pyro, 1, sourceCardId: 1315);
                        ctx.State = exec.State;
                    }
                }

                // Flowing Rings (312019) -> draw 1 card after NA (Once per Round)
                p = ctx.State.GetPlayer(pid);
                if (p.Characters[slot].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.FlowingRingsStatus) &&
                    !p.HasUsedThisRound(MvpCurrentPack.KeyFlowingRings))
                {
                    ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, pid, MvpCurrentPack.KeyFlowingRings);
                    var exec = CreateExec(ctx, pid);
                    exec.DrawCards(1);
                    ctx.State = exec.State;
                }

                // Sethos Black Kite's Enigma -> consume all Energy, deal Energy+1 Piercing to lowest HP enemy
                p = ctx.State.GetPlayer(pid);
                if (p.Characters[slot].CardId == 1413 && p.Characters[slot].Energy > 0)
                {
                    var consumed = p.Characters[slot].Energy;
                    ctx.State = ctx.Combat.ChangeEnergy(ctx.State, pid, slot, -consumed, "black_kites_enigma", ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                    var lowest = RuleInvariants.FindLowestHpAliveSlot(ctx.State.GetPlayer(opp));
                    if (lowest >= 0)
                    {
                        ctx.State = ctx.Combat.DealDamage(ctx.State, new DamageRequest(pid, opp, lowest, ElementType.Physical, consumed + 1, IsPiercing: true, SourceCardId: 1413),
                            ctx.Triggers, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                    }
                }

                // Sethos Twilight Meditation -> +1 Piercing to lowest HP enemy after NA
                p = ctx.State.GetPlayer(pid);
                if (p.Characters[slot].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.TwilightMeditationStatus))
                {
                    var lowest = RuleInvariants.FindLowestHpAliveSlot(ctx.State.GetPlayer(opp));
                    if (lowest >= 0)
                    {
                        ctx.State = ctx.Combat.DealDamage(ctx.State, new DamageRequest(pid, opp, lowest, ElementType.Physical, 1, IsPiercing: true, SourceCardId: 1413),
                            ctx.Triggers, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                    }
                }

                // Varka Sturm und Drang -> +1 Anemo DMG after NA; after 2 NAs prompt Windbound Execution choice
                p = ctx.State.GetPlayer(pid);
                if (p.Characters[slot].CardId == 1517 && p.Characters[slot].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.SturmUndDrangStatus))
                {
                    ctx.State = ctx.Combat.DealDamage(ctx.State, new DamageRequest(pid, opp, oppActive, ElementType.Anemo, 1, SourceCardId: 1517),
                        ctx.Triggers, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                    ctx.State = RuleInvariants.MarkUsedThisRoundIndexed(ctx.State, pid, "varka_sturm_na", out var countNow);
                    if (countNow >= 2)
                    {
                        // Reset normalAttackCount to 0 (matches piovium)
                        var vp = ctx.State.GetPlayer(pid);
                        var clearedKeys = vp.EffectiveUsedThisRoundKeys.Where(k => !k.StartsWith("varka_sturm_na", StringComparison.Ordinal)).ToArray();
                        ctx.State = ctx.State.WithPlayer(vp with { UsedThisRoundKeys = clearedKeys });
                        var exec = CreateExec(ctx, pid);
                        exec.PromptChoice($"varka_windbound_{ctx.CommandSeq}", ChoiceKind.CardFromOptions, 1, 1, [1, 2], "varka_windbound_choice");
                        ctx.State = exec.State;
                    }
                }

                // Linnea Talent (216141) -> after Capture Protocol
                p = ctx.State.GetPlayer(pid);
                if (p.Characters[slot].CardId == 1614 && p.Characters[slot].TalentCardId == 216141)
                {
                    var exec = CreateExec(ctx, pid);
                    MvpCurrentActions.TriggerLinneaTalentAfterNa(exec, slot);
                    ctx.State = exec.State;
                }
            }

            // Varka NorthwindAvatarInEffect -> after next Skill deal 2 Anemo DMG (Usage 1)
            if (MvpCurrentPack.TryDecrementTeamStatus(ctx, pid, MvpCurrentPack.VarkaNorthwindAvatarStatus, 1))
            {
                oppActive = ctx.State.GetPlayer(opp).ActiveCharacterIndex;
                ctx.State = ctx.Combat.DealDamage(ctx.State, new DamageRequest(pid, opp, oppActive, ElementType.Anemo, 2, SourceCardId: 1517),
                    ctx.Triggers, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, ruleProvider: ctx.RuleProvider);
            }

            // Sethos Thunder Convergence -> after using a Skill that triggered an Electro-related reaction
            var triggeredElectroReaction = ctx.EmittedEvents.Any(e =>
                e.SourceCommandSeq == ctx.CommandSeq &&
                e is ElementalReactionTriggeredEvent rx &&
                rx.PlayerSide == pid &&
                (rx.Reaction is ReactionType.Overloaded or ReactionType.Superconduct or ReactionType.ElectroCharged or ReactionType.Quicken ||
                 rx.TriggerElement == ElementType.Electro || rx.AuraElement == ElementType.Electro));
            if (triggeredElectroReaction)
            {
                p = ctx.State.GetPlayer(pid);
                for (var s = 0; s < p.Characters.Count; s++)
                {
                    if (p.Characters[s].EffectiveStatuses.Any(st => st.StatusKey == MvpCurrentPack.ThunderConvergenceStatus))
                    {
                        ctx.State = ctx.Combat.ChangeEnergy(ctx.State, pid, s, 1, "thunder_convergence", ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                        MvpCurrentPack.TryDecrementCharacterStatus(ctx, pid, s, MvpCurrentPack.ThunderConvergenceStatus, 1);
                    }
                }
            }

            // Razor The Wolf Within -> after NA or ES deal 2 Electro DMG (+1 with Surge of Lightning 214022)
            p = ctx.State.GetPlayer(pid);
            if (ctx.SkillType is SkillType.NormalAttack or SkillType.ElementalSkill &&
                p.Characters[slot].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.TheWolfWithinStatus))
            {
                var bonus = p.Characters[slot].TalentCardId == 214022 ? 1 : 0;
                ctx.State = ctx.Combat.DealDamage(ctx.State, new DamageRequest(pid, opp, oppActive, ElementType.Electro, 2 + bonus, SourceCardId: 1402),
                    ctx.Triggers, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
            }

            // Treasure-Seeking Seelie (323004) -> after ally uses skill, +1 Treasure Clue (at 3 -> discard & draw 3)
            IncrementStackSupport(ctx, pid, MvpCurrentPack.TreasureSeekingSeelieSupport, 3, drawCount: 3);

            // Chang the Ninth (322009) -> after either side uses skill, check if Physical/Piercing/Reaction occurred in this command
            var dealtQualifying = ctx.EmittedEvents.Any(e =>
                e.SourceCommandSeq == ctx.CommandSeq &&
                ((e is DamageCalculatedEvent d && (d.Element == ElementType.Physical || d.IsPiercing)) ||
                 e is ElementalReactionTriggeredEvent));
            if (dealtQualifying)
            {
                IncrementStackSupport(ctx, PlayerId.P1, MvpCurrentPack.ChangTheNinthSupport, 3, drawCount: 2);
                IncrementStackSupport(ctx, PlayerId.P2, MvpCurrentPack.ChangTheNinthSupport, 3, drawCount: 2);
            }
        }, priority: 40);

        // After Card Play: Zeitlind, The Power of Research, Awesome Bro (technique), Mavuika Talent
        bus.Register(TriggerHook.OnAfterCardPlay, "mvp_after_card_play", ctx =>
        {
            if (!ctx.Player.HasValue || ctx.Combat is null || ctx.Triggers is null) return;
            var pid = ctx.Player.Value;
            var opp = pid.Opponent();

            // Zeitlind (322035) on opponent's field
            var oppState = ctx.State.GetPlayer(opp);
            if (oppState.Supports.Any(s => s.SupportKey == MvpCurrentPack.ZeitlindSupport) &&
                RuleInvariants.CountUsedThisRound(oppState, MvpCurrentPack.KeyZeitlindPrefix) < 2 &&
                ctx.CardId.HasValue && MvpCurrentPack.IsCardNotInInitialDeck(oppState, ctx.CardId.Value, null))
            {
                var injured = RuleInvariants.FindMostInjuredSlot(oppState);
                if (injured >= 0)
                {
                    ctx.State = RuleInvariants.MarkUsedThisRoundIndexed(ctx.State, opp, MvpCurrentPack.KeyZeitlindPrefix, out _);
                    ctx.State = ctx.Combat.HealCharacter(ctx.State, opp, injured, 1, opp, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                }
            }

            // The Power of Research (332064) -> card with Current Cost >= 3 -> +1 random basic die (Usage 3)
            var paidCost = ctx.EffectiveDiceCost ?? ctx.OriginalDiceCost;
            if (paidCost >= 3 && MvpCurrentPack.TryDecrementTeamStatus(ctx, pid, MvpCurrentPack.PowerOfResearchStatus, 1))
            {
                var exec = CreateExec(ctx, pid);
                exec.GenerateDice(MvpCurrentPack.PickDistinctBasicDice(1, ctx.Rng));
                ctx.State = exec.State;
            }

            // Awesome, Bro (332050) -> next Technique card played -> +1 Omni
            var isTechnique = ctx.CardId.HasValue &&
                ctx.RuleProvider is CardDefinitionRegistry reg &&
                (reg.GetActionDefinition(ctx.CardId.Value)?.Tags.Contains("technique", StringComparer.OrdinalIgnoreCase) ?? false);
            if (isTechnique)
            {
                if (MvpCurrentPack.TryConsumeTeamStatus(ctx, pid, MvpCurrentPack.AwesomeBroStatus))
                {
                    var exec = CreateExec(ctx, pid);
                    exec.GenerateDice(DiceType.Omni);
                    ctx.State = exec.State;
                }

                // Mavuika Talent (213151) -> recover 1 Nightsoul point once/round after playing Technique card (only if currently in Nightsoul's Blessing)
                var p = ctx.State.GetPlayer(pid);
                var mSlot = p.Characters.ToList().FindIndex(c => c.CardId == 1315 && c.TalentCardId == 213151 && !c.IsDefeated);
                if (mSlot >= 0 && !p.HasUsedThisRound(MvpCurrentPack.KeyMavuikaTalent))
                {
                    var existingNs = p.Characters[mSlot].EffectiveStatuses.FirstOrDefault(s => s.StatusKey == MvpCurrentPack.NightsoulBlessingStatus);
                    if (existingNs is not null)
                    {
                        ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, pid, MvpCurrentPack.KeyMavuikaTalent);
                        var nextNs = Math.Min(2, (existingNs.Counter?.Value ?? 0) + 1);
                        ctx.State = RuleInvariants.AddOrRefreshCharacterStatus(ctx.State, pid, mSlot, 1315, MvpCurrentPack.NightsoulBlessingStatus, new CounterState(CounterKind.Stack, nextNs), ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                    }
                }
            }

            // "Scions of the Canopy" (321024) -> when playing non-initial-deck card with original cost >= Daredevil Count -> +1 random basic die & Daredevil Count +1
            var sp = ctx.State.GetPlayer(pid);
            var scionsIdx = sp.Supports.ToList().FindIndex(s => s.SupportKey == MvpCurrentPack.ScionsOfTheCanopySupport);
            if (scionsIdx >= 0 && ctx.CardId.HasValue && MvpCurrentPack.IsCardNotInInitialDeck(sp, ctx.CardId.Value, null))
            {
                var scions = sp.Supports[scionsIdx];
                var point = scions.Counter?.Value ?? 1;
                if (ctx.OriginalDiceCost >= point)
                {
                    var supports = sp.Supports.ToList();
                    var updated = scions with { Counter = new CounterState(CounterKind.Stack, point + 1) };
                    supports[scionsIdx] = updated;
                    ctx.State = ctx.State.WithPlayer(sp with { Supports = supports });
                    ctx.Emit(seq => new SupportChangedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, pid, "updated", updated, ctx.TimestampUtc));

                    var exec = CreateExec(ctx, pid);
                    exec.GenerateDice(MvpCurrentPack.PickDistinctBasicDice(1, ctx.Rng));
                    ctx.State = exec.State;
                }
            }
        }, priority: 40);
    }

    private static void RegisterRoundAndEndPhaseTriggers(TriggerBus bus)
    {
        // ActionPhaseStart: Elemental Transfiguration auto-deploy (Round 1), Columbina Gravity Interference, Goldflame Ancient Bloodline (even rounds), Other Side of the Frostmoon (Cost Reduction), Varka Windbound
        bus.Register(TriggerHook.OnActionPhaseStart, "mvp_action_phase_start", ctx =>
        {
            foreach (var pid in new[] { PlayerId.P1, PlayerId.P2 })
            {
                if (ctx.State.Round == 1)
                {
                    TryAutoDeployTransfiguration(ctx, pid, 331007, MvpCurrentPack.LavaBlessingSupport, ElementType.Pyro, ElementType.Geo, DiceType.Pyro, DiceType.Geo);
                    TryAutoDeployTransfiguration(ctx, pid, 331012, MvpCurrentPack.OverloadBlessingSupport, ElementType.Pyro, ElementType.Electro, DiceType.Electro, DiceType.Pyro);

                    // Furina passive Arkhe: Seats Sacred and Secular (12115) -> add Seats Sacred and Secular (112113) to hand at Round 1 Action Phase start
                    var fp = ctx.State.GetPlayer(pid);
                    if (fp.Characters.Any(c => !c.IsDefeated && c.CardId is 1211 or 1212) &&
                        !fp.Hand.Any(c => c.CardId.TryGetValue(out var cid) && cid == MvpCurrentPack.SeatsSacredAndSecularCardId))
                    {
                        var execFurina = CreateExec(ctx, pid);
                        execFurina.AddGeneratedCardToHand(MvpCurrentPack.SeatsSacredAndSecularCardId, "seats_sacred_and_secular");
                        ctx.State = execFurina.State;
                    }
                }

                var p = ctx.State.GetPlayer(pid);
                if (ctx.State.Round % 2 == 0)
                {
                    var gSlot = p.Characters.ToList().FindIndex(c => c.CardId == 2306 && !c.IsDefeated);
                    if (gSlot >= 0)
                    {
                        var existing = p.Characters[gSlot].EffectiveStatuses.FirstOrDefault(s => s.StatusKey == MvpCurrentPack.GoldflameStateStatus);
                        var next = (existing?.Counter?.Value ?? 0) + 1;
                        ctx.State = RuleInvariants.AddOrRefreshCharacterStatus(ctx.State, pid, gSlot, 2306, MvpCurrentPack.GoldflameStateStatus, new CounterState(CounterKind.Usage, next), ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                    }
                }

                // Columbina Moonsign Benediction -> ensure Gravity Interference combat status is present at Action Phase start
                p = ctx.State.GetPlayer(pid);
                if (p.Characters.Any(c => c.CardId == 1217 && !c.IsDefeated) &&
                    !p.TeamStatuses.Any(s => s.StatusKey == MvpCurrentPack.GravityInterferenceStatus))
                {
                    ctx.State = RuleInvariants.AddOrRefreshTeamStatus(ctx.State, pid, 1217, MvpCurrentPack.GravityInterferenceStatus,
                        new CounterState(CounterKind.DurationRounds, 1), 1, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, addValue: false);
                }

                p = ctx.State.GetPlayer(pid);
                if (MvpCurrentPack.TryDecrementTeamStatus(ctx, pid, MvpCurrentPack.FlamestriderFullThrottleInEffectStatus, 1))
                {
                    var execFt = CreateExec(ctx, pid);
                    execFt.GenerateDice(DiceType.Omni, DiceType.Omni);
                    ctx.State = execFt.State;
                }

                p = ctx.State.GetPlayer(pid);
                if (p.TeamStatuses.Any(s => s.StatusKey == "the_other_side_of_the_frostmoon"))
                {
                    MvpCurrentPack.ApplyCostReductionToRandomHandCard(ctx.State, pid, 1, ctx.Rng, out var updated, ctx.RuleProvider);
                    ctx.State = updated;
                }

                // Varka Windbound Execution scheduled for start of next round's Action Phase
                p = ctx.State.GetPlayer(pid);
                var pendingVarka = p.TeamStatuses.FirstOrDefault(s => s.StatusKey == MvpCurrentPack.VarkaPendingWindboundStatus);
                if (pendingVarka is not null && ctx.Combat is not null && ctx.Triggers is not null)
                {
                    MvpCurrentPack.TryConsumeTeamStatus(ctx, pid, MvpCurrentPack.VarkaPendingWindboundStatus);
                    var varkaSlot = ctx.State.GetPlayer(pid).Characters.ToList().FindIndex(c => c.CardId == 1517 && !c.IsDefeated);
                    if (varkaSlot >= 0)
                    {
                        var vp = ctx.State.GetPlayer(pid);
                        if (vp.Dice.Count > 0)
                        {
                            ctx.State = ctx.State.WithPlayer(vp with { Dice = vp.Dice.Skip(1).ToArray() });
                        }
                        var exec = CreateExec(ctx, pid);
                        exec.ForceSwitch(pid, varkaSlot);
                        if ((pendingVarka.Value ?? 1) == 1)
                        {
                            exec.DealDamageToOpponentActive(ElementType.Anemo, 6, sourceCardId: 1517);
                        }
                        else
                        {
                            var infused = MvpCurrentPack.ResolveVarkaInfusion(exec.State.GetPlayer(pid), ctx.RuleProvider);
                            var elem = infused ?? ElementType.Physical;
                            exec.DealDamageToOpponentActive(elem, 2, sourceCardId: 1517);
                            exec.DealDamageToOpponentActive(elem, 2, sourceCardId: 1517);
                        }
                        ctx.State = exec.State;
                    }
                }
            }
        }, priority: 30);

        // Before character action: Overloaded Pursuing Fire (switchCount >= 3 -> draw 1 & free auto-play highest-cost hand card), Yae Miko Tenko Thunderbolts (3 Electro DMG)
        bus.Register(TriggerHook.OnBeforeCharacterAction, "overloaded_pursuing_fire_before_action", ctx =>
        {
            if (!ctx.Player.HasValue || ctx.Combat is null || ctx.Triggers is null) return;
            var owner = ctx.Player.Value;
            var ownerState = ctx.State.GetPlayer(owner);
            if (!ownerState.Supports.Any(s => s.SupportKey == MvpCurrentPack.OverloadPursuingSupport)) return;

            var countStatus = ownerState.TeamStatuses.FirstOrDefault(s => s.StatusKey == MvpCurrentPack.OverloadPursuingCountStatus);
            var switchCount = countStatus?.Counter?.Value ?? 0;
            if (switchCount < 3) return;

            var remaining = switchCount - 3;
            if (remaining <= 0)
            {
                ctx.State = RuleInvariants.RemoveTeamStatus(ctx.State, owner, MvpCurrentPack.OverloadPursuingCountStatus, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
            }
            else
            {
                ctx.State = RuleInvariants.AddOrRefreshTeamStatus(
                    ctx.State, owner, MvpCurrentPack.OverloadedPursuingFireCardId, MvpCurrentPack.OverloadPursuingCountStatus,
                    new CounterState(CounterKind.Stack, remaining), 99, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, addValue: false);
            }

            var exec = CreateExec(ctx, owner);
            exec.DrawCards(1);
            var updatedOwner = exec.State.GetPlayer(owner);
            var highest = MvpCurrentPack.FindHighestCostHandCard(updatedOwner, ctx.RuleProvider, useCurrentCost: true);
            if (highest is not null && highest.CardId.TryGetValue(out var hid))
            {
                var hand = updatedOwner.Hand.ToList();
                var discard = updatedOwner.DiscardPile.ToList();
                hand.RemoveAll(c => c.InstanceId == highest.InstanceId);
                var spec = ctx.RuleProvider?.GetActionCard(hid);
                if (spec?.DiscardOnPlay ?? true) discard.Add(highest);
                exec.State = exec.State.WithPlayer(updatedOwner with { Hand = hand, DiscardPile = discard });
                exec.Emit(seq => new CardPlayedEvent(seq, ctx.CommandSeq, exec.State.Round, exec.State.Phase, owner, highest.InstanceId, hid, null, ctx.TimestampUtc));
                spec?.Resolve?.Invoke(exec);
            }
            ctx.State = exec.State;
        }, priority: 18);

        bus.Register(TriggerHook.OnBeforeCharacterAction, "tenko_thunderbolts", ctx =>
        {
            if (!ctx.Player.HasValue || ctx.Combat is null || ctx.Triggers is null) return;
            var pid = ctx.Player.Value;
            if (!MvpCurrentPack.TryDecrementTeamStatus(ctx, pid, MvpCurrentPack.TenkoThunderboltsStatus, 1)) return;
            var opp = pid.Opponent();
            var oppActive = ctx.State.GetPlayer(opp).ActiveCharacterIndex;
            ctx.State = ctx.Combat.DealDamage(ctx.State, new DamageRequest(pid, opp, oppActive, ElementType.Electro, 3, SourceCardId: 1408),
                ctx.Triggers, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
        }, priority: 20);

        // Before Declare End Round: Yae Miko Sesshou Sakura (>=4 usages -> deal 1 Electro, consume 1)
        bus.Register(TriggerHook.OnBeforeDeclareEndRound, "sesshou_sakura_early_end", ctx =>
        {
            if (!ctx.Player.HasValue || ctx.Combat is null || ctx.Triggers is null) return;
            var pid = ctx.Player.Value;
            var p = ctx.State.GetPlayer(pid);
            var idx = p.Summons.ToList().FindIndex(s => s.SummonKey == MvpCurrentPack.SesshouSakuraSummon);
            if (idx < 0 || (p.Summons[idx].Counter?.Value ?? 0) < 4) return;

            var opp = pid.Opponent();
            var oppActive = ctx.State.GetPlayer(opp).ActiveCharacterIndex;
            var sakuraDmg = Math.Clamp(p.Summons[idx].EffectValue ?? 1, 1, 2);
            ctx.State = ctx.Combat.DealDamage(ctx.State, new DamageRequest(pid, opp, oppActive, ElementType.Electro, sakuraDmg, SourceCardId: 1408, IsSummonDamage: true),
                ctx.Triggers, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, ruleProvider: ctx.RuleProvider);

            p = ctx.State.GetPlayer(pid);
            var list = p.Summons.ToList();
            if (idx < list.Count)
            {
                var nextCounter = RuleInvariants.DecrementCounter(list[idx].Counter, CounterKind.Usage, 1);
                if (nextCounter is null)
                    ctx.State = RuleInvariants.RemoveSummonByInstanceId(ctx.State, pid, list[idx].InstanceId, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, ctx.Triggers);
                else
                {
                    list[idx] = list[idx] with { Counter = nextCounter };
                    ctx.State = ctx.State.WithPlayer(p with { Summons = list });
                    ctx.Emit(seq => new SummonChangedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, pid, "updated", list[idx], ctx.TimestampUtc));
                }
            }
        }, priority: 30);

        // After Dice Roll (Simulated mode): Streaming Song (3 Omni), Lava Blessing (2 Pyro + 2 Geo), Overload Blessing (2 Electro + 2 Pyro)
        bus.Register(TriggerHook.OnAfterDiceRoll, "guaranteed_roll_dice", ctx =>
        {
            if (!ctx.Player.HasValue) return;
            var pid = ctx.Player.Value;
            var p = ctx.State.GetPlayer(pid);
            var dice = p.Dice.ToList();
            var writeIdx = 0;

            void Force(DiceType type, int count)
            {
                for (var i = 0; i < count && writeIdx < dice.Count; i++, writeIdx++)
                    dice[writeIdx] = dice[writeIdx] with { Type = type };
            }

            if (p.TeamStatuses.Any(s => s.StatusKey == MvpCurrentPack.StreamingSongStatus))
                Force(DiceType.Omni, 3);
            if (p.Supports.Any(s => s.SupportKey is MvpCurrentPack.LavaBlessingSupport or MvpCurrentPack.LavaTurnfireSupport or MvpCurrentPack.LavaRemeltingSupport))
            { Force(DiceType.Pyro, 2); Force(DiceType.Geo, 2); }
            if (p.Supports.Any(s => s.SupportKey is MvpCurrentPack.OverloadBlessingSupport or MvpCurrentPack.OverloadPursuingSupport or MvpCurrentPack.OverloadThunderSupport))
            { Force(DiceType.Electro, 2); Force(DiceType.Pyro, 2); }

            if (writeIdx > 0)
            {
                ctx.State = ctx.State.WithPlayer(p with { Dice = dice });
            }
        }, priority: 20);

        // End Phase: Columbina Gravity Ripple (1 Hydro, Usage 2), Goldflame State (1 Pyro + 1 Piercing standby, Usage 1), Golden Troupe's Reward (+1 Recompense on standby)
        bus.Register(TriggerHook.OnEndPhase, "mvp_end_phase", ctx =>
        {
            if (ctx.Combat is null || ctx.Triggers is null) return;
            var order = ctx.Player.HasValue ? new[] { ctx.Player.Value, ctx.Player.Value.Opponent() } : new[] { PlayerId.P1, PlayerId.P2 };

            foreach (var pid in order)
            {
                if (ctx.State.Phase == GamePhase.Finished) break;
                var opp = pid.Opponent();

                // Gravity Ripple (Usage 2)
                if (MvpCurrentPack.TryDecrementTeamStatus(ctx, pid, MvpCurrentPack.GravityRippleStatus, 1))
                {
                    var oppActive = ctx.State.GetPlayer(opp).ActiveCharacterIndex;
                    ctx.State = ctx.Combat.DealDamage(ctx.State, new DamageRequest(pid, opp, oppActive, ElementType.Hydro, 1, SourceCardId: 1217),
                        ctx.Triggers, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                }

                // Goldflame State on active character: 1 Piercing standby FIRST, then 1 Pyro active
                var p = ctx.State.GetPlayer(pid);
                var activeSlot = p.ActiveCharacterIndex;
                if (activeSlot >= 0 && MvpCurrentPack.TryDecrementCharacterStatus(ctx, pid, activeSlot, MvpCurrentPack.GoldflameStateStatus, 1))
                {
                    var exec = CreateExec(ctx, pid);
                    exec.DealDamageToOpponentStandby(ElementType.Physical, 1, isPiercing: true)
                        .DealDamageToOpponentActive(ElementType.Pyro, 1, sourceCardId: 2306);
                    ctx.State = exec.State;
                }

                // Lakkaberry Pie expires at end of round (unused charges do NOT carry over)
                p = ctx.State.GetPlayer(pid);
                for (var s = 0; s < p.Characters.Count; s++)
                {
                    if (p.Characters[s].EffectiveStatuses.Any(st => st.StatusKey == MvpCurrentPack.LakkaberryPieStatus))
                    {
                        ctx.State = RuleInvariants.RemoveCharacterStatus(ctx.State, pid, s, MvpCurrentPack.LakkaberryPieStatus, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                    }
                }

                // Overloaded: Thunderstrike resets damageValue back to 1 at round end
                if (ctx.State.GetPlayer(pid).TeamStatuses.Any(st => st.StatusKey == MvpCurrentPack.OverloadThunderBonusStatus))
                {
                    ctx.State = RuleInvariants.RemoveTeamStatus(ctx.State, pid, MvpCurrentPack.OverloadThunderBonusStatus, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                }

                // Golden Troupe's Reward on standby characters (max 2 Recompense)
                p = ctx.State.GetPlayer(pid);
                for (var s = 0; s < p.Characters.Count; s++)
                {
                    if (s == p.ActiveCharacterIndex || p.Characters[s].IsDefeated) continue;
                    var gt = p.Characters[s].EffectiveStatuses.FirstOrDefault(st => st.StatusKey == MvpCurrentPack.GoldenTroupesRewardStatus);
                    if (gt is null) continue;
                    var next = Math.Min(2, (gt.Counter?.Value ?? 0) + 1);
                    ctx.State = RuleInvariants.AddOrRefreshCharacterStatus(ctx.State, pid, s, 312025, MvpCurrentPack.GoldenTroupesRewardStatus, new CounterState(CounterKind.Stack, next), ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                }
            }
        }, priority: 40);
    }

    private static void RegisterPassiveAndEquipmentTriggers(TriggerBus bus)
    {
        // Gambler's Earrings (312004) -> max 3 times per match
        bus.Register(TriggerHook.OnCharacterDefeated, MvpCurrentPack.GamblersEarringsStatus, ctx =>
        {
            if (!ctx.Player.HasValue || ctx.Combat is null || ctx.Triggers is null) return;
            var attacker = ctx.State.GetPlayer(ctx.Player.Value);
            if (attacker.ActiveCharacterIndex < 0 || attacker.GamblersEarringsTriggers >= 3) return;
            if (!attacker.Characters[attacker.ActiveCharacterIndex].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.GamblersEarringsStatus)) return;

            ctx.State = ctx.State.WithPlayer(attacker with { GamblersEarringsTriggers = attacker.GamblersEarringsTriggers + 1 });
            var exec = CreateExec(ctx, ctx.Player.Value);
            exec.GenerateDice(DiceType.Omni, DiceType.Omni);
            ctx.State = exec.State;
        }, priority: 100);

        // Heart of Khvarena's Brilliance (312021) -> draw 1 after taking DMG while active (Once/Round)
        // Azhdaha Stone Facets: Elemental Crystallization -> absorb Cryo/Hydro/Pyro/Electro DMG taken
        // Lava Blessing: Remelting -> when opp takes Pyro/Geo DMG -> +2 Shield (Once/Round)
        bus.Register(TriggerHook.OnCharacterDamaged, "mvp_character_damaged", ctx =>
        {
            if (!ctx.TargetPlayer.HasValue || !ctx.TargetCharacterSlotIndex.HasValue || ctx.Combat is null || ctx.Triggers is null) return;
            var tpid = ctx.TargetPlayer.Value;
            var tslot = ctx.TargetCharacterSlotIndex.Value;
            var tp = ctx.State.GetPlayer(tpid);

            if (tslot == tp.ActiveCharacterIndex &&
                tp.Characters[tslot].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.HeartOfKhvarenaStatus) &&
                !tp.HasUsedThisRound(MvpCurrentPack.KeyHeartOfKhvarena))
            {
                ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, tpid, MvpCurrentPack.KeyHeartOfKhvarena);
                var exec = CreateExec(ctx, tpid);
                exec.DrawCards(1);
                ctx.State = exec.State;
            }

            tp = ctx.State.GetPlayer(tpid);
            var tch = tp.Characters[tslot];
            if (tch.CardId == 2602 &&
                ctx.Element is ElementType.Cryo or ElementType.Hydro or ElementType.Pyro or ElementType.Electro &&
                tch.AbsorbedElement != ctx.Element &&
                tch.EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.StoneFacetsCrystallizationStatus))
            {
                ctx.State = RuleInvariants.RemoveCharacterStatus(ctx.State, tpid, tslot, MvpCurrentPack.StoneFacetsCrystallizationStatus, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                MvpCurrentRoles.AbsorbAzhdahaElement(ctx, tpid, tslot, ctx.Element);
            }

            // Shadow of the Sand King (312017) -> enemy takes reaction DMG (>0) while equipped char is active: draw 1 (Once/Round)
            if (ctx.Player.HasValue && ctx.Player.Value != tpid && ctx.Reaction != ReactionType.None && ctx.FinalDamageDealt > 0)
            {
                var atk = ctx.State.GetPlayer(ctx.Player.Value);
                if (atk.ActiveCharacterIndex >= 0 &&
                    atk.Characters[atk.ActiveCharacterIndex].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.ShadowOfTheSandKingStatus) &&
                    !atk.HasUsedThisRound(MvpCurrentPack.KeyShadowOfSandKing))
                {
                    ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, ctx.Player.Value, MvpCurrentPack.KeyShadowOfSandKing);
                    var exec = CreateExec(ctx, ctx.Player.Value);
                    exec.DrawCards(1);
                    ctx.State = exec.State;
                }
            }

            // Silver Capybara (116140) -> gains +1 ferocity (EffectValue) whenever another ally summon deals DMG (> 0)
            if (ctx.Player.HasValue && ctx.IsSummonDamage && ctx.CardId != MvpCurrentPack.SilverCapybaraCardId && ctx.FinalDamageDealt > 0)
            {
                var owner = ctx.Player.Value;
                var ownerState = ctx.State.GetPlayer(owner);
                var capIdx = ownerState.Summons.ToList().FindIndex(s => s.SummonKey == MvpCurrentPack.SilverCapybaraSummon);
                if (capIdx >= 0)
                {
                    var list = ownerState.Summons.ToList();
                    var cap = list[capIdx];
                    list[capIdx] = cap with { EffectValue = (cap.EffectValue ?? 0) + 1 };
                    ctx.State = ctx.State.WithPlayer(ownerState with { Summons = list });
                    ctx.Emit(seq => new SummonChangedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, owner, "updated", list[capIdx], ctx.TimestampUtc));
                }
            }

            // Furina Universal Revelry (112114) -> when active character takes DMG, gain +1 Revelry (112115)
            if (tslot == tp.ActiveCharacterIndex && tp.TeamStatuses.Any(s => s.StatusKey == MvpCurrentPack.UniversalRevelryStatus))
            {
                ctx.State = RuleInvariants.AddOrRefreshTeamStatus(
                    ctx.State, tpid, 1211, MvpCurrentPack.RevelryStatus,
                    new CounterState(CounterKind.Usage, 1), 99,
                    ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, addValue: true);
            }

            // Lava Blessing: Remelting (303072) -> whenever opponent takes Pyro/Geo DMG (listenTo all, regardless of attacker), gain 2 Shield (Once/Round)
            if (ctx.Element is ElementType.Pyro or ElementType.Geo)
            {
                var owner = tpid.Opponent();
                var ownerState = ctx.State.GetPlayer(owner);
                if (ownerState.Supports.Any(s => s.SupportKey == MvpCurrentPack.LavaRemeltingSupport) &&
                    !ownerState.HasUsedThisRound(MvpCurrentPack.KeyLavaRemelting))
                {
                    ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, owner, MvpCurrentPack.KeyLavaRemelting);
                    ctx.State = RuleInvariants.AddOrRefreshTeamStatus(ctx.State, owner, MvpCurrentPack.LavaBlessingRemeltingCardId,
                        CoreStatusKeys.CrystallizeShield, new CounterState(CounterKind.Stack, 2), 2, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                }
            }
        }, priority: 40);

        // Furina Universal Revelry (112114) -> when active character is healed, gain +1 Revelry (112115)
        bus.Register(TriggerHook.OnCharacterHealed, "furina_universal_revelry_heal", ctx =>
        {
            if (!ctx.TargetPlayer.HasValue || !ctx.TargetCharacterSlotIndex.HasValue) return;
            var tpid = ctx.TargetPlayer.Value;
            var tslot = ctx.TargetCharacterSlotIndex.Value;
            var tp = ctx.State.GetPlayer(tpid);
            if (tslot == tp.ActiveCharacterIndex && tp.TeamStatuses.Any(s => s.StatusKey == MvpCurrentPack.UniversalRevelryStatus))
            {
                ctx.State = RuleInvariants.AddOrRefreshTeamStatus(
                    ctx.State, tpid, 1211, MvpCurrentPack.RevelryStatus,
                    new CounterState(CounterKind.Usage, 1), 99,
                    ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, addValue: true);
            }
        }, priority: 40);

        // "I'd Rather Lose Money Myself..." (332036) -> when opp gains dice -> +1 Omni (if not ended round) else +1 Shield (Usage 3)
        bus.Register(TriggerHook.OnDiceGenerated, MvpCurrentPack.LoseMoneyStatus, ctx =>
        {
            if (!ctx.Player.HasValue || ctx.Combat is null || ctx.Triggers is null) return;
            var owner = ctx.Player.Value.Opponent();
            for (var i = 0; i < ctx.GeneratedDiceCount; i++)
            {
                if (!MvpCurrentPack.TryDecrementTeamStatus(ctx, owner, MvpCurrentPack.LoseMoneyStatus, 1)) break;
                var ownerState = ctx.State.GetPlayer(owner);
                if (!ownerState.HasDeclaredRoundEnd)
                {
                    if (ownerState.Dice.Count < GameConstants.MaxDice)
                    {
                        // Avoid infinite mutual recursion by adding die directly without re-firing OnDiceGenerated
                        var dice = ownerState.Dice.ToList();
                        var die = new DieInstance(ctx.State.NextInstanceId, DiceType.Omni);
                        dice.Add(die);
                        ctx.State = ctx.State with { NextInstanceId = ctx.State.NextInstanceId + 1 };
                        ctx.State = ctx.State.WithPlayer(ownerState with { Dice = RuleInvariants.SortDice(ownerState, dice, ctx.RuleProvider) });
                        ctx.Emit(seq => new DiceRolledEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, owner, [die], ctx.TimestampUtc));
                    }
                }
                else
                {
                    ctx.State = RuleInvariants.AddOrRefreshTeamStatus(ctx.State, owner, 332036, CoreStatusKeys.CrystallizeShield,
                        new CounterState(CounterKind.Stack, 1), 2, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                }
            }
        }, priority: 50);

        // The Boar Princess (332025) -> when Equipment card discarded -> +1 Omni (max 2)
        // Countdown to the Show (332032) -> when discarded -> place lower Countdown on top of deck
        // Flamestrider: Soaring Ascent -> when discarded -> deal 1 Pyro DMG to opp active
        bus.Register(TriggerHook.OnCardDiscarded, "mvp_card_discarded", ctx =>
        {
            if (!ctx.Player.HasValue) return;
            var pid = ctx.Player.Value;
            if (ctx.DiscardReason == "equipment_replaced" && MvpCurrentPack.TryDecrementTeamStatus(ctx, pid, MvpCurrentPack.BoarPrincessStatus, 1))
            {
                var p = ctx.State.GetPlayer(pid);
                if (p.Dice.Count < GameConstants.MaxDice)
                {
                    var dice = p.Dice.ToList();
                    var die = new DieInstance(ctx.State.NextInstanceId, DiceType.Omni);
                    dice.Add(die);
                    ctx.State = ctx.State with { NextInstanceId = ctx.State.NextInstanceId + 1 };
                    ctx.State = ctx.State.WithPlayer(p with { Dice = RuleInvariants.SortDice(p, dice, ctx.RuleProvider) });
                    ctx.Emit(seq => new DiceRolledEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, pid, [die], ctx.TimestampUtc));
                }
            }

            if (ctx.DiscardedCard is { } disc && disc.CardId.TryGetValue(out var cid))
            {
                if (cid == 332032 || cid == MvpCurrentPack.Countdown2CardId)
                {
                    var nextId = cid == 332032 ? MvpCurrentPack.Countdown2CardId : MvpCurrentPack.Countdown1CardId;
                    var p = ctx.State.GetPlayer(pid);
                    var deck = p.Deck.ToList();
                    var card = new CardInstance(ctx.State.NextInstanceId, MaybeKnown<int>.Known(nextId), IsGenerated: true, OriginKey: cid == 332032 ? "countdown_2" : "countdown_1");
                    deck.Insert(0, card);
                    ctx.State = ctx.State with { NextInstanceId = ctx.State.NextInstanceId + 1 };
                    ctx.State = ctx.State.WithPlayer(p with { Deck = deck });
                }
                else if (cid == MvpCurrentPack.FlamestriderSoaringAscentCardId && ctx.Combat is not null && ctx.Triggers is not null)
                {
                    var opp = pid.Opponent();
                    var oppActive = ctx.State.GetPlayer(opp).ActiveCharacterIndex;
                    ctx.State = ctx.Combat.DealDamage(ctx.State, new DamageRequest(pid, opp, oppActive, ElementType.Pyro, 1, SourceCardId: cid),
                        ctx.Triggers, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                }
            }
        }, priority: 50);

        // Illuga passive (1612): Unwithering in Winter -> generated card added to Hand gets Cost Reduction (Once/Round)
        bus.Register(TriggerHook.OnCardAddedToHand, "illuga_passive_cost_red", ctx =>
        {
            if (!ctx.Player.HasValue || ctx.AddedCard is null) return;
            var p = ctx.State.GetPlayer(ctx.Player.Value);
            if (!p.Characters.Any(c => c.CardId == 1612 && !c.IsDefeated)) return;
            if (p.HasUsedThisRound(MvpCurrentPack.KeyIllugaPassive)) return;

            var cid = ctx.AddedCard.CardId.TryGetValue(out var known) ? known : 0;
            if (!MvpCurrentPack.IsCardNotInInitialDeck(p, cid, ctx.AddedCard)) return;
            // Only attach Cost Reduction if card's current dice cost > 0 (matches piovium)
            if (cid > 0 && ctx.RuleProvider is not null)
            {
                var rawCost = ctx.RuleProvider.GetActionCard(cid)?.Cost.TotalDice ?? 0;
                if (rawCost - ctx.AddedCard.CostReduction <= 0) return;
            }

            var hand = p.Hand.ToList();
            var idx = hand.FindIndex(c => c.InstanceId == ctx.AddedCard.InstanceId);
            if (idx >= 0)
            {
                hand[idx] = hand[idx] with { CostReduction = hand[idx].CostReduction + 1 };
                ctx.State = ctx.State.WithPlayer(p with { Hand = hand });
                ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, ctx.Player.Value, MvpCurrentPack.KeyIllugaPassive);
            }
        }, priority: 40);

        // OnSummonCreated: Illuga Nightingale's Song (+1 Usage), Linnea passive (Summon DMG Increase once/round)
        bus.Register(TriggerHook.OnSummonCreated, "mvp_summon_created", ctx =>
        {
            if (ctx.Player.HasValue)
            {
                var p = ctx.State.GetPlayer(ctx.Player.Value);
                if (p.TeamStatuses.Any(s => s.StatusKey == MvpCurrentPack.NightingalesSongStatus))
                {
                    ctx.State = RuleInvariants.AddOrRefreshTeamStatus(ctx.State, ctx.Player.Value, 1612,
                        MvpCurrentPack.NightingalesSongStatus, new CounterState(CounterKind.Usage, 1), 99,
                        ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, addValue: true);
                }
            }

            foreach (var pid in new[] { PlayerId.P1, PlayerId.P2 })
            {
                var lp = ctx.State.GetPlayer(pid);
                if (lp.Characters.Any(c => c.CardId == 1614 && !c.IsDefeated) && !lp.HasUsedThisRound(MvpCurrentPack.KeyLinneaPassive))
                {
                    ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, pid, MvpCurrentPack.KeyLinneaPassive);
                    ctx.State = RuleInvariants.AddOrRefreshTeamStatus(ctx.State, pid, 1614,
                        MvpCurrentPack.SummonDmgIncreaseStatus, new CounterState(CounterKind.Usage, 1), 99,
                        ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, addValue: true);
                }
            }
        }, priority: 40);
    }

    private static void IncrementStackSupport(TriggerContext ctx, PlayerId playerId, string supportKey, int threshold, int drawCount)
    {
        var p = ctx.State.GetPlayer(playerId);
        var idx = p.Supports.ToList().FindIndex(s => s.SupportKey == supportKey);
        if (idx < 0) return;

        var supports = p.Supports.ToList();
        var existing = supports[idx];
        var next = (existing.Counter?.Value ?? 0) + 1;
        if (next >= threshold)
        {
            ctx.State = RuleInvariants.RemoveSupportByInstanceId(ctx.State, playerId, existing.InstanceId, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, ctx.Triggers);
            if (ctx.Combat is not null && ctx.Triggers is not null)
            {
                var exec = CreateExec(ctx, playerId);
                exec.DrawCards(drawCount);
                ctx.State = exec.State;
            }
        }
        else
        {
            var updated = existing with { Counter = new CounterState(CounterKind.Stack, next) };
            supports[idx] = updated;
            ctx.State = ctx.State.WithPlayer(p with { Supports = supports });
            ctx.Emit(seq => new SupportChangedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, playerId, "updated", updated, ctx.TimestampUtc));
        }
    }

    private static void TryAutoDeployTransfiguration(
        TriggerContext ctx,
        PlayerId pid,
        int cardId,
        string supportKey,
        ElementType elemA,
        ElementType elemB,
        DiceType diceA,
        DiceType diceB
    )
    {
        if (ctx.RuleProvider is null) return;
        var p = ctx.State.GetPlayer(pid);
        if (p.Supports.Any(s => s.SupportKey == supportKey)) return;

        // Official GITCG rule: team must include BOTH elements AND NO characters of other elements
        var teamElements = p.Characters
            .Select(c => ctx.RuleProvider.GetCharacterElement(c.CardId))
            .Where(e => e.HasValue && e.Value is not (ElementType.None or ElementType.Physical))
            .Select(e => e!.Value)
            .ToHashSet();
        if (teamElements.Count != 2 || !teamElements.Contains(elemA) || !teamElements.Contains(elemB))
        {
            return;
        }

        // Locate card in Hand (known) -> Deck (known) -> External mode Unknown deck slot (if in InitialDeckActionCardIds)
        CardInstance? pulled = null;
        var hand = p.Hand.ToList();
        var deck = p.Deck.ToList();
        var handIdx = hand.FindIndex(c => c.CardId.TryGetValue(out var cid) && cid == cardId);
        if (handIdx >= 0)
        {
            pulled = hand[handIdx];
            hand.RemoveAt(handIdx);
        }
        else
        {
            var deckIdx = deck.FindIndex(c => c.CardId.TryGetValue(out var cid) && cid == cardId);
            if (deckIdx >= 0)
            {
                pulled = deck[deckIdx];
                deck.RemoveAt(deckIdx);
            }
            else if (p.EffectiveInitialDeckActionCardIds.Contains(cardId))
            {
                var unknownIdx = deck.FindIndex(c => !c.CardId.IsKnown);
                if (unknownIdx >= 0)
                {
                    pulled = deck[unknownIdx] with { CardId = MaybeKnown<int>.Known(cardId) };
                    deck.RemoveAt(unknownIdx);
                    ctx.Emit(seq => new CardRevealedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, pid, pulled.InstanceId, cardId, ctx.TimestampUtc));
                }
            }
        }

        if (pulled is null) return;

        var discard = p.DiscardPile.ToList();
        discard.Add(pulled);
        ctx.State = ctx.State.WithPlayer(p with { Hand = hand, Deck = deck, DiscardPile = discard });
        ctx.Emit(seq => new CardDiscardedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, pid, pulled.InstanceId, pulled.CardId, "elemental_transfiguration", ctx.TimestampUtc));

        RuleInvariants.TryAddSupport(
            ctx.State, pid, cardId, supportKey, null,
            ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, out var afterSupport);
        ctx.State = afterSupport;

        // Convert 4 dice into 2 of diceA and 2 of diceB (preferring non-Omni dice so existing Omni are preserved when possible)
        p = ctx.State.GetPlayer(pid);
        var dice = p.Dice.ToList();
        var targets = new[] { diceA, diceA, diceB, diceB };
        var writableIndices = Enumerable.Range(0, dice.Count)
            .OrderBy(i => dice[i].Type == DiceType.Omni ? 1 : 0)
            .ThenBy(i => i)
            .Take(targets.Length)
            .ToArray();
        for (var k = 0; k < writableIndices.Length; k++)
        {
            var di = writableIndices[k];
            dice[di] = dice[di] with { Type = targets[k] };
        }

        ctx.State = ctx.State.WithPlayer(p with { Dice = RuleInvariants.SortDice(p, dice, ctx.RuleProvider) });
        ctx.Emit(seq => new EffectTriggeredEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, pid, cardId, "on_action_phase_start", $"transfiguration_auto_deploy:{supportKey}", ctx.TimestampUtc));
    }

    private static RuleExecutionContext CreateExec(TriggerContext ctx, PlayerId player) => new()
    {
        State = ctx.State,
        Player = player,
        CommandSeq = ctx.CommandSeq,
        TimestampUtc = ctx.TimestampUtc,
        EmittedEvents = ctx.EmittedEvents,
        Combat = ctx.Combat!,
        Triggers = ctx.Triggers!,
        Rng = ctx.Rng,
        RuleProvider = ctx.RuleProvider
    };
}
