using GitcgEngine.Events;
using GitcgEngine.Model;

namespace GitcgEngine.Engine;

/// <summary>
/// Resolves damage calculation, elemental aura application, all 11 official elemental reactions,
/// core reaction team statuses/summons, shields, piercing bypass, defeats, and win conditions.
/// </summary>
public sealed class CombatPipeline
{
    private const int MaxReactionDepth = 3;

    public GameState DealDamage(
        GameState state,
        DamageRequest request,
        TriggerBus triggers,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        int depth = 0,
        IMatchRuleProvider? ruleProvider = null
    )
    {
        if (state.Phase == GamePhase.Finished || depth > MaxReactionDepth)
        {
            return state;
        }

        var targetPlayer = state.GetPlayer(request.TargetPlayer);
        if (request.TargetCharacterSlotIndex < 0 || request.TargetCharacterSlotIndex >= targetPlayer.Characters.Count)
        {
            return state;
        }

        var targetChar = targetPlayer.Characters[request.TargetCharacterSlotIndex];
        if (targetChar.IsDefeated)
        {
            return state;
        }

        var bonusDamage = 0;
        var reactionBonus = 0;
        var shieldOrReduction = 0;
        var element = request.Element;
        var reaction = ReactionType.None;
        var customReactionKey = (string?)null;
        var auraElement = ElementType.None;
        var swirledElement = ElementType.None;
        var consumeAura = false;
        var applyAura = false;
        var replaceDefaultSecondary = false;

        if (!request.IsPiercing)
        {
            // Step 1 (modifyDamage0): Element conversion / infusion before reaction check
            if (request.AllowBonusModifiers && element == ElementType.Physical)
            {
                var convertCtx = new TriggerContext
                {
                    Hook = TriggerHook.OnConvertDamageElement,
                    State = state,
                    EmittedEvents = emitted,
                    CommandSeq = commandSeq,
                    TimestampUtc = timestampUtc,
                    Player = request.Attacker,
                    TargetPlayer = request.TargetPlayer,
                    TargetCharacterSlotIndex = request.TargetCharacterSlotIndex,
                    Element = element,
                    IsPiercing = false,
                    IsSummonDamage = request.IsSummonDamage,
                    IsSkillAction = request.IsSkillDamage,
                    SkillType = request.IsNormalAttack ? SkillType.NormalAttack : null,
                    Combat = this,
                    Triggers = triggers,
                    RuleProvider = ruleProvider
                };
                triggers.Fire(convertCtx);
                state = convertCtx.State;
                if (convertCtx.ConvertPhysicalToElement && convertCtx.ConvertedElement != ElementType.None)
                {
                    element = convertCtx.ConvertedElement;
                }
            }

            // Re-read target after conversion hooks
            targetPlayer = state.GetPlayer(request.TargetPlayer);
            targetChar = targetPlayer.Characters[request.TargetCharacterSlotIndex];

            // Step 2 ($REACTION): Elemental aura & reaction check
            if (IsElementalAttack(element))
            {
                auraElement = targetChar.AppliedElements.FirstOrDefault(IsAuraElement);
                if (auraElement != ElementType.None)
                {
                    (reaction, reactionBonus, swirledElement) = ResolveReaction(element, auraElement);
                    if (reaction != ReactionType.None)
                    {
                        consumeAura = true;

                        // Allow Moonsign Benediction (Columbina / Linnea) & reaction boosters (Streaming Song, Varka Talent)
                        var overrideCtx = new TriggerContext
                        {
                            Hook = TriggerHook.OnReactionOverride,
                            State = state,
                            EmittedEvents = emitted,
                            CommandSeq = commandSeq,
                            TimestampUtc = timestampUtc,
                            Player = request.Attacker,
                            TargetPlayer = request.TargetPlayer,
                            TargetCharacterSlotIndex = request.TargetCharacterSlotIndex,
                            Element = element,
                            AuraElement = auraElement,
                            Reaction = reaction,
                            SwirledElement = swirledElement,
                            Combat = this,
                            Triggers = triggers,
                            RuleProvider = ruleProvider
                        };
                        triggers.Fire(overrideCtx);
                        state = overrideCtx.State;
                        customReactionKey = overrideCtx.CustomReactionKey;
                        reactionBonus += overrideCtx.DamageModifier;
                        replaceDefaultSecondary = overrideCtx.ReplaceDefaultReactionSecondary;
                    }
                    else if (IsAuraElement(element) && auraElement != element)
                    {
                        // Non-reacting element does not overwrite existing aura in GITCG
                        applyAura = false;
                    }
                }
                else if (IsAuraElement(element))
                {
                    applyAura = true;
                }
            }

            // Step 3 (modifyDamage1): Outgoing flat bonuses & core reaction bonuses (Dendro Core / Catalyzing Field)
            if (request.AllowBonusModifiers)
            {
                var outgoingCtx = new TriggerContext
                {
                    Hook = TriggerHook.OnModifyOutgoingDamage,
                    State = state,
                    EmittedEvents = emitted,
                    CommandSeq = commandSeq,
                    TimestampUtc = timestampUtc,
                    Player = request.Attacker,
                    TargetPlayer = request.TargetPlayer,
                    TargetCharacterSlotIndex = request.TargetCharacterSlotIndex,
                    Element = element,
                    AuraElement = auraElement,
                    Reaction = reaction,
                    IsPiercing = false,
                    IsSummonDamage = request.IsSummonDamage,
                    IsSkillAction = request.IsSkillDamage,
                    SkillType = request.IsNormalAttack ? SkillType.NormalAttack : null,
                    Combat = this,
                    Triggers = triggers,
                    RuleProvider = ruleProvider
                };
                triggers.Fire(outgoingCtx);
                state = outgoingCtx.State;
                bonusDamage += outgoingCtx.DamageModifier;
                if (outgoingCtx.ConvertPhysicalToElement && element == ElementType.Physical && outgoingCtx.ConvertedElement != ElementType.None)
                {
                    element = outgoingCtx.ConvertedElement;
                }

                // Core attacker team status bonuses (Dendro Core / Catalyzing Field) on active target
                if (request.Attacker.HasValue && request.TargetCharacterSlotIndex == state.GetPlayer(request.TargetPlayer).ActiveCharacterIndex)
                {
                    state = ConsumeCoreAttackBonus(
                        state,
                        request.Attacker.Value,
                        element,
                        commandSeq,
                        timestampUtc,
                        emitted,
                        ref bonusDamage
                    );
                }
            }

            // Re-read target after outgoing hooks
            targetPlayer = state.GetPlayer(request.TargetPlayer);
            targetChar = targetPlayer.Characters[request.TargetCharacterSlotIndex];

            // Step 4 (modifyDamage2): Frozen shatter (+2 on Physical/Pyro) & incoming damage reductions
            if (element is ElementType.Physical or ElementType.Pyro && RuleInvariants.IsCharacterFrozen(targetChar))
            {
                bonusDamage += 2;
                state = RemoveCharacterStatus(state, request.TargetPlayer, request.TargetCharacterSlotIndex, CoreStatusKeys.Frozen, commandSeq, timestampUtc, emitted);
                targetPlayer = state.GetPlayer(request.TargetPlayer);
                targetChar = targetPlayer.Characters[request.TargetCharacterSlotIndex];
            }

            var incomingCtx = new TriggerContext
            {
                Hook = TriggerHook.OnModifyIncomingDamage,
                State = state,
                EmittedEvents = emitted,
                CommandSeq = commandSeq,
                TimestampUtc = timestampUtc,
                Player = request.Attacker,
                TargetPlayer = request.TargetPlayer,
                TargetCharacterSlotIndex = request.TargetCharacterSlotIndex,
                Element = element,
                Reaction = reaction,
                IsPiercing = false,
                Combat = this,
                Triggers = triggers,
                RuleProvider = ruleProvider
            };
            triggers.Fire(incomingCtx);
            state = incomingCtx.State;
            shieldOrReduction += Math.Max(0, incomingCtx.ShieldReduction);

            // Step 5 (modifyDamage3): Crystallize shield absorption
            var preMitigationDamage = Math.Max(0, request.BaseAmount + bonusDamage + reactionBonus);
            var afterIncoming = Math.Max(0, preMitigationDamage - shieldOrReduction);
            if (afterIncoming > 0)
            {
                state = AbsorbWithShieldStatus(
                    state,
                    request.TargetPlayer,
                    CoreStatusKeys.CrystallizeShield,
                    afterIncoming,
                    commandSeq,
                    timestampUtc,
                    emitted,
                    out var absorbed
                );
                shieldOrReduction += absorbed;
            }
        }

        var rawTotal = request.IsPiercing
            ? Math.Max(0, request.BaseAmount)
            : Math.Max(0, request.BaseAmount + bonusDamage + reactionBonus - shieldOrReduction);

        targetPlayer = state.GetPlayer(request.TargetPlayer);
        targetChar = targetPlayer.Characters[request.TargetCharacterSlotIndex];
        var hpBefore = targetChar.Hp;
        var hpAfter = Math.Max(0, hpBefore - rawTotal);
        var actualDamage = hpBefore - hpAfter;

        var elements = targetChar.AppliedElements.ToList();
        if (consumeAura)
        {
            elements.Remove(auraElement);
        }
        else if (applyAura && !elements.Contains(element))
        {
            elements.Add(element);
        }

        var characters = targetPlayer.Characters.ToList();
        characters[request.TargetCharacterSlotIndex] = targetChar with
        {
            Hp = hpAfter,
            AppliedElements = elements
        };
        state = state.WithPlayer(targetPlayer with { Characters = characters });

        state = AppendEvent(
            state,
            emitted,
            seq => new DamageCalculatedEvent(
                seq,
                commandSeq,
                state.Round,
                state.Phase,
                request.Attacker,
                request.TargetPlayer,
                request.TargetCharacterSlotIndex,
                targetChar.CardId,
                element,
                request.BaseAmount,
                bonusDamage,
                reactionBonus,
                shieldOrReduction,
                request.IsPiercing,
                actualDamage,
                hpBefore,
                hpAfter,
                TimestampUtc: timestampUtc
            )
        );

        if (applyAura)
        {
            state = AppendEvent(
                state,
                emitted,
                seq => new ElementAppliedEvent(
                    seq,
                    commandSeq,
                    state.Round,
                    state.Phase,
                    request.Attacker,
                    request.TargetPlayer,
                    request.TargetCharacterSlotIndex,
                    targetChar.CardId,
                    element,
                    TimestampUtc: timestampUtc
                )
            );
        }

        if (reaction != ReactionType.None)
        {
            state = AppendEvent(
                state,
                emitted,
                seq => new ElementalReactionTriggeredEvent(
                    seq,
                    commandSeq,
                    state.Round,
                    state.Phase,
                    request.Attacker,
                    request.TargetPlayer,
                    request.TargetCharacterSlotIndex,
                    targetChar.CardId,
                    reaction,
                    element,
                    auraElement,
                    TimestampUtc: timestampUtc
                )
            );
        }

        if (actualDamage > 0 && state.Phase != GamePhase.Finished)
        {
            var damagedCtx = new TriggerContext
            {
                Hook = TriggerHook.OnCharacterDamaged,
                State = state,
                EmittedEvents = emitted,
                CommandSeq = commandSeq,
                TimestampUtc = timestampUtc,
                Player = request.Attacker,
                TargetPlayer = request.TargetPlayer,
                TargetCharacterSlotIndex = request.TargetCharacterSlotIndex,
                Element = element,
                Reaction = reaction,
                IsPiercing = request.IsPiercing,
                IsSummonDamage = request.IsSummonDamage,
                CardId = request.SourceCardId,
                FinalDamageDealt = actualDamage,
                Combat = this,
                Triggers = triggers,
                RuleProvider = ruleProvider
            };
            triggers.Fire(damagedCtx);
            state = damagedCtx.State;
        }

        var defeated = hpAfter <= 0;
        if (defeated)
        {
            state = HandleCharacterDefeat(state, request.TargetPlayer, request.TargetCharacterSlotIndex, request.Attacker, triggers, commandSeq, timestampUtc, emitted);
        }

        // Apply secondary reaction effects even if target was defeated (except Overloaded switch on defeated char)
        if (reaction != ReactionType.None && state.Phase != GamePhase.Finished)
        {
            if (!replaceDefaultSecondary)
            {
                state = ApplyReactionSecondaryEffects(
                    state,
                    reaction,
                    swirledElement,
                    defeated,
                    request with { Element = element },
                    triggers,
                    commandSeq,
                    timestampUtc,
                    emitted,
                    depth
                );
            }

            var reactionCtx = new TriggerContext
            {
                Hook = TriggerHook.OnAfterReaction,
                State = state,
                EmittedEvents = emitted,
                CommandSeq = commandSeq,
                TimestampUtc = timestampUtc,
                Player = request.Attacker,
                TargetPlayer = request.TargetPlayer,
                TargetCharacterSlotIndex = request.TargetCharacterSlotIndex,
                Element = element,
                AuraElement = auraElement,
                Reaction = reaction,
                CustomReactionKey = customReactionKey,
                SwirledElement = swirledElement,
                FinalDamageDealt = actualDamage,
                Combat = this,
                Triggers = triggers,
                RuleProvider = ruleProvider
            };
            triggers.Fire(reactionCtx);
            state = reactionCtx.State;
        }

        return state;
    }

