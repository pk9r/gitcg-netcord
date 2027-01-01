using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;

namespace GitcgEngine.Cards.Handlers;

/// <summary>
/// Reusable Fluent C# primitives used by role and action card handlers.
/// Every primitive enforces official board caps and emits structured <see cref="MatchEvent"/> records.
/// </summary>
public static class RuleContextExtensions
{
    public static RuleExecutionContext DealDamage(
        this RuleExecutionContext ctx,
        PlayerId targetPlayer,
        int targetSlotIndex,
        ElementType element,
        int amount,
        bool isPiercing = false,
        int? sourceCardId = null
    )
    {
        ctx.State = ctx.Combat.DealDamage(
            ctx.State,
            new DamageRequest(
                ctx.Player,
                targetPlayer,
                targetSlotIndex,
                element,
                amount,
                isPiercing,
                sourceCardId ?? ctx.SourceCardId,
                IsSkillDamage: ctx.CurrentSkillType.HasValue,
                IsNormalAttack: ctx.CurrentSkillType == SkillType.NormalAttack),
            ctx.Triggers,
            ctx.CommandSeq,
            ctx.TimestampUtc,
            ctx.EmittedEvents,
            ruleProvider: ctx.RuleProvider
        );
        return ctx;
    }

    public static RuleExecutionContext DealDamageToOpponentActive(
        this RuleExecutionContext ctx,
        ElementType element,
        int amount,
        bool isPiercing = false,
        int? sourceCardId = null
    )
    {
        var opp = ctx.Player.Opponent();
        var oppSlot = ctx.State.GetPlayer(opp).ActiveCharacterIndex;
        return ctx.DealDamage(opp, oppSlot, element, amount, isPiercing, sourceCardId);
    }

    public static RuleExecutionContext DealDamageToOpponentStandby(
        this RuleExecutionContext ctx,
        ElementType element,
        int amount,
        bool isPiercing = true
    )
    {
        var opp = ctx.Player.Opponent();
        var oppState = ctx.State.GetPlayer(opp);
        for (var slot = 0; slot < oppState.Characters.Count; slot++)
        {
            if (slot != oppState.ActiveCharacterIndex && !oppState.Characters[slot].IsDefeated)
            {
                ctx.DealDamage(opp, slot, element, amount, isPiercing);
            }
        }

        return ctx;
    }

    public static RuleExecutionContext ApplyElement(
        this RuleExecutionContext ctx,
        PlayerId targetPlayer,
        int targetSlotIndex,
        ElementType element
    ) => ctx.DealDamage(targetPlayer, targetSlotIndex, element, amount: 0);

    public static RuleExecutionContext AddSummon(
        this RuleExecutionContext ctx,
        string summonKey,
        ElementType element,
        CounterState counter,
        int maxCounterValue = 4,
        int? sourceCardId = null
    )
    {
        RuleInvariants.TryAddOrRefreshSummon(
            ctx.State,
            ctx.Player,
            sourceCardId ?? ctx.SourceCardId ?? 0,
            summonKey,
            element,
            counter,
            maxCounterValue,
            ctx.CommandSeq,
            ctx.TimestampUtc,
            ctx.EmittedEvents,
            out var updated
        );
        ctx.State = updated;
        if (ctx.Triggers is not null)
        {
            var sCtx = new TriggerContext
            {
                Hook = TriggerHook.OnSummonCreated,
                State = ctx.State,
                EmittedEvents = ctx.EmittedEvents,
                CommandSeq = ctx.CommandSeq,
                TimestampUtc = ctx.TimestampUtc,
                Player = ctx.Player,
                SummonKey = summonKey,
                Combat = ctx.Combat,
                Triggers = ctx.Triggers,
                RuleProvider = ctx.RuleProvider,
                Rng = ctx.Rng
            };
            ctx.Triggers.Fire(sCtx);
            ctx.State = sCtx.State;
        }
        return ctx;
    }

    public static RuleExecutionContext AddSupport(
        this RuleExecutionContext ctx,
        string supportKey,
        CounterState? counter = null,
        int? sourceCardId = null,
        int? replaceSlotIndex = null
    )
    {
        RuleInvariants.TryAddSupport(
            ctx.State,
            ctx.Player,
            sourceCardId ?? ctx.SourceCardId ?? 0,
            supportKey,
            counter,
            ctx.CommandSeq,
            ctx.TimestampUtc,
            ctx.EmittedEvents,
            out var updated,
            replaceSlotIndex
        );
        ctx.State = updated;
        return ctx;
    }

