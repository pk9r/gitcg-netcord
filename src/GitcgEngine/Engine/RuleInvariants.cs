using GitcgEngine.Events;
using GitcgEngine.Model;

namespace GitcgEngine.Engine;

public static class CoreStatusKeys
{
    public const string Frozen = "frozen";
    public const string CrystallizeShield = "crystallize_shield";
    public const string DendroCore = "dendro_core";
    public const string CatalyzingField = "catalyzing_field";
    public const string BurningFlame = "burning_flame";
}

public static class RuleInvariants
{
    public static GameState AddCardToHand(
        GameState state,
        PlayerId playerId,
        CardInstance card,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        out bool overdrawnBurned
    )
    {
        var player = state.GetPlayer(playerId);
        if (player.Hand.Count >= GameConstants.MaxHandSize)
        {
            overdrawnBurned = true;
            var discard = player.DiscardPile.ToList();
            discard.Add(card);
            state = state.WithPlayer(player with { DiscardPile = discard });
        }
        else
        {
            overdrawnBurned = false;
            var hand = player.Hand.ToList();
            hand.Add(card);
            state = state.WithPlayer(player with { Hand = hand });
        }

        var seq = state.NextEventSequence;
        emitted.Add(new CardDrawnEvent(
            seq,
            commandSeq,
            state.Round,
            state.Phase,
            playerId,
            card.InstanceId,
            card.CardId,
            OverdrawnBurned: overdrawnBurned,
            TimestampUtc: timestampUtc
        ));
        return state with { NextEventSequence = seq + 1 };
    }

    public static bool TryAddOrRefreshSummon(
        GameState state,
        PlayerId playerId,
        int sourceCardId,
        string summonKey,
        ElementType element,
        CounterState counter,
        int maxCounterValue,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        out GameState updatedState,
        int? effectValue = null,
        TriggerBus? triggers = null,
        CombatPipeline? combat = null,
        IMatchRuleProvider? ruleProvider = null,
        GitcgEngine.Rng.IMatchRng? rng = null
    )
    {
        var player = state.GetPlayer(playerId);
        var summons = player.Summons.ToList();
        var existingIdx = summons.FindIndex(s => string.Equals(s.SummonKey, summonKey, StringComparison.Ordinal));

        SummonInstance target;
        string action;
        if (existingIdx >= 0)
        {
            var existing = summons[existingIdx];
            var newValue = Math.Min(maxCounterValue, (existing.Counter?.Value ?? 0) + counter.Value);
            target = existing with
            {
                Counter = counter with { Value = newValue },
                EffectValue = effectValue ?? existing.EffectValue
            };
            summons[existingIdx] = target;
            action = "updated";
        }
        else
        {
            if (summons.Count >= GameConstants.MaxSummons)
            {
                updatedState = state;
                return false;
            }

            target = new SummonInstance(state.NextInstanceId, sourceCardId, summonKey, element, counter, effectValue);
            state = state with { NextInstanceId = state.NextInstanceId + 1 };
            summons.Add(target);
            action = "added";
        }

        updatedState = state.WithPlayer(player with { Summons = summons });
        var seq = updatedState.NextEventSequence;
        emitted.Add(new SummonChangedEvent(
            seq,
            commandSeq,
            updatedState.Round,
            updatedState.Phase,
            playerId,
            action,
            target,
            TimestampUtc: timestampUtc
        ));
        updatedState = updatedState with { NextEventSequence = seq + 1 };

        if (triggers is not null && action == "added")
        {
            var enterCtx = new TriggerContext
            {
                Hook = TriggerHook.OnSummonCreated,
                State = updatedState,
                EmittedEvents = emitted,
                CommandSeq = commandSeq,
                TimestampUtc = timestampUtc,
                Player = playerId,
                SummonKey = summonKey,
                Combat = combat,
                Triggers = triggers,
                RuleProvider = ruleProvider,
                Rng = rng
            };
            triggers.Fire(enterCtx);
            updatedState = enterCtx.State;
        }

        return true;
    }