    public GameState HealCharacter(
        GameState state,
        PlayerId targetPlayerId,
        int slotIndex,
        int amount,
        PlayerId? sourcePlayer,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        TriggerBus? triggers = null,
        IMatchRuleProvider? ruleProvider = null
    )
    {
        if (amount <= 0)
        {
            return state;
        }

        var player = state.GetPlayer(targetPlayerId);
        if (slotIndex < 0 || slotIndex >= player.Characters.Count)
        {
            return state;
        }

        var ch = player.Characters[slotIndex];
        if (ch.IsDefeated)
        {
            return state;
        }

        var hpBefore = ch.Hp;
        var hpAfter = Math.Min(ch.MaxHp, hpBefore + amount);
        var actualHeal = hpAfter - hpBefore;
        var characters = player.Characters.ToList();
        characters[slotIndex] = ch with { Hp = hpAfter };
        state = state.WithPlayer(player with { Characters = characters });

        state = AppendEvent(
            state,
            emitted,
            seq => new HealingAppliedEvent(
                seq,
                commandSeq,
                state.Round,
                state.Phase,
                sourcePlayer,
                targetPlayerId,
                slotIndex,
                ch.CardId,
                actualHeal,
                hpBefore,
                hpAfter,
                TimestampUtc: timestampUtc
            )
        );

        if (actualHeal > 0 && triggers is not null && state.Phase != GamePhase.Finished)
        {
            var healedCtx = new TriggerContext
            {
                Hook = TriggerHook.OnCharacterHealed,
                State = state,
                EmittedEvents = emitted,
                CommandSeq = commandSeq,
                TimestampUtc = timestampUtc,
                Player = sourcePlayer,
                TargetPlayer = targetPlayerId,
                TargetCharacterSlotIndex = slotIndex,
                FinalDamageDealt = actualHeal,
                Combat = this,
                Triggers = triggers,
                RuleProvider = ruleProvider
            };
            triggers.Fire(healedCtx);
            state = healedCtx.State;
        }

        return state;
    }

