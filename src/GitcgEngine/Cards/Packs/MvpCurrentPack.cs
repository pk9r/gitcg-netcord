using GitcgEngine.Cards.Handlers;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;

namespace GitcgEngine.Cards.Packs;

/// <summary>
/// Clean-room MVP card pack covering all 4 selected tournament meta decks from Issue #110
/// (12 unique characters and 50 unique action cards) under gameVersion "current".
/// Newer-patch cards awaiting live in-game wording verification are marked <c>isEffectVerified: false</c>
/// in embedded JSON metadata while still executing accurate cost/type/baseline handlers.
/// </summary>
public static class MvpCurrentPack
{
    public const string Version = "current";

    public const string LeaveItToMeStatus = "leave_it_to_me";
    public const string ChangingShiftsStatus = "changing_shifts";
    public const string LotusFlowerCrispStatus = "lotus_flower_crisp";
    public const string NorthernSmokedChickenStatus = "northern_smoked_chicken";
    public const string ChonghuaFrostFieldStatus = "chonghua_frost_field";
    public const string ElectroSigilStatus = "electro_sigil";
    public const string GrinMalkinHatSummon = "grin_malkin_hat";
    public const string SesshouSakuraSummon = "sesshou_sakura";
    public const string WolfSoulSummon = "wolf_soul";
    public const string GravityRippleSummon = "gravity_ripple";
    public const string GoldenFlameFormStatus = "golden_flame_form";
    public const string GamblersEarringsStatus = "gamblers_earrings";

    public static CardDefinitionRegistry CreateRegistry()
    {
        var registry = new CardDefinitionRegistry(Version).LoadEmbeddedMetadata(Version);
        RegisterRoleHandlers(registry);
        RegisterActionHandlers(registry);
        RegisterCoreTriggers(registry);
        RegisterChoiceResolvers(registry);
        return registry;
    }