    public static bool TryAddSupport(
        GameState state,
        PlayerId playerId,
        int sourceCardId,
        string supportKey,
        CounterState? counter,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        out GameState updatedState,
        int? replaceSlotIndex = null
    )
    {
        var player = state.GetPlayer(playerId);
        var supports = player.Supports.ToList();

        if (supports.Count >= GameConstants.MaxSupports)
        {
            if (replaceSlotIndex is null || replaceSlotIndex.Value < 0 || replaceSlotIndex.Value >= supports.Count)
            {
                updatedState = state;
                return false;
            }

            var removed = supports[replaceSlotIndex.Value];
            var removeSeq = state.NextEventSequence;
            emitted.Add(new SupportChangedEvent(
                removeSeq,
                commandSeq,
                state.Round,
                state.Phase,
                playerId,
                "removed",
                removed,
                TimestampUtc: timestampUtc
            ));
            state = state with { NextEventSequence = removeSeq + 1 };
            supports.RemoveAt(replaceSlotIndex.Value);
        }

        var added = new SupportInstance(state.NextInstanceId, sourceCardId, supportKey, counter);
        state = state with { NextInstanceId = state.NextInstanceId + 1 };
        supports.Add(added);

        updatedState = state.WithPlayer(player with { Supports = supports });
        var seq = updatedState.NextEventSequence;
        emitted.Add(new SupportChangedEvent(
            seq,
            commandSeq,
            updatedState.Round,
            updatedState.Phase,
            playerId,
            "added",
            added,
            TimestampUtc: timestampUtc
        ));
        updatedState = updatedState with { NextEventSequence = seq + 1 };
        return true;
    }

    public static GameState AddOrRefreshTeamStatus(
        GameState state,
        PlayerId playerId,
        int sourceCardId,
        string statusKey,
        CounterState counter,
        int maxValue,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        bool addValue = true
    )
    {
        var player = state.GetPlayer(playerId);
        var statuses = player.TeamStatuses.ToList();
        var existingIdx = statuses.FindIndex(s => string.Equals(s.StatusKey, statusKey, StringComparison.Ordinal));

        StatusInstance target;
        string action;
        if (existingIdx >= 0)
        {
            var existing = statuses[existingIdx];
            var newValue = addValue
                ? Math.Min(maxValue, (existing.Counter?.Value ?? 0) + counter.Value)
                : Math.Min(maxValue, Math.Max(existing.Counter?.Value ?? 0, counter.Value));
            target = existing with { Counter = counter with { Value = newValue } };
            statuses[existingIdx] = target;
            action = "updated";
        }
        else
        {
            target = new StatusInstance(state.NextInstanceId, sourceCardId, statusKey, counter);
            state = state with { NextInstanceId = state.NextInstanceId + 1 };
            statuses.Add(target);
            action = "added";
        }

        state = state.WithPlayer(player with { TeamStatuses = statuses });
        var seq = state.NextEventSequence;
        emitted.Add(new StatusChangedEvent(
            seq,
            commandSeq,
            state.Round,
            state.Phase,
            playerId,
            action,
            target,
            CharacterSlotIndex: null,
            TimestampUtc: timestampUtc
        ));
        return state with { NextEventSequence = seq + 1 };
    }