    public GameState ChangeEnergy(
        GameState state,
        PlayerId playerId,
        int slotIndex,
        int delta,
        string reason,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted
    )
    {
        var player = state.GetPlayer(playerId);
        if (slotIndex < 0 || slotIndex >= player.Characters.Count)
        {
            return state;
        }

        var ch = player.Characters[slotIndex];
        if (ch.MaxEnergy <= 0)
        {
            return state;
        }

        var before = ch.Energy;
        var after = Math.Clamp(before + delta, 0, ch.MaxEnergy);
        if (before == after)
        {
            return state;
        }

        var characters = player.Characters.ToList();
        characters[slotIndex] = ch with { Energy = after };
        state = state.WithPlayer(player with { Characters = characters });

        return AppendEvent(
            state,
            emitted,
            seq => new EnergyChangedEvent(
                seq,
                commandSeq,
                state.Round,
                state.Phase,
                playerId,
                slotIndex,
                ch.CardId,
                before,
                after,
                reason,
                TimestampUtc: timestampUtc
            )
        );
    }

    public static bool IsAuraElement(ElementType element) =>
        element is ElementType.Cryo or ElementType.Hydro or ElementType.Pyro or ElementType.Electro or ElementType.Dendro;

    public static bool IsElementalAttack(ElementType element) =>
        element is not (ElementType.None or ElementType.Physical);

