using GitcgEngine.Cards.Handlers;
using GitcgEngine.Engine;
using GitcgEngine.Model;

namespace GitcgEngine.Cards.Packs;

/// <summary>
/// Role handlers for the current card pack matching HoYoLAB live data and piovium/genius-invokation (AGPL-3.0-or-later).
/// </summary>
internal static class MvpCurrentRoles
{
    public static void Register(CardDefinitionRegistry r)
    {
        // 1104 - Chongyun (Cryo, Claymore, Liyue)
        r.RegisterRoleHandler(MvpCurrentPack.Version, 1104, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: // Demonbane
                    ctx.DealDamageToOpponentActive(ElementType.Physical, 2);
                    break;
                case 1: // Chonghua's Layered Frost
                    ctx.DealDamageToOpponentActive(ElementType.Cryo, 3)
                       .AddTeamStatus(MvpCurrentPack.ChonghuaFrostFieldStatus, new CounterState(CounterKind.DurationRounds, 2), maxValue: 2, addValue: false);
                    break;
                case 2: // Cloud-Parting Star
                    ctx.DealDamageToOpponentActive(ElementType.Cryo, 7);
                    break;
            }
        }));

        // 1211 - Furina (Ousia starting form; summons Salon Members)
        r.RegisterRoleHandler(MvpCurrentPack.Version, 1211, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: // Soloist's Solicitation
                    ctx.DealDamageToOpponentActive(ElementType.Physical, 2);
                    var p = ctx.State.GetPlayer(ctx.Player);
                    if (!p.HasUsedThisRound(MvpCurrentPack.KeyFurinaNaSeats) &&
                        !p.Hand.Any(c => c.CardId.TryGetValue(out var cid) && cid == MvpCurrentPack.SeatsSacredAndSecularCardId))
                    {
                        ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, ctx.Player, MvpCurrentPack.KeyFurinaNaSeats);
                        ctx.AddGeneratedCardToHand(MvpCurrentPack.SeatsSacredAndSecularCardId, "seats_sacred_and_secular");
                    }
                    break;
                case 1: // Salon Solitaire (Ousia -> Salon Members)
                    ctx.AddSummon(MvpCurrentPack.SalonMembersSummon, ElementType.Hydro, new CounterState(CounterKind.Usage, 2), maxCounterValue: 4);
                    var ousiaEsSlot = ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
                    if (ousiaEsSlot >= 0 && ctx.State.GetPlayer(ctx.Player).Characters[ousiaEsSlot].TalentCardId == 212111)
                    {
                        ctx.AddCharacterStatus(ousiaEsSlot, MvpCurrentPack.CenterOfAttentionStatus, new CounterState(CounterKind.Usage, 1));
                    }
                    break;
                case 2: // Let the People Rejoice
                    ctx.DealDamageToOpponentActive(ElementType.Hydro, 2)
                       .AddTeamStatus(MvpCurrentPack.UniversalRevelryStatus, new CounterState(CounterKind.DurationRounds, 2), maxValue: 2, addValue: false);
                    break;
            }
        }));

        // 1212 - Furina (Pneuma transformed form; summons Singer of Many Waters)
        r.RegisterRoleHandler(MvpCurrentPack.Version, 1212, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: // Soloist's Solicitation (Pneuma 1212: Center of Attention deals 1 Piercing to least-injured ally after attack)
                    var pneumaSlot = ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
                    var hasCenterPneuma = pneumaSlot >= 0 &&
                        ctx.State.GetPlayer(ctx.Player).Characters[pneumaSlot].EffectiveStatuses.Any(s => s.StatusKey == MvpCurrentPack.CenterOfAttentionStatus);
                    ctx.DealDamageToOpponentActive(ElementType.Physical, 2);
                    if (hasCenterPneuma && ctx.State.Phase != GamePhase.Finished)
                    {
                        var ownerState = ctx.State.GetPlayer(ctx.Player);
                        var leastInjured = RuleInvariants.FindLeastInjuredSlot(ownerState);
                        if (leastInjured >= 0)
                        {
                            ctx.State = ctx.Combat.DealDamage(
                                ctx.State,
                                new DamageRequest(ctx.Player, ctx.Player, leastInjured, ElementType.Physical, 1, IsPiercing: true, SourceCardId: 1212),
                                ctx.Triggers,
                                ctx.CommandSeq,
                                ctx.TimestampUtc,
                                ctx.EmittedEvents,
                                ruleProvider: ctx.RuleProvider
                            );
                        }
                    }
                    var p = ctx.State.GetPlayer(ctx.Player);
                    if (!p.HasUsedThisRound(MvpCurrentPack.KeyFurinaNaSeats) &&
                        !p.Hand.Any(c => c.CardId.TryGetValue(out var cid) && cid == MvpCurrentPack.SeatsSacredAndSecularCardId))
                    {
                        ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, ctx.Player, MvpCurrentPack.KeyFurinaNaSeats);
                        ctx.AddGeneratedCardToHand(MvpCurrentPack.SeatsSacredAndSecularCardId, "seats_sacred_and_secular");
                    }
                    break;
                case 1: // Salon Solitaire (Pneuma -> Singer of Many Waters)
                    ctx.AddSummon(MvpCurrentPack.SingerOfManyWatersSummon, ElementType.Hydro, new CounterState(CounterKind.Usage, 2), maxCounterValue: 4);
                    var pneumaEsSlot = ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
                    if (pneumaEsSlot >= 0 && ctx.State.GetPlayer(ctx.Player).Characters[pneumaEsSlot].TalentCardId == 212111)
                    {
                        ctx.AddCharacterStatus(pneumaEsSlot, MvpCurrentPack.CenterOfAttentionStatus, new CounterState(CounterKind.Usage, 1));
                    }
                    break;
                case 2: // Let the People Rejoice
                    ctx.DealDamageToOpponentActive(ElementType.Hydro, 2)
                       .AddTeamStatus(MvpCurrentPack.UniversalRevelryStatus, new CounterState(CounterKind.DurationRounds, 2), maxValue: 2, addValue: false);
                    break;
            }
        }));

        // 1217 - Columbina (Hydro, Catalyst, Nod-Krai)
        r.RegisterRoleHandler(MvpCurrentPack.Version, 1217, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: // Moondew Cascade
                    ctx.DealDamageToOpponentActive(ElementType.Hydro, 1);
                    var p = ctx.State.GetPlayer(ctx.Player);
                    if (p.LunarReactionsTriggered >= 3 && !p.HasUsedThisRound(MvpCurrentPack.KeyColumbinaNaBounce))
                    {
                        var candidates = p.Hand.Where(c => c.CostReduction > 0).ToArray();
                        if (candidates.Length > 0)
                        {
                            var pickIdx = ctx.Rng?.ChooseIndex("columbina_bounce", candidates.Length) ?? 0;
                            var bounced = candidates[pickIdx];
                            var hand = p.Hand.ToList();
                            var deck = p.Deck.ToList();
                            hand.RemoveAll(c => c.InstanceId == bounced.InstanceId);
                            deck.Insert(0, bounced);
                            ctx.State = ctx.State.WithPlayer(p with { Hand = hand, Deck = deck });
                            ctx.State = RuleInvariants.MarkUsedThisRound(ctx.State, ctx.Player, MvpCurrentPack.KeyColumbinaNaBounce);
                            ctx.DealDamageToOpponentActive(ElementType.Dendro, 1);
                        }
                    }
                    break;
                case 1: // Eternal Tides
                    ctx.DealDamageToOpponentActive(ElementType.Hydro, 1)
                       .AddTeamStatus(MvpCurrentPack.GravityRippleStatus, new CounterState(CounterKind.Usage, 2), maxValue: 2, addValue: false);
                    break;
                case 2: // Moonlit Melancholy
                    ctx.DealDamageToOpponentActive(ElementType.Hydro, 3)
                       .AddTeamStatus(MvpCurrentPack.LunarDomainStatus, new CounterState(CounterKind.Usage, 3), maxValue: 3, addValue: false);
                    break;
            }
        }));

        // 1310 - Lyney (Pyro, Bow, Fontaine)
        // Skill 0: Card Force Translocation (NA), Skill 1: Bewildering Lights (ES),
        // Skill 2: Wondrous Trick: Miracle Parade (EB), Skill 3: Prop Arrow (NA)
        r.RegisterRoleHandler(MvpCurrentPack.Version, 1310, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            var p = ctx.State.GetPlayer(ctx.Player);
            var activeSlot = p.ActiveCharacterIndex;
            switch (skill)
            {
                case 0: // Card Force Translocation
                    ctx.DealDamageToOpponentActive(ElementType.Physical, 2);
                    break;
                case 1: // Bewildering Lights (+1 DMG per Prop Surplus stack; consumes all & heals 1/stack)
                    var activeCh = p.Characters[activeSlot];
                    var propStatus = activeCh.EffectiveStatuses.FirstOrDefault(s => s.StatusKey == MvpCurrentPack.PropSurplusStatus);
                    var stacks = propStatus?.Counter?.Value ?? 0;
                    ctx.DealDamageToOpponentActive(ElementType.Pyro, 3 + stacks);
                    if (stacks > 0)
                    {
                        ctx.State = RuleInvariants.RemoveCharacterStatus(
                            ctx.State, ctx.Player, activeSlot, MvpCurrentPack.PropSurplusStatus,
                            ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
                        ctx.Heal(activeSlot, stacks);
                    }
                    break;
                case 2: // Wondrous Trick: Miracle Parade
                    ctx.DealDamageToOpponentActive(ElementType.Pyro, 3)
                       .AddSummon(MvpCurrentPack.GrinMalkinHatSummon, ElementType.Pyro, new CounterState(CounterKind.Usage, 1), maxCounterValue: 2);
                    AddPropSurplus(ctx, activeSlot);
                    break;
                case 3: // Prop Arrow
                    ctx.DealDamageToOpponentActive(ElementType.Pyro, 2)
                       .AddSummon(MvpCurrentPack.GrinMalkinHatSummon, ElementType.Pyro, new CounterState(CounterKind.Usage, 1), maxCounterValue: 2);
                    AddPropSurplus(ctx, activeSlot);
                    if (ctx.State.GetPlayer(ctx.Player).Characters[activeSlot].Hp >= 6)
                    {
                        ctx.DealDamage(ctx.Player, activeSlot, ElementType.Physical, 1, isPiercing: true);
                    }
                    break;
            }
        }));

        // 1315 - Mavuika (Pyro, Claymore, Natlan; Fighting Spirit 0..6, no Energy)
        r.RegisterRoleHandler(MvpCurrentPack.Version, 1315, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            var activeSlot = ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            switch (skill)
            {
                case 0: // Flames Weave Life
                    ctx.DealDamageToOpponentActive(ElementType.Physical, 2);
                    break;
                case 1: // The Named Moment
                    ctx.AddCharacterStatus(activeSlot, MvpCurrentPack.NightsoulBlessingStatus, new CounterState(CounterKind.Stack, 2))
                       .AddTeamStatus(MvpCurrentPack.AllFireArmamentsStatus, new CounterState(CounterKind.Stack, 1), maxValue: 1, addValue: false)
                       .PromptChoice($"mavuika_pick_{ctx.CommandSeq}", ChoiceKind.CardFromOptions, 1, 1, [1, 2, 3], "mavuika_flamestrider");
                    break;
                case 2: // Hour of Burning Skies
                    var p = ctx.State.GetPlayer(ctx.Player);
                    var mavuika = p.Characters[activeSlot];
                    var fs = mavuika.FightingSpirit ?? 0;
                    var chars = p.Characters.ToList();
                    chars[activeSlot] = mavuika with { FightingSpirit = 0 };
                    ctx.State = ctx.State.WithPlayer(p with { Characters = chars });

                    ctx.AddCharacterStatus(activeSlot, MvpCurrentPack.NightsoulBlessingStatus, new CounterState(CounterKind.Stack, 1))
                       .AddTeamStatus(MvpCurrentPack.AllFireArmamentsStatus, new CounterState(CounterKind.Stack, 1), maxValue: 1, addValue: false)
                       .DealDamageToOpponentActive(ElementType.Pyro, fs);

                    if (fs >= 6)
                    {
                        ctx.AddCharacterStatus(activeSlot, MvpCurrentPack.CrucibleOfDeathAndLifeStatus, new CounterState(CounterKind.Usage, 2));
                    }
                    break;
            }
        }));

        // 1402 - Razor (Electro, Claymore, Mondstadt)
        r.RegisterRoleHandler(MvpCurrentPack.Version, 1402, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            var activeSlot = ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            switch (skill)
            {
                case 0: // Steel Fang
                    ctx.DealDamageToOpponentActive(ElementType.Physical, 2);
                    break;
                case 1: // Claw and Thunder
                    ctx.DealDamageToOpponentActive(ElementType.Electro, 3);
                    break;
                case 2: // Lightning Fang
                    ctx.DealDamageToOpponentActive(ElementType.Electro, 3)
                       .AddCharacterStatus(activeSlot, MvpCurrentPack.TheWolfWithinStatus, new CounterState(CounterKind.DurationRounds, 2));
                    break;
            }
        }));

        // 1408 - Yae Miko (Electro, Catalyst, Inazuma)
        r.RegisterRoleHandler(MvpCurrentPack.Version, 1408, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: // Spiritfox Sin-Eater
                    ctx.DealDamageToOpponentActive(ElementType.Electro, 1);
                    break;
                case 1: // Yakan Evocation: Sesshou Sakura (re-summon while on field increases DMG 1 -> 2)
                    var existingSakura = ctx.State.GetPlayer(ctx.Player).Summons
                        .FirstOrDefault(s => s.SummonKey == MvpCurrentPack.SesshouSakuraSummon);
                    var nextAtk = existingSakura is not null
                        ? Math.Min(2, (existingSakura.EffectValue ?? 1) + 1)
                        : 1;
                    RuleInvariants.TryAddOrRefreshSummon(
                        ctx.State, ctx.Player, 1408, MvpCurrentPack.SesshouSakuraSummon,
                        ElementType.Electro, new CounterState(CounterKind.Usage, 3), 6,
                        ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, out var sakuraState, effectValue: nextAtk,
                        triggers: ctx.Triggers, combat: ctx.Combat, ruleProvider: ctx.RuleProvider, rng: ctx.Rng);
                    ctx.State = sakuraState;
                    break;
                case 2: // Great Secret Art: Tenko Kenshin
                    ctx.DealDamageToOpponentActive(ElementType.Electro, 4);
                    var p = ctx.State.GetPlayer(ctx.Player);
                    var sakura = p.Summons.FirstOrDefault(s => s.SummonKey == MvpCurrentPack.SesshouSakuraSummon);
                    if (sakura is not null)
                    {
                        ctx.State = RuleInvariants.RemoveSummonByInstanceId(ctx.State, ctx.Player, sakura.InstanceId, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents, ctx.Triggers);
                        ctx.AddTeamStatus(MvpCurrentPack.TenkoThunderboltsStatus, new CounterState(CounterKind.Usage, 1), maxValue: 1, addValue: false);
                    }
                    break;
            }
        }));

        // 1413 - Sethos (Electro, Bow, Sumeru; MaxEnergy 4)
        r.RegisterRoleHandler(MvpCurrentPack.Version, 1413, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            var activeSlot = ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            switch (skill)
            {
                case 0: // Royal Reed Archery (+ Black Kite's Enigma passive handles consuming Energy after NA)
                    ctx.DealDamageToOpponentActive(ElementType.Physical, 2);
                    break;
                case 1: // Ancient Rite: The Thundering Sands (Electro application without DMG, switch next, Thunder Convergence)
                    var opp = ctx.Player.Opponent();
                    var oppActive = ctx.State.GetPlayer(opp).ActiveCharacterIndex;
                    ctx.ApplyElement(opp, oppActive, ElementType.Electro);
                    var p = ctx.State.GetPlayer(ctx.Player);
                    var nextSlot = RuleInvariants.FindNextAliveStandbySlot(p, activeSlot);
                    ctx.ForceSwitch(ctx.Player, nextSlot);
                    ctx.AddCharacterStatus(activeSlot, MvpCurrentPack.ThunderConvergenceStatus, new CounterState(CounterKind.Usage, 1));
                    break;
                case 2: // Secret Rite: Twilight Shadowpiercer
                    ctx.DealDamageToOpponentActive(ElementType.Electro, 3)
                       .AddCharacterStatus(activeSlot, MvpCurrentPack.TwilightMeditationStatus, new CounterState(CounterKind.DurationRounds, 2));
                    break;
            }
        }));

        // 1517 - Varka (Anemo, Claymore, Mondstadt)
        r.RegisterRoleHandler(MvpCurrentPack.Version, 1517, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            var activeSlot = ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            switch (skill)
            {
                case 0: // Favonius Bladework: Dancing Radiance
                    ctx.DealDamageToOpponentActive(ElementType.Physical, 2);
                    break;
                case 1: // Windbound Execution
                    ctx.DealDamageToOpponentActive(ElementType.Anemo, 1)
                       .AddCharacterStatus(activeSlot, MvpCurrentPack.SturmUndDrangStatus, new CounterState(CounterKind.DurationRounds, 2));
                    var infused = MvpCurrentPack.ResolveVarkaInfusion(ctx.State.GetPlayer(ctx.Player), ctx.RuleProvider);
                    if (infused.HasValue)
                    {
                        var p = ctx.State.GetPlayer(ctx.Player);
                        var chars = p.Characters.ToList();
                        chars[activeSlot] = chars[activeSlot] with { InfusedElement = infused.Value };
                        ctx.State = ctx.State.WithPlayer(p with { Characters = chars });
                    }
                    break;
                case 2: // Northwind Avatar: 3 (infused) now, then 2 Anemo after next Skill (NorthwindAvatarInEffect)
                    var burstInfusion = MvpCurrentPack.ResolveVarkaInfusion(ctx.State.GetPlayer(ctx.Player), ctx.RuleProvider);
                    ctx.DealDamageToOpponentActive(burstInfusion ?? ElementType.Anemo, 3)
                       .AddTeamStatus(MvpCurrentPack.VarkaNorthwindAvatarStatus, new CounterState(CounterKind.Usage, 1), maxValue: 1, addValue: false);
                    break;
            }
        }));

        // 1612 - Illuga (Geo, Polearm, Nod-Krai)
        r.RegisterRoleHandler(MvpCurrentPack.Version, 1612, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: // Oathkeeper's Spear
                    ctx.DealDamageToOpponentActive(ElementType.Physical, 2);
                    break;
                case 1: // Dawnbearing Songbird
                    ctx.DealDamageToOpponentActive(ElementType.Geo, 3)
                       .AddGeneratedCardToHand(MvpCurrentPack.AedonCardId, "aedon");
                    break;
                case 2: // Shadowless Reflection
                    ctx.DealDamageToOpponentActive(ElementType.Geo, 3)
                       .AddTeamStatus(MvpCurrentPack.NightingalesSongStatus, new CounterState(CounterKind.Usage, 3), maxValue: 99, addValue: true);
                    break;
            }
        }));

        // 1614 - Linnea (Geo, Bow, Nod-Krai)
        r.RegisterRoleHandler(MvpCurrentPack.Version, 1614, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            switch (skill)
            {
                case 0: // Capture Protocol
                    ctx.DealDamageToOpponentActive(ElementType.Physical, 2);
                    break;
                case 1: // Countermeasure: Lumi's Battle Cry!
                    var p = ctx.State.GetPlayer(ctx.Player);
                    var hand = p.Hand.ToList();
                    var lumiIdx = hand.FindIndex(c => c.CardId.TryGetValue(out var cid) && cid == MvpCurrentPack.LumiImpressiveStrikeCardId);
                    if (lumiIdx >= 0)
                    {
                        hand[lumiIdx] = hand[lumiIdx] with
                        {
                            CardId = MaybeKnown<int>.Known(MvpCurrentPack.LumiSuperDuperStrikeCardId),
                            OriginKey = "lumi_super"
                        };
                        ctx.State = ctx.State.WithPlayer(p with { Hand = hand });
                    }
                    else
                    {
                        ctx.AddGeneratedCardToHand(MvpCurrentPack.LumiImpressiveStrikeCardId, "lumi_strike");
                    }
                    break;
                case 2: // Memo: Survival Guide in Extreme Conditions
                    ctx.DealDamageToOpponentActive(ElementType.Geo, 3);
                    var lp = ctx.State.GetPlayer(ctx.Player);
                    for (var i = 0; i < lp.Characters.Count; i++)
                    {
                        ctx.Heal(i, 1);
                    }
                    ctx.AddGeneratedCardToHand(MvpCurrentPack.LumiImpressiveStrikeCardId, "lumi_strike");
                    break;
            }
        }));

        // 2306 - Goldflame Qucusaur Tyrant (Pyro, Other Weapons, Monster, 11 HP)
        r.RegisterRoleHandler(MvpCurrentPack.Version, 2306, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            var activeSlot = ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex;
            switch (skill)
            {
                case 0: // Wingcleave
                    ctx.DealDamageToOpponentActive(ElementType.Physical, 2);
                    break;
                case 1: // Rising Scorchwind
                    ctx.DealDamageToOpponentActive(ElementType.Pyro, 1);
                    AddStackableCharacterStatus(ctx, activeSlot, MvpCurrentPack.FlyingSwirlStatus, 2);
                    break;
                case 2: // Goldflame Detonation: 1 Piercing standby FIRST, then 3 Pyro active (matches piovium)
                    ctx.DealDamageToOpponentStandby(ElementType.Physical, 1, isPiercing: true)
                       .DealDamageToOpponentActive(ElementType.Pyro, 3);
                    AddStackableCharacterStatus(ctx, activeSlot, MvpCurrentPack.GoldflameStateStatus, 1);
                    break;
            }
        }));

        // 2602 - Azhdaha (Geo, Other Weapons, Monster)
        r.RegisterRoleHandler(MvpCurrentPack.Version, 2602, new DelegateRoleRuleHandler((ctx, skill) =>
        {
            var p = ctx.State.GetPlayer(ctx.Player);
            var activeSlot = p.ActiveCharacterIndex;
            var azhdaha = p.Characters[activeSlot];
            switch (skill)
            {
                case 0: // Sundering Charge
                    ctx.DealDamageToOpponentActive(ElementType.Physical, 2);
                    break;
                case 1: // Aura of Majesty
                    var opp = ctx.Player.Opponent();
                    var oppActive = ctx.State.GetPlayer(opp).ActiveCharacterIndex;
                    var oppAura = ctx.State.GetPlayer(opp).Characters[oppActive].AppliedElements
                        .FirstOrDefault(e => e is ElementType.Cryo or ElementType.Hydro or ElementType.Pyro or ElementType.Electro);
                    ctx.DealDamageToOpponentActive(ElementType.Geo, 3);
                    var currentAbsorbed = ctx.State.GetPlayer(ctx.Player).Characters[activeSlot].AbsorbedElement;
                    if (oppAura != ElementType.None && oppAura != currentAbsorbed)
                    {
                        AbsorbAzhdahaElement(ctx, activeSlot, oppAura);
                    }
                    else
                    {
                        ctx.AddCharacterStatus(activeSlot, MvpCurrentPack.StoneFacetsCrystallizationStatus);
                    }
                    break;
                case 2: // Decimating Rockfall (+1 DMG per previously absorbed element)
                    var bonus = azhdaha.EffectivePreviouslyAbsorbed.Count;
                    ctx.DealDamageToOpponentActive(ElementType.Geo, 4 + bonus);
                    break;
                case 3: // Absorbed element skill (Frostspike Wave / Torrential Rebuke / Blazing Rebuke / Thunderstorm Wave)
                    var elem = azhdaha.AbsorbedElement ?? ElementType.Geo;
                    ctx.DealDamageToOpponentActive(elem, 3)
                       .AddCharacterStatus(activeSlot, MvpCurrentPack.StoneFacetsCrystallizationStatus);
                    break;
            }
        }));
    }

    internal static void AddPropSurplus(RuleExecutionContext ctx, int slotIndex)
    {
        var p = ctx.State.GetPlayer(ctx.Player);
        var existing = p.Characters[slotIndex].EffectiveStatuses.FirstOrDefault(s => s.StatusKey == MvpCurrentPack.PropSurplusStatus);
        var next = Math.Min(3, (existing?.Counter?.Value ?? 0) + 1);
        ctx.AddCharacterStatus(slotIndex, MvpCurrentPack.PropSurplusStatus, new CounterState(CounterKind.Stack, next));
    }

    internal static void AddStackableCharacterStatus(RuleExecutionContext ctx, int slotIndex, string key, int addStacks)
    {
        var p = ctx.State.GetPlayer(ctx.Player);
        var existing = p.Characters[slotIndex].EffectiveStatuses.FirstOrDefault(s => s.StatusKey == key);
        var next = (existing?.Counter?.Value ?? 0) + addStacks;
        ctx.AddCharacterStatus(slotIndex, key, new CounterState(CounterKind.Usage, next));
    }

    internal static void AbsorbAzhdahaElement(RuleExecutionContext ctx, int slotIndex, ElementType element)
    {
        if (element is not (ElementType.Cryo or ElementType.Hydro or ElementType.Pyro or ElementType.Electro)) return;
        var p = ctx.State.GetPlayer(ctx.Player);
        var chars = p.Characters.ToList();
        var ch = chars[slotIndex];
        var previous = ch.AbsorbedElement;
        var history = ch.EffectivePreviouslyAbsorbed.ToList();
        if (!history.Contains(element)) history.Add(element);
        chars[slotIndex] = ch with { AbsorbedElement = element, PreviouslyAbsorbedElements = history };
        ctx.State = ctx.State.WithPlayer(p with { Characters = chars });
        if (previous != element)
        {
            ctx.GenerateDice(DicePaymentValidator.ToDiceType(element));
        }
    }

    internal static void AbsorbAzhdahaElement(TriggerContext ctx, PlayerId owner, int slotIndex, ElementType element)
    {
        if (element is not (ElementType.Cryo or ElementType.Hydro or ElementType.Pyro or ElementType.Electro)) return;
        var p = ctx.State.GetPlayer(owner);
        var chars = p.Characters.ToList();
        var ch = chars[slotIndex];
        var previous = ch.AbsorbedElement;
        var history = ch.EffectivePreviouslyAbsorbed.ToList();
        if (!history.Contains(element)) history.Add(element);
        chars[slotIndex] = ch with { AbsorbedElement = element, PreviouslyAbsorbedElements = history };
        ctx.State = ctx.State.WithPlayer(p with { Characters = chars });
        if (previous != element && ctx.Combat is not null && ctx.Triggers is not null)
        {
            var exec = new RuleExecutionContext
            {
                State = ctx.State, Player = owner, CommandSeq = ctx.CommandSeq,
                TimestampUtc = ctx.TimestampUtc, EmittedEvents = ctx.EmittedEvents,
                Combat = ctx.Combat, Triggers = ctx.Triggers, Rng = ctx.Rng, RuleProvider = ctx.RuleProvider
            };
            exec.GenerateDice(DicePaymentValidator.ToDiceType(element));
            ctx.State = exec.State;
        }
    }
}