    public static GameState AddOrRefreshCharacterStatus(
        GameState state,
        PlayerId playerId,
        int characterSlotIndex,
        int sourceCardId,
        string statusKey,
        CounterState? counter,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted
    )
    {
        var player = state.GetPlayer(playerId);
        var characters = player.Characters.ToList();
        var ch = characters[characterSlotIndex];
        var statuses = ch.EffectiveStatuses.ToList();
        var idx = statuses.FindIndex(s => string.Equals(s.StatusKey, statusKey, StringComparison.Ordinal));

        StatusInstance target;
        string action;
        if (idx >= 0)
        {
            target = statuses[idx] with { Counter = counter ?? statuses[idx].Counter };
            statuses[idx] = target;
            action = "updated";
        }
        else
        {
            target = new StatusInstance(state.NextInstanceId, sourceCardId, statusKey, counter);
            state = state with { NextInstanceId = state.NextInstanceId + 1 };
            statuses.Add(target);
            action = "added";
        }

        characters[characterSlotIndex] = ch with { Statuses = statuses };
        state = state.WithPlayer(player with { Characters = characters });
        var seq = state.NextEventSequence;
        emitted.Add(new StatusChangedEvent(
            seq,
            commandSeq,
            state.Round,
            state.Phase,
            playerId,
            action,
            target,
            CharacterSlotIndex: characterSlotIndex,
            TimestampUtc: timestampUtc
        ));
        return state with { NextEventSequence = seq + 1 };
    }

    public static CounterState? DecrementCounter(CounterState? counter, CounterKind matchingKind, int amount = 1)
    {
        if (counter is null || counter.Kind != matchingKind)
        {
            return counter;
        }

        var next = counter.Value - amount;
        return next <= 0 ? null : counter with { Value = next };
    }

    public static bool CanPlayFood(CharacterState character) =>
        !character.IsDefeated && !character.IsFullThisRound;

    public static GameState MarkCharacterFull(GameState state, PlayerId playerId, int slotIndex)
    {
        var player = state.GetPlayer(playerId);
        var characters = player.Characters.ToList();
        characters[slotIndex] = characters[slotIndex] with { IsFullThisRound = true };
        return state.WithPlayer(player with { Characters = characters });
    }

    public static GameState ResetAllFullness(GameState state) =>
        state with
        {
            P1 = ResetPlayerFullness(state.P1),
            P2 = ResetPlayerFullness(state.P2)
        };

    public static bool CanPlayArcaneLegend(PlayerState player) => !player.UsedArcaneLegend;

    public static bool IsCharacterFrozen(CharacterState character) =>
        character.EffectiveStatuses.Any(s => string.Equals(s.StatusKey, CoreStatusKeys.Frozen, StringComparison.Ordinal));

    public static GameState SetPreparedSkill(
        GameState state,
        PlayerId playerId,
        int slotIndex,
        PreparedSkillState? preparedSkill
    )
    {
        var player = state.GetPlayer(playerId);
        var characters = player.Characters.ToList();
        characters[slotIndex] = characters[slotIndex] with { PreparedSkill = preparedSkill };
        return state.WithPlayer(player with { Characters = characters });
    }

    public static GameState MarkUsedThisRound(GameState state, PlayerId playerId, string key)
    {
        var player = state.GetPlayer(playerId);
        var keys = player.EffectiveUsedThisRoundKeys.ToList();
        if (!keys.Contains(key, StringComparer.Ordinal))
        {
            keys.Add(key);
        }

        return state.WithPlayer(player with { UsedThisRoundKeys = keys });
    }

    public static int CountUsedThisRound(PlayerState player, string prefix) =>
        player.EffectiveUsedThisRoundKeys.Count(k => k.StartsWith(prefix, StringComparison.Ordinal));

    public static GameState MarkUsedThisRoundIndexed(GameState state, PlayerId playerId, string prefix, out int countNow)
    {
        var player = state.GetPlayer(playerId);
        var keys = player.EffectiveUsedThisRoundKeys.ToList();
        countNow = keys.Count(k => k.StartsWith(prefix, StringComparison.Ordinal)) + 1;
        keys.Add($"{prefix}#{countNow}");
        return state.WithPlayer(player with { UsedThisRoundKeys = keys });
    }