    public static (ReactionType Reaction, int BonusDamage, ElementType SwirledElement) ResolveReaction(
        ElementType trigger,
        ElementType aura
    )
    {
        if (!IsAuraElement(aura))
        {
            return (ReactionType.None, 0, ElementType.None);
        }

        if (trigger == ElementType.Anemo)
        {
            return aura is ElementType.Cryo or ElementType.Hydro or ElementType.Pyro or ElementType.Electro
                ? (ReactionType.Swirl, 0, aura)
                : (ReactionType.None, 0, ElementType.None);
        }

        if (trigger == ElementType.Geo)
        {
            return aura is ElementType.Cryo or ElementType.Hydro or ElementType.Pyro or ElementType.Electro
                ? (ReactionType.Crystallize, 1, ElementType.None)
                : (ReactionType.None, 0, ElementType.None);
        }

        return (trigger, aura) switch
        {
            (ElementType.Pyro, ElementType.Cryo) or (ElementType.Cryo, ElementType.Pyro) => (ReactionType.Melt, 2, ElementType.None),
            (ElementType.Pyro, ElementType.Hydro) or (ElementType.Hydro, ElementType.Pyro) => (ReactionType.Vaporize, 2, ElementType.None),
            (ElementType.Pyro, ElementType.Electro) or (ElementType.Electro, ElementType.Pyro) => (ReactionType.Overloaded, 2, ElementType.None),
            (ElementType.Cryo, ElementType.Electro) or (ElementType.Electro, ElementType.Cryo) => (ReactionType.Superconduct, 1, ElementType.None),
            (ElementType.Electro, ElementType.Hydro) or (ElementType.Hydro, ElementType.Electro) => (ReactionType.ElectroCharged, 1, ElementType.None),
            (ElementType.Cryo, ElementType.Hydro) or (ElementType.Hydro, ElementType.Cryo) => (ReactionType.Frozen, 1, ElementType.None),
            (ElementType.Dendro, ElementType.Hydro) or (ElementType.Hydro, ElementType.Dendro) => (ReactionType.Bloom, 1, ElementType.None),
            (ElementType.Dendro, ElementType.Electro) or (ElementType.Electro, ElementType.Dendro) => (ReactionType.Quicken, 1, ElementType.None),
            (ElementType.Dendro, ElementType.Pyro) or (ElementType.Pyro, ElementType.Dendro) => (ReactionType.Burning, 1, ElementType.None),
            _ => (ReactionType.None, 0, ElementType.None)
        };
    }