    private static void RegisterRoleHandlers(CardDefinitionRegistry r)
    {
        // 1104 - Chongyun (Cryo)
        r.RegisterRoleHandler(Version, 1104, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0:
                    ctx.DealDamageToOpponentActive(ElementType.Physical, 2);
                    break;
                case 1:
                    ctx.DealDamageToOpponentActive(ElementType.Cryo, 3)
                       .AddTeamStatus(ChonghuaFrostFieldStatus, new CounterState(CounterKind.DurationRounds, 2), maxValue: 2, addValue: false);
                    break;
                case 2:
                    ctx.DealDamageToOpponentActive(ElementType.Cryo, 7);
                    break;
            }
        }));

        // 1217 - Columbina (Hydro) [baseline, isEffectVerified=false]
        r.RegisterRoleHandler(Version, 1217, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: ctx.DealDamageToOpponentActive(ElementType.Hydro, 1); break;
                case 1:
                    ctx.DealDamageToOpponentActive(ElementType.Hydro, 2)
                       .AddSummon(GravityRippleSummon, ElementType.Hydro, new CounterState(CounterKind.Usage, 2), maxCounterValue: 3);
                    break;
                case 2: ctx.DealDamageToOpponentActive(ElementType.Hydro, 4); break;
            }
        }));

        // 1310 - Lyney (Pyro)
        r.RegisterRoleHandler(Version, 1310, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: ctx.DealDamageToOpponentActive(ElementType.Physical, 2); break;
                case 1:
                    ctx.DealDamageToOpponentActive(ElementType.Pyro, 3)
                       .AddSummon(GrinMalkinHatSummon, ElementType.Pyro, new CounterState(CounterKind.Usage, 1), maxCounterValue: 2);
                    break;
                case 2:
                    ctx.DealDamageToOpponentActive(ElementType.Pyro, 4)
                       .AddSummon(GrinMalkinHatSummon, ElementType.Pyro, new CounterState(CounterKind.Usage, 1), maxCounterValue: 2);
                    break;
            }
        }));

        // 1315 - Mavuika (Pyro) [baseline, isEffectVerified=false]
        r.RegisterRoleHandler(Version, 1315, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: ctx.DealDamageToOpponentActive(ElementType.Physical, 2); break;
                case 1:
                    ctx.DealDamageToOpponentActive(ElementType.Pyro, 2)
                       .AddCharacterStatus(ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex, "nightsoul_blessing", new CounterState(CounterKind.Stack, 2))
                       .PromptChoice($"mavuika_pick_{ctx.CommandSeq}", ChoiceKind.CardFromOptions, 1, 1, [1, 2, 3], "mavuika_flamestrider");
                    break;
                case 2: ctx.DealDamageToOpponentActive(ElementType.Pyro, 4); break;
            }
        }));

        // 1402 - Razor (Electro)
        r.RegisterRoleHandler(Version, 1402, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            var activeSlot = ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            switch (skill)
            {
                case 0: ctx.DealDamageToOpponentActive(ElementType.Physical, 2); break;
                case 1:
                    ctx.DealDamageToOpponentActive(ElementType.Electro, 3)
                       .AddCharacterStatus(activeSlot, ElectroSigilStatus, new CounterState(CounterKind.Stack, 1));
                    break;
                case 2:
                    ctx.DealDamageToOpponentActive(ElementType.Electro, 5)
                       .AddSummon(WolfSoulSummon, ElementType.Electro, new CounterState(CounterKind.Usage, 2), maxCounterValue: 2);
                    break;
            }
        }));

        // 1408 - Yae Miko (Electro)
        r.RegisterRoleHandler(Version, 1408, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: ctx.DealDamageToOpponentActive(ElementType.Electro, 1); break;
                case 1:
                    ctx.AddSummon(SesshouSakuraSummon, ElementType.Electro, new CounterState(CounterKind.Usage, 3), maxCounterValue: 6);
                    break;
                case 2:
                    ctx.DealDamageToOpponentActive(ElementType.Electro, 4);
                    break;
            }
        }));

        // 1413 - Sethos (Electro)
        r.RegisterRoleHandler(Version, 1413, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: ctx.DealDamageToOpponentActive(ElementType.Physical, 2); break;
                case 1: ctx.DealDamageToOpponentActive(ElementType.Electro, 3); break;
                case 2: ctx.DealDamageToOpponentActive(ElementType.Electro, 4); break;
            }
        }));

        // 1517 - Varka (Anemo) [baseline, isEffectVerified=false]
        r.RegisterRoleHandler(Version, 1517, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: ctx.DealDamageToOpponentActive(ElementType.Physical, 2); break;
                case 1:
                    ctx.DealDamageToOpponentActive(ElementType.Anemo, 3)
                       .AddTeamStatus("sturm_und_drang", new CounterState(CounterKind.DurationRounds, 2), maxValue: 2, addValue: false);
                    break;
                case 2: ctx.DealDamageToOpponentActive(ElementType.Anemo, 4); break;
            }
        }));

        // 1612 - Illuga (Geo) [baseline, isEffectVerified=false]
        r.RegisterRoleHandler(Version, 1612, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: ctx.DealDamageToOpponentActive(ElementType.Physical, 2); break;
                case 1:
                    ctx.DealDamageToOpponentActive(ElementType.Geo, 2)
                       .AddTeamStatus("lightkeepers_oath", new CounterState(CounterKind.Usage, 2), maxValue: 3);
                    break;
                case 2: ctx.DealDamageToOpponentActive(ElementType.Geo, 4); break;
            }
        }));

        // 1614 - Linnea (Geo) [baseline, isEffectVerified=false]
        r.RegisterRoleHandler(Version, 1614, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: ctx.DealDamageToOpponentActive(ElementType.Physical, 2); break;
                case 1: ctx.DealDamageToOpponentActive(ElementType.Geo, 3); break;
                case 2: ctx.DealDamageToOpponentActive(ElementType.Geo, 4); break;
            }
        }));

        // 2306 - Goldflame Qucusaur Tyrant (Pyro)
        r.RegisterRoleHandler(Version, 2306, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            var activeSlot = ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            switch (skill)
            {
                case 0: ctx.DealDamageToOpponentActive(ElementType.Physical, 2); break;
                case 1: ctx.DealDamageToOpponentActive(ElementType.Pyro, 3); break;
                case 2:
                    ctx.DealDamageToOpponentActive(ElementType.Pyro, 3)
                       .DealDamageToOpponentStandby(ElementType.Physical, 1, isPiercing: true)
                       .AddCharacterStatus(activeSlot, GoldenFlameFormStatus, new CounterState(CounterKind.Stack, 1));
                    break;
            }
        }));

        // 2602 - Azhdaha (Geo)
        r.RegisterRoleHandler(Version, 2602, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: ctx.DealDamageToOpponentActive(ElementType.Physical, 2); break;
                case 1:
                    ctx.DealDamageToOpponentActive(ElementType.Geo, 3)
                       .AddTeamStatus(CoreStatusKeys.CrystallizeShield, new CounterState(CounterKind.Stack, 1), maxValue: 2);
                    break;
                case 2: ctx.DealDamageToOpponentActive(ElementType.Geo, 4); break;
            }
        }));
    }

    private static void RegisterActionHandlers(CardDefinitionRegistry r)
    {
        // Classic verified staples
        r.RegisterActionHandler(Version, 332001, new DelegateActionCardRuleHandler(ctx => ctx.GenerateDice(DiceType.Omni, DiceType.Omni)));
        r.RegisterActionHandler(Version, 332002, new DelegateActionCardRuleHandler(ctx => ctx.AddTeamStatus(ChangingShiftsStatus, new CounterState(CounterKind.Usage, 1), maxValue: 1, addValue: false)));
        r.RegisterActionHandler(Version, 332004, new DelegateActionCardRuleHandler(ctx => ctx.DrawCards(2)));
        r.RegisterActionHandler(Version, 332006, new DelegateActionCardRuleHandler(ctx => ctx.AddTeamStatus(LeaveItToMeStatus, new CounterState(CounterKind.Usage, 1), maxValue: 1, addValue: false)));
        r.RegisterActionHandler(Version, 331301, new DelegateActionCardRuleHandler(ctx => ctx.GenerateDice(DiceType.Pyro)));
        r.RegisterActionHandler(Version, 332019, new DelegateActionCardRuleHandler(ctx => ctx.GenerateDice(DiceType.Omni, DiceType.Omni, DiceType.Omni, DiceType.Omni)));
        r.RegisterActionHandler(Version, 332024, new DelegateActionCardRuleHandler(ctx => ctx.DrawCards(1)));
        r.RegisterActionHandler(Version, 332025, new DelegateActionCardRuleHandler(ctx => ctx.DrawCards(2)));
        r.RegisterActionHandler(Version, 332031, new DelegateActionCardRuleHandler(ctx => ctx.DrawCards(1)));
        r.RegisterActionHandler(Version, 332032, new DelegateActionCardRuleHandler(ctx => ctx.DrawCards(1)));
        r.RegisterActionHandler(Version, 332036, new DelegateActionCardRuleHandler(ctx => ctx.DrawCards(1)));

        // Food cards
        r.RegisterActionHandler(Version, 333003, new DelegateActionCardRuleHandler(ctx =>
        {
            var slot = ctx.TargetRefs is { Count: > 0 } ? ctx.TargetRefs[0] : ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            ctx.AddCharacterStatus(slot, LotusFlowerCrispStatus, new CounterState(CounterKind.DurationRounds, 1));
        }));
        r.RegisterActionHandler(Version, 333004, new DelegateActionCardRuleHandler(ctx =>
        {
            var slot = ctx.TargetRefs is { Count: > 0 } ? ctx.TargetRefs[0] : ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            ctx.AddCharacterStatus(slot, NorthernSmokedChickenStatus, new CounterState(CounterKind.Usage, 1));
        }));
        r.RegisterActionHandler(Version, 333013, new DelegateActionCardRuleHandler(ctx =>
            ctx.AddTeamStatus("fish_and_chips", new CounterState(CounterKind.DurationRounds, 1), maxValue: 1, addValue: false)));
        r.RegisterActionHandler(Version, 333027, new DelegateActionCardRuleHandler(ctx =>
        {
            var slot = ctx.TargetRefs is { Count: > 0 } ? ctx.TargetRefs[0] : ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            ctx.Heal(slot, 2);
        }));
        r.RegisterActionHandler(Version, 333031, new DelegateActionCardRuleHandler(ctx =>
        {
            var slot = ctx.TargetRefs is { Count: > 0 } ? ctx.TargetRefs[0] : ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            ctx.Heal(slot, 3);
        }));

        // Support / Location / Companion / Item cards
        r.RegisterActionHandler(Version, 321012, new DelegateActionCardRuleHandler(ctx => ctx.AddSupport("chinju_forest", new CounterState(CounterKind.Usage, 3))));
        r.RegisterActionHandler(Version, 321015, new DelegateActionCardRuleHandler(ctx => ctx.AddSupport("stormterrors_lair", new CounterState(CounterKind.Usage, 3))));
        r.RegisterActionHandler(Version, 322009, new DelegateActionCardRuleHandler(ctx => ctx.AddSupport("chang_the_ninth", new CounterState(CounterKind.Stack, 0))));
        r.RegisterActionHandler(Version, 322035, new DelegateActionCardRuleHandler(ctx => ctx.AddSupport("zeitlind", new CounterState(CounterKind.Usage, 2))));
        r.RegisterActionHandler(Version, 323004, new DelegateActionCardRuleHandler(ctx => ctx.AddSupport("treasure_seeking_seelie", new CounterState(CounterKind.Stack, 0))));

        // Artifacts & Technique
        r.RegisterActionHandler(Version, 312004, new DelegateActionCardRuleHandler(ctx =>
        {
            var slot = ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            ctx.AddCharacterStatus(slot, GamblersEarringsStatus, new CounterState(CounterKind.Usage, 3));
        }));
        foreach (var artifactId in new[] { 312017, 312019, 312021, 312025, 312029, 312030, 313001 })
        {
            var captured = artifactId;
            r.RegisterActionHandler(Version, captured, new DelegateActionCardRuleHandler(ctx =>
            {
                var slot = ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
                var key = r.GetActionDefinition(captured)?.CanonicalKey ?? $"artifact_{captured}";
                ctx.AddCharacterStatus(slot, key, new CounterState(CounterKind.Usage, 1));
            }));
        }

        // Talents
        r.RegisterActionHandler(Version, 214022, new DelegateActionCardRuleHandler(ctx =>
        {
            var active = ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            ctx.DealDamageToOpponentActive(ElementType.Electro, 3)
               .GainEnergy(active, 1, "talent_surge_of_lightning");
        }));
        r.RegisterActionHandler(Version, 226022, new DelegateActionCardRuleHandler(ctx =>
            ctx.AddTeamStatus("lunar_cycles_unending", new CounterState(CounterKind.Usage, 1), maxValue: 1, addValue: false)));
        foreach (var talentId in new[] { 213151, 215171, 216141 })
        {
            var captured = talentId;
            r.RegisterActionHandler(Version, captured, new DelegateActionCardRuleHandler(ctx =>
            {
                var active = ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
                var key = r.GetActionDefinition(captured)?.CanonicalKey ?? $"talent_{captured}";
                ctx.AddCharacterStatus(active, key, new CounterState(CounterKind.Usage, 1));
            }));
        }

        // Arcane Legends (1/game enforced by MatchEngine via ActionCardType.ArcaneLegend)
        foreach (var arcaneId in new[] { 330012, 330013, 330015 })
        {
            var captured = arcaneId;
            r.RegisterActionHandler(Version, captured, new DelegateActionCardRuleHandler(ctx =>
            {
                var key = r.GetActionDefinition(captured)?.CanonicalKey ?? $"arcane_{captured}";
                ctx.AddTeamStatus(key, new CounterState(CounterKind.Usage, 1), maxValue: 1, addValue: false);
            }));
        }

        // Elemental Transfiguration & Moonsign & Newer-patch baseline Event handlers
        r.RegisterActionHandler(Version, 331007, new DelegateActionCardRuleHandler(ctx => ctx.AddSupport("lava_blessing", new CounterState(CounterKind.Usage, 2))));
        r.RegisterActionHandler(Version, 331012, new DelegateActionCardRuleHandler(ctx => ctx.AddSupport("overload_blessing", new CounterState(CounterKind.Usage, 2))));
        r.RegisterActionHandler(Version, 331721, new DelegateActionCardRuleHandler(ctx => ctx.AddTeamStatus("moonsign_ascendant_gleam", new CounterState(CounterKind.DurationRounds, 2), maxValue: 2, addValue: false)));

        foreach (var eventId in new[] { 332050, 332051, 332052, 332054, 332055, 332060, 332062, 332064, 332065, 332067 })
        {
            var captured = eventId;
            r.RegisterActionHandler(Version, captured, new DelegateActionCardRuleHandler(ctx =>
            {
                var key = r.GetActionDefinition(captured)?.CanonicalKey ?? $"event_{captured}";
                ctx.Emit(seq => new EffectTriggeredEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, ctx.Player, captured, "play_card", key, ctx.TimestampUtc));
            }));
        }
    }

    private static void RegisterCoreTriggers(CardDefinitionRegistry r)
    {
        r.RegisterTrigger(bus =>
        {
            // Leave It to Me! -> next switch is a Fast Action
            bus.Register(TriggerHook.OnBeforeSwitch, LeaveItToMeStatus, ctx =>
            {
                if (!ctx.Player.HasValue) return;
                if (TryConsumeTeamStatus(ctx, ctx.Player.Value, LeaveItToMeStatus))
                {
                    ctx.IsFastAction = true;
                }
            }, priority: 50);

            // Changing Shifts -> next switch costs 1 less die
            bus.Register(TriggerHook.OnBeforeSwitch, ChangingShiftsStatus, ctx =>
            {
                if (!ctx.Player.HasValue) return;
                if (TryConsumeTeamStatus(ctx, ctx.Player.Value, ChangingShiftsStatus))
                {
                    ctx.DiceCostReduction += 1;
                }
            }, priority: 60);

            // Lotus Flower Crisp -> reduce incoming non-piercing DMG by 3 (once)
            bus.Register(TriggerHook.OnModifyIncomingDamage, LotusFlowerCrispStatus, ctx =>
            {
                if (!ctx.TargetPlayer.HasValue || !ctx.TargetCharacterSlotIndex.HasValue || ctx.IsPiercing) return;
                if (TryConsumeCharacterStatus(ctx, ctx.TargetPlayer.Value, ctx.TargetCharacterSlotIndex.Value, LotusFlowerCrispStatus))
                {
                    ctx.ShieldReduction += 3;
                }
            }, priority: 50);

            // Gambler's Earrings -> gain 2 Omni dice when defeating an opponent character
            bus.Register(TriggerHook.OnCharacterDefeated, GamblersEarringsStatus, ctx =>
            {
                if (!ctx.Player.HasValue) return;
                var attacker = ctx.State.GetPlayer(ctx.Player.Value);
                if (attacker.ActiveCharacterIndex < 0) return;
                var ch = attacker.Characters[attacker.ActiveCharacterIndex];
                if (!ch.EffectiveStatuses.Any(s => s.StatusKey == GamblersEarringsStatus)) return;

                var dice = attacker.Dice.ToList();
                var nextId = ctx.State.NextInstanceId;
                var d1 = new DieInstance(nextId++, DiceType.Omni);
                var d2 = new DieInstance(nextId++, DiceType.Omni);
                dice.Add(d1);
                dice.Add(d2);
                ctx.State = ctx.State with { NextInstanceId = nextId };
                ctx.State = ctx.State.WithPlayer(attacker with { Dice = dice });
                ctx.Emit(seq => new DiceRolledEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, ctx.Player, [d1, d2], ctx.TimestampUtc));
            }, priority: 100);
        });
    }

    private static void RegisterChoiceResolvers(CardDefinitionRegistry r)
    {
        r.RegisterChoiceResolver("mavuika_flamestrider", (ctx, choice, selectedOptionIds) =>
        {
            var picked = selectedOptionIds.Count > 0 ? selectedOptionIds[0] : 0;
            ctx.Emit(seq => new EffectTriggeredEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, ctx.Player, 1315, "choice", $"flamestrider:{picked}", ctx.TimestampUtc));
        });
    }

    private static bool TryConsumeTeamStatus(TriggerContext ctx, PlayerId playerId, string statusKey)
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

    private static bool TryConsumeCharacterStatus(TriggerContext ctx, PlayerId playerId, int slotIndex, string statusKey)
    {
        var player = ctx.State.GetPlayer(playerId);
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
}