    public static GameState RemoveTeamStatus(
        GameState state,
        PlayerId playerId,
        string statusKey,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted
    )
    {
        var player = state.GetPlayer(playerId);
        var statuses = player.TeamStatuses.ToList();
        var idx = statuses.FindIndex(s => string.Equals(s.StatusKey, statusKey, StringComparison.Ordinal));
        if (idx < 0)
        {
            return state;
        }

        var removed = statuses[idx];
        statuses.RemoveAt(idx);
        state = state.WithPlayer(player with { TeamStatuses = statuses });
        var seq = state.NextEventSequence;
        emitted.Add(new StatusChangedEvent(seq, commandSeq, state.Round, state.Phase, playerId, "removed", removed, null, timestampUtc));
        return state with { NextEventSequence = seq + 1 };
    }

    public static GameState RemoveCharacterStatus(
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
        if (slotIndex < 0 || slotIndex >= player.Characters.Count)
        {
            return state;
        }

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
        var seq = state.NextEventSequence;
        emitted.Add(new StatusChangedEvent(seq, commandSeq, state.Round, state.Phase, playerId, "removed", removed, slotIndex, timestampUtc));
        return state with { NextEventSequence = seq + 1 };
    }

    public static GameState DecrementOrRemoveCharacterStatus(
        GameState state,
        PlayerId playerId,
        int slotIndex,
        string statusKey,
        int amount,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        out bool consumed
    )
    {
        consumed = false;
        var player = state.GetPlayer(playerId);
        if (slotIndex < 0 || slotIndex >= player.Characters.Count)
        {
            return state;
        }

        var characters = player.Characters.ToList();
        var ch = characters[slotIndex];
        var statuses = ch.EffectiveStatuses.ToList();
        var idx = statuses.FindIndex(s => string.Equals(s.StatusKey, statusKey, StringComparison.Ordinal));
        if (idx < 0)
        {
            return state;
        }

        consumed = true;
        var existing = statuses[idx];
        var nextCounter = existing.Counter is null ? null : DecrementCounter(existing.Counter, existing.Counter.Kind, amount);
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

        characters[slotIndex] = ch with { Statuses = statuses };
        state = state.WithPlayer(player with { Characters = characters });
        var seq = state.NextEventSequence;
        emitted.Add(new StatusChangedEvent(seq, commandSeq, state.Round, state.Phase, playerId, action, emittedStatus, slotIndex, timestampUtc));
        return state with { NextEventSequence = seq + 1 };
    }

    public static GameState DecrementOrRemoveTeamStatus(
        GameState state,
        PlayerId playerId,
        string statusKey,
        int amount,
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
        var nextCounter = existing.Counter is null ? null : DecrementCounter(existing.Counter, existing.Counter.Kind, amount);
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
        var seq = state.NextEventSequence;
        emitted.Add(new StatusChangedEvent(seq, commandSeq, state.Round, state.Phase, playerId, action, emittedStatus, null, timestampUtc));
        return state with { NextEventSequence = seq + 1 };
    }

    public static GameState RemoveSupportByInstanceId(
        GameState state,
        PlayerId playerId,
        int instanceId,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        TriggerBus? triggers = null
    )
    {
        var player = state.GetPlayer(playerId);
        var supports = player.Supports.ToList();
        var idx = supports.FindIndex(s => s.InstanceId == instanceId);
        if (idx < 0)
        {
            return state;
        }

        var removed = supports[idx];
        var emittedRemoved = removed.Counter?.Kind == CounterKind.Usage && removed.Counter.Value > 0
            ? removed with { Counter = removed.Counter with { Value = 0 } }
            : removed;
        supports.RemoveAt(idx);
        state = state.WithPlayer(player with
        {
            Supports = supports,
            DiscardedSupportsCount = player.DiscardedSupportsCount + 1
        });
        var seq = state.NextEventSequence;
        emitted.Add(new SupportChangedEvent(seq, commandSeq, state.Round, state.Phase, playerId, "removed", emittedRemoved, timestampUtc));
        state = state with { NextEventSequence = seq + 1 };

        if (triggers is not null)
        {
            var ctx = new TriggerContext
            {
                Hook = TriggerHook.OnSupportDiscarded,
                State = state,
                EmittedEvents = emitted,
                CommandSeq = commandSeq,
                TimestampUtc = timestampUtc,
                Player = playerId
            };
            triggers.Fire(ctx);
            state = ctx.State;
        }

        return state;
    }