    private GameState ApplyReactionSecondaryEffects(
        GameState state,
        ReactionType reaction,
        ElementType swirledElement,
        bool targetDefeated,
        DamageRequest request,
        TriggerBus triggers,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        int depth
    )
    {
        var attacker = request.Attacker ?? request.TargetPlayer.Opponent();

        switch (reaction)
        {
            case ReactionType.Overloaded:
                if (!targetDefeated)
                {
                    var targetPlayer = state.GetPlayer(request.TargetPlayer);
                    if (request.TargetCharacterSlotIndex == targetPlayer.ActiveCharacterIndex)
                    {
                        var nextSlot = FindNextAliveStandbySlot(targetPlayer, targetPlayer.ActiveCharacterIndex);
                        if (nextSlot.HasValue)
                        {
                            var fromSlot = targetPlayer.ActiveCharacterIndex;
                            var toChar = targetPlayer.Characters[nextSlot.Value];
                            state = state.WithPlayer(targetPlayer with { ActiveCharacterIndex = nextSlot.Value });
                            state = AppendEvent(
                                state,
                                emitted,
                                seq => new CharacterSwitchedEvent(
                                    seq,
                                    commandSeq,
                                    state.Round,
                                    state.Phase,
                                    request.TargetPlayer,
                                    fromSlot,
                                    nextSlot.Value,
                                    toChar.CardId,
                                    IsFastAction: true,
                                    TimestampUtc: timestampUtc
                                )
                            );
                        }
                    }
                }
                break;

            case ReactionType.Superconduct:
            case ReactionType.ElectroCharged:
                foreach (var slot in GetAliveStandbySlots(state.GetPlayer(request.TargetPlayer), request.TargetCharacterSlotIndex))
                {
                    state = DealDamage(
                        state,
                        new DamageRequest(attacker, request.TargetPlayer, slot, ElementType.Physical, 1, IsPiercing: true, AllowBonusModifiers: false),
                        triggers,
                        commandSeq,
                        timestampUtc,
                        emitted,
                        depth + 1
                    );
                }
                break;

            case ReactionType.Swirl:
                if (swirledElement != ElementType.None)
                {
                    foreach (var slot in GetAliveStandbySlots(state.GetPlayer(request.TargetPlayer), request.TargetCharacterSlotIndex))
                    {
                        state = DealDamage(
                            state,
                            new DamageRequest(attacker, request.TargetPlayer, slot, swirledElement, 1, IsPiercing: false, AllowBonusModifiers: false),
                            triggers,
                            commandSeq,
                            timestampUtc,
                            emitted,
                            depth + 1
                        );
                    }
                }
                break;

            case ReactionType.Frozen:
                if (!targetDefeated)
                {
                    state = RuleInvariants.AddOrRefreshCharacterStatus(
                        state,
                        request.TargetPlayer,
                        request.TargetCharacterSlotIndex,
                        sourceCardId: 0,
                        statusKey: CoreStatusKeys.Frozen,
                        counter: new CounterState(CounterKind.DurationRounds, 1),
                        commandSeq,
                        timestampUtc,
                        emitted
                    );
                }
                break;

            case ReactionType.Crystallize:
                state = RuleInvariants.AddOrRefreshTeamStatus(
                    state,
                    attacker,
                    sourceCardId: 0,
                    statusKey: CoreStatusKeys.CrystallizeShield,
                    counter: new CounterState(CounterKind.Stack, 1),
                    maxValue: 2,
                    commandSeq,
                    timestampUtc,
                    emitted
                );
                break;

            case ReactionType.Bloom:
                state = RuleInvariants.AddOrRefreshTeamStatus(
                    state,
                    attacker,
                    sourceCardId: 0,
                    statusKey: CoreStatusKeys.DendroCore,
                    counter: new CounterState(CounterKind.Stack, 1),
                    maxValue: 1,
                    commandSeq,
                    timestampUtc,
                    emitted,
                    addValue: false
                );
                break;

            case ReactionType.Quicken:
                state = RuleInvariants.AddOrRefreshTeamStatus(
                    state,
                    attacker,
                    sourceCardId: 0,
                    statusKey: CoreStatusKeys.CatalyzingField,
                    counter: new CounterState(CounterKind.Usage, 2),
                    maxValue: 2,
                    commandSeq,
                    timestampUtc,
                    emitted,
                    addValue: false
                );
                break;

            case ReactionType.Burning:
                RuleInvariants.TryAddOrRefreshSummon(
                    state,
                    attacker,
                    sourceCardId: 0,
                    summonKey: CoreStatusKeys.BurningFlame,
                    element: ElementType.Pyro,
                    counter: new CounterState(CounterKind.Usage, 1),
                    maxCounterValue: 2,
                    commandSeq,
                    timestampUtc,
                    emitted,
                    out state,
                    triggers: triggers,
                    combat: this
                );
                break;
        }

        return state;
    }