    public static RuleExecutionContext AddTeamStatus(
        this RuleExecutionContext ctx,
        string statusKey,
        CounterState counter,
        int maxValue = 4,
        int? sourceCardId = null,
        bool addValue = true
    )
    {
        ctx.State = RuleInvariants.AddOrRefreshTeamStatus(
            ctx.State,
            ctx.Player,
            sourceCardId ?? ctx.SourceCardId ?? 0,
            statusKey,
            counter,
            maxValue,
            ctx.CommandSeq,
            ctx.TimestampUtc,
            ctx.EmittedEvents,
            addValue
        );
        return ctx;
    }

    public static RuleExecutionContext AddCharacterStatus(
        this RuleExecutionContext ctx,
        int slotIndex,
        string statusKey,
        CounterState? counter = null,
        int? sourceCardId = null
    )
    {
        ctx.State = RuleInvariants.AddOrRefreshCharacterStatus(
            ctx.State,
            ctx.Player,
            slotIndex,
            sourceCardId ?? ctx.SourceCardId ?? 0,
            statusKey,
            counter,
            ctx.CommandSeq,
            ctx.TimestampUtc,
            ctx.EmittedEvents
        );
        return ctx;
    }

    public static RuleExecutionContext DrawCards(this RuleExecutionContext ctx, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var player = ctx.State.GetPlayer(ctx.Player);
            if (player.Deck.Count == 0)
            {
                break;
            }

            var deck = player.Deck.ToList();
            var drawn = deck[0];
            deck.RemoveAt(0);
            ctx.State = ctx.State.WithPlayer(player with { Deck = deck });
            ctx.State = RuleInvariants.AddCardToHand(
                ctx.State,
                ctx.Player,
                drawn,
                ctx.CommandSeq,
                ctx.TimestampUtc,
                ctx.EmittedEvents,
                out var burned
            );
            if (!burned && ctx.Triggers is not null)
            {
                var cCtx = new TriggerContext
                {
                    Hook = TriggerHook.OnCardAddedToHand,
                    State = ctx.State,
                    EmittedEvents = ctx.EmittedEvents,
                    CommandSeq = ctx.CommandSeq,
                    TimestampUtc = ctx.TimestampUtc,
                    Player = ctx.Player,
                    AddedCard = drawn,
                    RuleProvider = ctx.RuleProvider,
                    Rng = ctx.Rng
                };
                ctx.Triggers.Fire(cCtx);
                ctx.State = cCtx.State;
            }
        }