    public static GameState RemoveSummonByInstanceId(
        GameState state,
        PlayerId playerId,
        int instanceId,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        TriggerBus? triggers = null
    )
    {
        var player = state.GetPlayer(playerId);
        var summons = player.Summons.ToList();
        var idx = summons.FindIndex(s => s.InstanceId == instanceId);
        if (idx < 0)
        {
            return state;
        }

        var removed = summons[idx];
        var emittedRemoved = removed.Counter?.Kind == CounterKind.Usage && removed.Counter.Value > 0
            ? removed with { Counter = removed.Counter with { Value = 0 } }
            : removed;
        summons.RemoveAt(idx);
        state = state.WithPlayer(player with
        {
            Summons = summons,
            DiscardedSummonsCount = player.DiscardedSummonsCount + 1
        });
        var seq = state.NextEventSequence;
        emitted.Add(new SummonChangedEvent(seq, commandSeq, state.Round, state.Phase, playerId, "removed", emittedRemoved, timestampUtc));
        state = state with { NextEventSequence = seq + 1 };

        if (triggers is not null)
        {
            var ctx = new TriggerContext
            {
                Hook = TriggerHook.OnSummonDiscarded,
                State = state,
                EmittedEvents = emitted,
                CommandSeq = commandSeq,
                TimestampUtc = timestampUtc,
                Player = playerId,
                SummonKey = removed.SummonKey
            };
            triggers.Fire(ctx);
            state = ctx.State;
        }

        return state;
    }

    public static int FindMostInjuredSlot(PlayerState player)
    {
        var bestSlot = -1;
        var maxMissing = -1;
        foreach (var ch in player.Characters)
        {
            if (ch.IsDefeated) continue;
            var missing = ch.MaxHp - ch.Hp;
            if (missing > maxMissing)
            {
                maxMissing = missing;
                bestSlot = ch.SlotIndex;
            }
        }

        return bestSlot;
    }

    public static int FindLeastInjuredSlot(PlayerState player)
    {
        var bestSlot = -1;
        var minMissing = int.MaxValue;
        foreach (var ch in player.Characters)
        {
            if (ch.IsDefeated) continue;
            var missing = ch.MaxHp - ch.Hp;
            if (missing < minMissing)
            {
                minMissing = missing;
                bestSlot = ch.SlotIndex;
            }
        }

        return bestSlot;
    }

    public static GameState TransformCharacterCardId(
        GameState state,
        PlayerId playerId,
        int slotIndex,
        int newCardId
    )
    {
        var p = state.GetPlayer(playerId);
        if (slotIndex < 0 || slotIndex >= p.Characters.Count) return state;
        var chars = p.Characters.ToList();
        chars[slotIndex] = chars[slotIndex] with { CardId = newCardId };
        return state.WithPlayer(p with { Characters = chars });
    }

    public static GameState TransformSummon(
        GameState state,
        PlayerId playerId,
        string fromSummonKey,
        string toSummonKey,
        int toSourceCardId,
        ElementType toElement,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted
    )
    {
        var p = state.GetPlayer(playerId);
        var list = p.Summons.ToList();
        var idx = list.FindIndex(s => string.Equals(s.SummonKey, fromSummonKey, StringComparison.Ordinal));
        if (idx < 0) return state;
        var updated = list[idx] with
        {
            SummonKey = toSummonKey,
            SourceCardId = toSourceCardId,
            Element = toElement
        };
        list[idx] = updated;
        state = state.WithPlayer(p with { Summons = list });
        var seq = state.NextEventSequence;
        emitted.Add(new SummonChangedEvent(seq, commandSeq, state.Round, state.Phase, playerId, "updated", updated, timestampUtc));
        return state with { NextEventSequence = seq + 1 };
    }