    private static GameState HandleCharacterDefeat(
        GameState state,
        PlayerId targetPlayerId,
        int slotIndex,
        PlayerId? attacker,
        TriggerBus triggers,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted
    )
    {
        var player = state.GetPlayer(targetPlayerId);
        var characters = player.Characters.ToList();
        var defeatedChar = characters[slotIndex];

        characters[slotIndex] = defeatedChar with
        {
            Hp = 0,
            Energy = 0,
            AppliedElements = [],
            Statuses = [],
            PreparedSkill = null,
            IsDefeated = true
        };
        state = state.WithPlayer(player with { Characters = characters });

        state = AppendEvent(
            state,
            emitted,
            seq => new CharacterDefeatedEvent(
                seq,
                commandSeq,
                state.Round,
                state.Phase,
                targetPlayerId,
                slotIndex,
                defeatedChar.CardId,
                TimestampUtc: timestampUtc
            )
        );

        var defeatCtx = new TriggerContext
        {
            Hook = TriggerHook.OnCharacterDefeated,
            State = state,
            EmittedEvents = emitted,
            CommandSeq = commandSeq,
            TimestampUtc = timestampUtc,
            Player = attacker,
            TargetPlayer = targetPlayerId,
            TargetCharacterSlotIndex = slotIndex
        };
        triggers.Fire(defeatCtx);
        state = defeatCtx.State;

        // Equipment discarded on character defeat triggers The Boar Princess
        var equipCount =
            (defeatedChar.WeaponCardId.HasValue ? 1 : 0) +
            (defeatedChar.ArtifactCardId.HasValue ? 1 : 0) +
            (defeatedChar.TechniqueCardId.HasValue ? 1 : 0);
        for (var e = 0; e < equipCount; e++)
        {
            var discCtx = new TriggerContext
            {
                Hook = TriggerHook.OnCardDiscarded,
                State = state,
                EmittedEvents = emitted,
                CommandSeq = commandSeq,
                TimestampUtc = timestampUtc,
                Player = targetPlayerId,
                DiscardReason = "equipment_replaced",
                Triggers = triggers
            };
            triggers.Fire(discCtx);
            state = discCtx.State;
        }

        player = state.GetPlayer(targetPlayerId);
        var anyAlive = player.Characters.Any(c => !c.IsDefeated);
        if (!anyAlive)
        {
            var prevPhase = state.Phase;
            var winner = targetPlayerId.Opponent();
            state = state with
            {
                Phase = GamePhase.Finished,
                Winner = winner,
                EndReason = "all_defeated",
                PendingDefeatSwitchPlayer = null
            };
            state = AppendEvent(state, emitted, seq => new PhaseChangedEvent(seq, commandSeq, state.Round, GamePhase.Finished, targetPlayerId, prevPhase, timestampUtc));
            state = AppendEvent(state, emitted, seq => new MatchEndedEvent(seq, commandSeq, state.Round, GamePhase.Finished, targetPlayerId, winner, "all_defeated", timestampUtc));
            return state;
        }

        if (slotIndex == player.ActiveCharacterIndex)
        {
            state = state with { PendingDefeatSwitchPlayer = targetPlayerId };
        }

        return state;
    }