        return ctx;
    }

    public static RuleExecutionContext AddGeneratedCardToHand(
        this RuleExecutionContext ctx,
        int cardId,
        string originKey,
        int costReduction = 0
    )
    {
        var player = ctx.State.GetPlayer(ctx.Player);
        if (player.Hand.Count >= GameConstants.MaxHandSize)
        {
            return ctx;
        }

        var nextId = ctx.State.NextInstanceId;
        var card = new CardInstance(nextId, MaybeKnown<int>.Known(cardId), CostReduction: costReduction, IsGenerated: true, OriginKey: originKey);
        ctx.State = ctx.State with { NextInstanceId = nextId + 1 };
        ctx.State = RuleInvariants.AddCardToHand(
            ctx.State,
            ctx.Player,
            card,
            ctx.CommandSeq,
            ctx.TimestampUtc,
            ctx.EmittedEvents,
            out var burned
        );

        if (!burned && ctx.Triggers is not null)
        {
            var cCtx = new TriggerContext
            {
                Hook = TriggerHook.OnCardAddedToHand,
                State = ctx.State,
                EmittedEvents = ctx.EmittedEvents,
                CommandSeq = ctx.CommandSeq,
                TimestampUtc = ctx.TimestampUtc,
                Player = ctx.Player,
                AddedCard = card,
                RuleProvider = ctx.RuleProvider,
                Rng = ctx.Rng
            };
            ctx.Triggers.Fire(cCtx);
            ctx.State = cCtx.State;
        }

        return ctx;
    }

    public static RuleExecutionContext GenerateDice(this RuleExecutionContext ctx, params DiceType[] diceTypes)
    {
        if (diceTypes.Length == 0)
        {
            return ctx;
        }

        var player = ctx.State.GetPlayer(ctx.Player);
        var dice = player.Dice.ToList();
        var nextId = ctx.State.NextInstanceId;
        var added = new List<DieInstance>(diceTypes.Length);

        foreach (var type in diceTypes)
        {
            var die = new DieInstance(nextId++, type);
            dice.Add(die);
            added.Add(die);
        }

        ctx.State = ctx.State with { NextInstanceId = nextId };
        ctx.State = ctx.State.WithPlayer(player with { Dice = RuleInvariants.SortDice(player, dice, ctx.RuleProvider) });
        ctx.Emit(seq => new DiceRolledEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, ctx.Player, added, ctx.TimestampUtc));
        if (ctx.Triggers is not null)
        {
            var dCtx = new TriggerContext
            {
                Hook = TriggerHook.OnDiceGenerated,
                State = ctx.State,
                EmittedEvents = ctx.EmittedEvents,
                CommandSeq = ctx.CommandSeq,
                TimestampUtc = ctx.TimestampUtc,
                Player = ctx.Player,
                GeneratedDiceCount = added.Count,
                Combat = ctx.Combat,
                Triggers = ctx.Triggers,
                RuleProvider = ctx.RuleProvider,
                Rng = ctx.Rng
            };
            ctx.Triggers.Fire(dCtx);
            ctx.State = dCtx.State;
        }
        return ctx;
    }

    public static RuleExecutionContext Heal(this RuleExecutionContext ctx, int slotIndex, int amount)
    {
        ctx.State = ctx.Combat.HealCharacter(ctx.State, ctx.Player, slotIndex, amount, ctx.Player, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
        return ctx;
    }

    public static RuleExecutionContext HealActive(this RuleExecutionContext ctx, int amount) =>
        ctx.Heal(ctx.State.GetPlayer(ctx.Player).ActiveCharacterIndex, amount);

    public static RuleExecutionContext GainEnergy(this RuleExecutionContext ctx, int slotIndex, int amount, string reason = "effect")
    {
        ctx.State = ctx.Combat.ChangeEnergy(ctx.State, ctx.Player, slotIndex, amount, reason, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
        return ctx;
    }

    public static RuleExecutionContext ForceSwitch(this RuleExecutionContext ctx, PlayerId targetPlayerId, int targetSlotIndex)
    {
        var player = ctx.State.GetPlayer(targetPlayerId);
        if (targetSlotIndex < 0 || targetSlotIndex >= player.Characters.Count || player.Characters[targetSlotIndex].IsDefeated)
        {
            return ctx;
        }

        if (player.ActiveCharacterIndex == targetSlotIndex)
        {
            return ctx;
        }

        var fromSlot = player.ActiveCharacterIndex;
        var toChar = player.Characters[targetSlotIndex];
        ctx.State = ctx.State.WithPlayer(player with { ActiveCharacterIndex = targetSlotIndex });
        ctx.Emit(seq => new CharacterSwitchedEvent(
            seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, targetPlayerId, fromSlot, targetSlotIndex, toChar.CardId, IsFastAction: true, ctx.TimestampUtc));
        return ctx;
    }

    public static RuleExecutionContext PrepareSkill(
        this RuleExecutionContext ctx,
        int slotIndex,
        int skillIndex,
        int remainingTurns,
        string skillKey
    )
    {
        var cardId = ctx.State.GetPlayer(ctx.Player).Characters[slotIndex].CardId;
        ctx.State = RuleInvariants.SetPreparedSkill(
            ctx.State,
            ctx.Player,
            slotIndex,
            new PreparedSkillState(cardId, skillIndex, remainingTurns, skillKey)
        );
        return ctx;
    }

    public static RuleExecutionContext PromptChoice(
        this RuleExecutionContext ctx,
        string choiceId,
        ChoiceKind kind,
        int minSelections,
        int maxSelections,
        IReadOnlyList<int> optionIds,
        string promptKey
    )
    {
        var choice = new PendingChoice(choiceId, ctx.Player, kind, minSelections, maxSelections, optionIds, promptKey);
        ctx.State = ctx.State with { PendingChoice = choice };
        ctx.Emit(seq => new ChoiceRequestedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, ctx.Player, choice, ctx.TimestampUtc));
        return ctx;
    }
}