    public static int FindLowestHpAliveSlot(PlayerState player)
    {
        var bestSlot = -1;
        var lowestHp = int.MaxValue;
        foreach (var ch in player.Characters)
        {
            if (ch.IsDefeated) continue;
            if (ch.Hp < lowestHp)
            {
                lowestHp = ch.Hp;
                bestSlot = ch.SlotIndex;
            }
        }

        return bestSlot;
    }

    public static int FindHighestHpAliveSlot(PlayerState player)
    {
        var bestSlot = -1;
        var highestHp = -1;
        foreach (var ch in player.Characters)
        {
            if (ch.IsDefeated) continue;
            if (ch.Hp > highestHp)
            {
                highestHp = ch.Hp;
                bestSlot = ch.SlotIndex;
            }
        }

        return bestSlot;
    }

    public static int FindNextAliveStandbySlot(PlayerState player, int currentSlot)
    {
        var count = player.Characters.Count;
        for (var offset = 1; offset < count; offset++)
        {
            var slot = (currentSlot + offset) % count;
            if (!player.Characters[slot].IsDefeated)
            {
                return slot;
            }
        }

        return currentSlot;
    }

    public static GameState TickPreparedSkill(GameState state, PlayerId playerId, int slotIndex, out bool readyToTrigger, out PreparedSkillState? triggered)
    {
        readyToTrigger = false;
        triggered = null;

        var player = state.GetPlayer(playerId);
        var ch = player.Characters[slotIndex];
        if (ch.PreparedSkill is null)
        {
            return state;
        }

        var remaining = ch.PreparedSkill.RemainingTurns - 1;
        if (remaining <= 0)
        {
            readyToTrigger = true;
            triggered = ch.PreparedSkill;
            return SetPreparedSkill(state, playerId, slotIndex, null);
        }

        return SetPreparedSkill(state, playerId, slotIndex, ch.PreparedSkill with { RemainingTurns = remaining });
    }

    /// <summary>
    /// Sorts dice in official GITCG / piovium order:
    /// Omni first, Unknown last, then count descending, active character element priority,
    /// alive teammate element priority, official element order, and DieId ascending.
    /// </summary>
    public static DieInstance[] SortDice(
        PlayerState player,
        IReadOnlyList<DieInstance> dice,
        IMatchRuleProvider? ruleProvider = null
    )
    {
        if (dice.Count <= 1)
        {
            return dice.Count == 0 ? [] : [dice[0]];
        }

        var counts = new Dictionary<DiceType, int>();
        foreach (var die in dice)
        {
            counts[die.Type] = counts.TryGetValue(die.Type, out var c) ? c + 1 : 1;
        }

        DiceType? activeDiceType = null;
        var teamDiceTypes = new HashSet<DiceType>();
        if (ruleProvider is not null)
        {
            foreach (var ch in player.Characters)
            {
                if (ch.IsDefeated) continue;
                var elem = ruleProvider.GetCharacterElement(ch.CardId);
                if (!elem.HasValue || elem.Value is ElementType.None or ElementType.Physical) continue;
                var dt = DicePaymentValidator.ToDiceType(elem.Value);
                if (ch.SlotIndex == player.ActiveCharacterIndex)
                {
                    activeDiceType = dt;
                }
                else
                {
                    teamDiceTypes.Add(dt);
                }
            }
        }

        return dice
            .OrderBy(d => d.Type == DiceType.Omni ? 0 : d.Type == DiceType.Unknown ? 2 : 1)
            .ThenByDescending(d => d.Type is DiceType.Omni or DiceType.Unknown ? 0 : counts[d.Type])
            .ThenBy(d =>
                d.Type == activeDiceType ? 0
                : teamDiceTypes.Contains(d.Type) ? 1
                : 2)
            .ThenBy(d => (int)d.Type)
            .ThenBy(d => d.DieId)
            .ToArray();
    }

    private static PlayerState ResetPlayerFullness(PlayerState player) =>
        player with
        {
            Characters = player.Characters.Select(c => c.IsFullThisRound ? c with { IsFullThisRound = false } : c).ToArray()
        };
}