    private static GameState ConsumeCoreAttackBonus(
        GameState state,
        PlayerId attacker,
        ElementType element,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        ref int bonusDamage
    )
    {
        if (element is ElementType.Pyro or ElementType.Electro)
        {
            state = ConsumeTeamStatus(state, attacker, CoreStatusKeys.DendroCore, commandSeq, timestampUtc, emitted, out var consumed);
            if (consumed)
            {
                bonusDamage += 2;
            }
        }

        if (element is ElementType.Dendro or ElementType.Electro)
        {
            state = ConsumeTeamStatus(state, attacker, CoreStatusKeys.CatalyzingField, commandSeq, timestampUtc, emitted, out var consumed);
            if (consumed)
            {
                bonusDamage += 1;
            }
        }

        return state;
    }

    private static GameState ConsumeTeamStatus(
        GameState state,
        PlayerId playerId,
        string statusKey,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        out bool consumed
    )
    {
        consumed = false;
        var player = state.GetPlayer(playerId);
        var statuses = player.TeamStatuses.ToList();
        var idx = statuses.FindIndex(s => string.Equals(s.StatusKey, statusKey, StringComparison.Ordinal));
        if (idx < 0)
        {
            return state;
        }

        consumed = true;
        var existing = statuses[idx];
        var nextCounter = existing.Counter is null
            ? null
            : RuleInvariants.DecrementCounter(existing.Counter, existing.Counter.Kind, 1);

        string action;
        StatusInstance emittedStatus;
        if (nextCounter is null)
        {
            statuses.RemoveAt(idx);
            action = "removed";
            emittedStatus = existing;
        }
        else
        {
            emittedStatus = existing with { Counter = nextCounter };
            statuses[idx] = emittedStatus;
            action = "updated";
        }

        state = state.WithPlayer(player with { TeamStatuses = statuses });
        return AppendEvent(
            state,
            emitted,
            seq => new StatusChangedEvent(seq, commandSeq, state.Round, state.Phase, playerId, action, emittedStatus, null, timestampUtc)
        );
    }

