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
        out GameState updatedState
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
            target = existing with { Counter = counter with { Value = newValue } };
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

            target = new SummonInstance(state.NextInstanceId, sourceCardId, summonKey, element, counter);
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

    private static PlayerState ResetPlayerFullness(PlayerState player) =>
        player with
        {
            Characters = player.Characters.Select(c => c.IsFullThisRound ? c with { IsFullThisRound = false } : c).ToArray()
        };
}