    private static GameState AbsorbWithShieldStatus(
        GameState state,
        PlayerId targetPlayerId,
        string statusKey,
        int incomingDamage,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        out int absorbed
    )
    {
        absorbed = 0;
        var player = state.GetPlayer(targetPlayerId);
        var statuses = player.TeamStatuses.ToList();
        var idx = statuses.FindIndex(s => string.Equals(s.StatusKey, statusKey, StringComparison.Ordinal));
        if (idx < 0)
        {
            return state;
        }

        var existing = statuses[idx];
        var available = existing.Counter?.Value ?? 0;
        if (available <= 0)
        {
            return state;
        }

        absorbed = Math.Min(available, incomingDamage);
        var remaining = available - absorbed;
        string action;
        StatusInstance emittedStatus;
        if (remaining <= 0)
        {
            statuses.RemoveAt(idx);
            action = "removed";
            emittedStatus = existing;
        }
        else
        {
            emittedStatus = existing with { Counter = existing.Counter! with { Value = remaining } };
            statuses[idx] = emittedStatus;
            action = "updated";
        }

        state = state.WithPlayer(player with { TeamStatuses = statuses });
        return AppendEvent(
            state,
            emitted,
            seq => new StatusChangedEvent(seq, commandSeq, state.Round, state.Phase, targetPlayerId, action, emittedStatus, null, timestampUtc)
        );
    }

    internal static GameState RemoveCharacterStatus(
        GameState state,
        PlayerId playerId,
        int slotIndex,
        string statusKey,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted
    )
    {
        var player = state.GetPlayer(playerId);
        var characters = player.Characters.ToList();
        var ch = characters[slotIndex];
        var statuses = ch.EffectiveStatuses.ToList();
        var idx = statuses.FindIndex(s => string.Equals(s.StatusKey, statusKey, StringComparison.Ordinal));
        if (idx < 0)
        {
            return state;
        }

        var removed = statuses[idx];
        statuses.RemoveAt(idx);
        characters[slotIndex] = ch with { Statuses = statuses };
        state = state.WithPlayer(player with { Characters = characters });
        return AppendEvent(
            state,
            emitted,
            seq => new StatusChangedEvent(seq, commandSeq, state.Round, state.Phase, playerId, "removed", removed, slotIndex, timestampUtc)
        );
    }

    private static int? FindNextAliveStandbySlot(PlayerState player, int currentSlot)
    {
        for (var offset = 1; offset < player.Characters.Count; offset++)
        {
            var candidate = (currentSlot + offset) % player.Characters.Count;
            if (!player.Characters[candidate].IsDefeated)
            {
                return candidate;
            }
        }

        return null;
    }

    private static IEnumerable<int> GetAliveStandbySlots(PlayerState player, int excludedSlot)
    {
        for (var i = 0; i < player.Characters.Count; i++)
        {
            if (i != excludedSlot && !player.Characters[i].IsDefeated)
            {
                yield return i;
            }
        }
    }

    private static GameState AppendEvent(
        GameState state,
        List<MatchEvent> emitted,
        Func<int, MatchEvent> factory
    )
    {
        var seq = state.NextEventSequence;
        emitted.Add(factory(seq));
        return state with { NextEventSequence = seq + 1 };
    }
}
