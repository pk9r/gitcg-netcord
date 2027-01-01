using GitcgEngine.Commands;
using GitcgEngine.Events;
using GitcgEngine.Model;
using GitcgEngine.Rng;

namespace GitcgEngine.Engine;

/// <summary>
/// Event-sourced Genius Invokation TCG state machine (Phase 1 foundation).
/// Handles setup, mulligan, starting character selection, partial-info reveals,
/// external RNG outcome injection, concede, undo, and deterministic rebuild.
/// Combat and card-resolution commands are reserved for Phase 2+.
/// </summary>
public sealed class MatchEngine
{
    private readonly List<MatchCommand> _commands = [];
    private readonly List<MatchEvent> _events = [];
    private IMatchRng? _rng;
    private GameState _state = GameState.Empty();

    public MatchEngine()
    {
    }

    internal MatchEngine(GameState initialState, IMatchRng? rng = null)
    {
        _state = initialState;
        _rng = rng;
    }

    public GameState State => _state;

    public IReadOnlyList<MatchCommand> Commands => _commands.AsReadOnly();

    public IReadOnlyList<MatchEvent> Events => _events.AsReadOnly();

    public MatchStepResult Apply(MatchCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var nextCommandSeq = _commands.Count + 1;
        var emitted = new List<MatchEvent>();

        var result = command switch
        {
            StartMatchCommand start => ApplyStartMatch(start, nextCommandSeq, emitted),
            ResolveMulliganCommand mulligan => ApplyResolveMulligan(mulligan, nextCommandSeq, emitted),
            SelectStartingCharacterCommand select => ApplySelectStartingCharacter(select, nextCommandSeq, emitted),
            RevealHiddenCardCommand revealCard => ApplyRevealHiddenCard(revealCard, nextCommandSeq, emitted),
            RevealHiddenDieCommand revealDie => ApplyRevealHiddenDie(revealDie, nextCommandSeq, emitted),
            SupplyRngOutcomeCommand supplyRng => ApplySupplyRngOutcome(supplyRng, nextCommandSeq),
            ConcedeCommand concede => ApplyConcede(concede, nextCommandSeq, emitted),
            SubmitDiceRollCommand => RejectDeferredCommand("NOT_IMPLEMENTED_PHASE", "Dice roll resolution is deferred to Phase 2.", GamePhase.RollPhase),
            UseSkillCommand => RejectDeferredCommand("NOT_IMPLEMENTED_PHASE", "Skill resolution is deferred to Phase 2.", GamePhase.ActionPhase),
            PlayCardCommand => RejectDeferredCommand("NOT_IMPLEMENTED_PHASE", "Action card resolution is deferred to Phase 2.", GamePhase.ActionPhase),
            TuneCardCommand => RejectDeferredCommand("NOT_IMPLEMENTED_PHASE", "Card tuning is deferred to Phase 2.", GamePhase.ActionPhase),
            SwitchCharacterCommand => RejectDeferredCommand("NOT_IMPLEMENTED_PHASE", "Character switching is deferred to Phase 2.", GamePhase.ActionPhase),
            DeclareEndRoundCommand => RejectDeferredCommand("NOT_IMPLEMENTED_PHASE", "End round resolution is deferred to Phase 2.", GamePhase.ActionPhase),
            SelectNextActiveAfterDefeatCommand => RejectDeferredCommand("NOT_IMPLEMENTED_PHASE", "Post-defeat switching is deferred to Phase 2.", GamePhase.ActionPhase),
            SubmitChoiceCommand => RejectDeferredCommand("NOT_IMPLEMENTED_PHASE", "Pending choice resolution is deferred to Phase 2.", GamePhase.ActionPhase),
            _ => MatchStepResult.Failure(_state, "UNKNOWN_COMMAND", $"Unsupported command type '{command.GetType().Name}'.")
        };

        if (!result.Succeeded)
        {
            return result;
        }

        _state = result.State with { LastAcceptedCommandSequence = nextCommandSeq };
        _commands.Add(command);
        _events.AddRange(result.EmittedEvents);

        return MatchStepResult.Success(_state, result.EmittedEvents);
    }

    public bool UndoLastCommand()
    {
        if (_commands.Count == 0)
        {
            return false;
        }

        var remaining = _commands.Take(_commands.Count - 1).ToArray();
        var rebuilt = RebuildFromCommands(remaining);

        _commands.Clear();
        _commands.AddRange(rebuilt._commands);
        _events.Clear();
        _events.AddRange(rebuilt._events);
        _state = rebuilt._state;
        _rng = rebuilt._rng;
        return true;
    }

    public static MatchEngine RebuildFromCommands(IEnumerable<MatchCommand> commands)
    {
        ArgumentNullException.ThrowIfNull(commands);

        var engine = new MatchEngine();
        var index = 0;
        foreach (var command in commands)
        {
            var result = engine.Apply(command);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Failed to replay command at index {index} ({command.GetType().Name}): [{result.ErrorCode}] {result.ErrorMessage}"
                );
            }

            index++;
        }

        return engine;
    }

    private MatchStepResult ApplyStartMatch(StartMatchCommand cmd, int commandSeq, List<MatchEvent> emitted)
    {
        if (_state.Phase != GamePhase.Setup)
        {
            return MatchStepResult.Failure(_state, "INVALID_PHASE", $"Cannot start a match while in phase '{_state.Phase}'.");
        }

        if (string.IsNullOrWhiteSpace(cmd.GameVersion))
        {
            return MatchStepResult.Failure(_state, "INVALID_GAME_VERSION", "GameVersion must be a non-empty string.");
        }

        if (!cmd.P1Deck.IsValid(out var p1Err, out var p1Msg))
        {
            return MatchStepResult.Failure(_state, p1Err!, $"P1 deck invalid: {p1Msg}");
        }

        if (!cmd.P2Deck.IsValid(out var p2Err, out var p2Msg))
        {
            return MatchStepResult.Failure(_state, p2Err!, $"P2 deck invalid: {p2Msg}");
        }

        var resolvedSeed = cmd.Mode == RngMode.Simulated ? (cmd.Seed ?? 0UL) : cmd.Seed;
        IMatchRng rng = cmd.Mode == RngMode.Simulated
            ? new SeededMatchRng(resolvedSeed!.Value)
            : new ExternalMatchRng();

        var firstPlayer = cmd.InitialFirstPlayer
            ?? (rng.ChooseIndex("initial_first_player", 2) == 1 ? PlayerId.P2 : PlayerId.P1);

        var nextInstanceId = 1;
        var p1State = CreateInitialPlayer(PlayerId.P1, cmd.P1Deck, cmd.Mode, rng, ref nextInstanceId);
        var p2State = CreateInitialPlayer(PlayerId.P2, cmd.P2Deck, cmd.Mode, rng, ref nextInstanceId);

        var state = new GameState(
            GameVersion: cmd.GameVersion.Trim(),
            RngMode: cmd.Mode,
            Seed: resolvedSeed,
            Round: 0,
            Phase: GamePhase.Mulligan,
            ActivePlayer: firstPlayer,
            FirstPlayerNextRound: null,
            P1: p1State,
            P2: p2State,
            NextInstanceId: nextInstanceId,
            NextEventSequence: 1
        );

        _rng = rng;

        state = AppendEvent(
            state,
            emitted,
            seq => new MatchStartedEvent(
                seq,
                commandSeq,
                Round: 0,
                Phase: GamePhase.Mulligan,
                PlayerSide: null,
                GameVersion: state.GameVersion,
                RngMode: state.RngMode,
                Seed: state.Seed,
                FirstPlayer: firstPlayer,
                P1RoleCardIds: cmd.P1Deck.RoleCardIds.ToArray(),
                P2RoleCardIds: cmd.P2Deck.RoleCardIds.ToArray(),
                TimestampUtc: cmd.TimestampUtc
            )
        );

        state = AppendEvent(
            state,
            emitted,
            seq => new PhaseChangedEvent(
                seq,
                commandSeq,
                Round: 0,
                Phase: GamePhase.Mulligan,
                PlayerSide: null,
                PreviousPhase: GamePhase.Setup,
                TimestampUtc: cmd.TimestampUtc
            )
        );

        state = DrawCards(state, PlayerId.P1, GameConstants.OpeningHandSize, commandSeq, cmd.TimestampUtc, emitted);
        state = DrawCards(state, PlayerId.P2, GameConstants.OpeningHandSize, commandSeq, cmd.TimestampUtc, emitted);

        return MatchStepResult.Success(state, emitted);
    }

    private MatchStepResult ApplyResolveMulligan(ResolveMulliganCommand cmd, int commandSeq, List<MatchEvent> emitted)
    {
        if (_state.Phase != GamePhase.Mulligan)
        {
            return MatchStepResult.Failure(_state, "INVALID_PHASE", $"Mulligan is only valid during '{GamePhase.Mulligan}', not '{_state.Phase}'.");
        }

        var player = _state.GetPlayer(cmd.Player);
        if (player.HasCompletedMulligan)
        {
            return MatchStepResult.Failure(_state, "ALREADY_COMPLETED_MULLIGAN", $"{cmd.Player} has already completed mulligan.");
        }

        var replacedIds = cmd.ReplacedCardInstanceIds ?? [];
        if (replacedIds.Distinct().Count() != replacedIds.Count)
        {
            return MatchStepResult.Failure(_state, "DUPLICATE_CARD_INSTANCE", "ReplacedCardInstanceIds must not contain duplicates.");
        }

        if (cmd.ReplacementCardIds is not null)
        {
            if (cmd.ReplacementCardIds.Count != replacedIds.Count)
            {
                return MatchStepResult.Failure(_state, "INVALID_REPLACEMENT_CARDS", "ReplacementCardIds count must match ReplacedCardInstanceIds count.");
            }

            if (cmd.ReplacementCardIds.Any(id => id <= 0))
            {
                return MatchStepResult.Failure(_state, "INVALID_CARD_ID", "Replacement card IDs must be positive integers.");
            }
        }

        var hand = player.Hand.ToList();
        var deck = player.Deck.ToList();
        var returned = new List<CardInstance>(replacedIds.Count);

        foreach (var instanceId in replacedIds)
        {
            var idx = hand.FindIndex(c => c.InstanceId == instanceId);
            if (idx < 0)
            {
                return MatchStepResult.Failure(_state, "INVALID_CARD_INSTANCE", $"Card instance {instanceId} is not in {cmd.Player}'s hand.");
            }

            returned.Add(hand[idx]);
            hand.RemoveAt(idx);
        }

        var state = _state;
        foreach (var card in returned)
        {
            state = AppendEvent(
                state,
                emitted,
                seq => new CardDiscardedEvent(
                    seq,
                    commandSeq,
                    state.Round,
                    state.Phase,
                    cmd.Player,
                    card.InstanceId,
                    card.CardId,
                    Reason: "mulligan_return",
                    TimestampUtc: cmd.TimestampUtc
                )
            );
        }

        deck.AddRange(returned);
        if (_rng is not null && state.RngMode == RngMode.Simulated && returned.Count > 0)
        {
            _rng.Shuffle(deck);
        }

        var updatedPlayer = player with { Hand = hand, Deck = deck };
        state = state.WithPlayer(updatedPlayer);

        if (replacedIds.Count > 0)
        {
            state = DrawCards(
                state,
                cmd.Player,
                replacedIds.Count,
                commandSeq,
                cmd.TimestampUtc,
                emitted,
                explicitCardIds: cmd.ReplacementCardIds
            );
        }

        updatedPlayer = state.GetPlayer(cmd.Player) with { HasCompletedMulligan = true };
        state = state.WithPlayer(updatedPlayer);

        if (state.P1.HasCompletedMulligan && state.P2.HasCompletedMulligan)
        {
            var previousPhase = state.Phase;
            state = state with { Phase = GamePhase.SelectStartingCharacter };
            state = AppendEvent(
                state,
                emitted,
                seq => new PhaseChangedEvent(
                    seq,
                    commandSeq,
                    state.Round,
                    GamePhase.SelectStartingCharacter,
                    PlayerSide: null,
                    PreviousPhase: previousPhase,
                    TimestampUtc: cmd.TimestampUtc
                )
            );
        }

        return MatchStepResult.Success(state, emitted);
    }

    private MatchStepResult ApplySelectStartingCharacter(SelectStartingCharacterCommand cmd, int commandSeq, List<MatchEvent> emitted)
    {
        if (_state.Phase != GamePhase.SelectStartingCharacter)
        {
            return MatchStepResult.Failure(_state, "INVALID_PHASE", $"Starting character selection is only valid during '{GamePhase.SelectStartingCharacter}', not '{_state.Phase}'.");
        }

        var player = _state.GetPlayer(cmd.Player);
        if (player.HasSelectedStartingCharacter)
        {
            return MatchStepResult.Failure(_state, "ALREADY_SELECTED_STARTING_CHARACTER", $"{cmd.Player} has already selected a starting character.");
        }

        if (cmd.CharacterSlotIndex < 0 || cmd.CharacterSlotIndex >= player.Characters.Count)
        {
            return MatchStepResult.Failure(_state, "INVALID_CHARACTER_SLOT", $"Character slot {cmd.CharacterSlotIndex} is out of range.");
        }

        var character = player.Characters[cmd.CharacterSlotIndex];
        if (character.IsDefeated)
        {
            return MatchStepResult.Failure(_state, "INVALID_CHARACTER_SLOT", $"Character slot {cmd.CharacterSlotIndex} is defeated.");
        }

        var state = _state.WithPlayer(player with
        {
            ActiveCharacterIndex = cmd.CharacterSlotIndex,
            HasSelectedStartingCharacter = true
        });

        state = AppendEvent(
            state,
            emitted,
            seq => new CharacterSelectedEvent(
                seq,
                commandSeq,
                state.Round,
                state.Phase,
                cmd.Player,
                cmd.CharacterSlotIndex,
                character.CardId,
                Reason: "starting_character",
                TimestampUtc: cmd.TimestampUtc
            )
        );

        if (state.P1.HasSelectedStartingCharacter && state.P2.HasSelectedStartingCharacter)
        {
            var previousPhase = state.Phase;
            state = state with
            {
                Round = 1,
                Phase = GamePhase.RollPhase
            };

            state = AppendEvent(
                state,
                emitted,
                seq => new RoundStartedEvent(
                    seq,
                    commandSeq,
                    Round: 1,
                    Phase: GamePhase.RollPhase,
                    PlayerSide: null,
                    FirstPlayer: state.ActivePlayer,
                    TimestampUtc: cmd.TimestampUtc
                )
            );

            state = AppendEvent(
                state,
                emitted,
                seq => new PhaseChangedEvent(
                    seq,
                    commandSeq,
                    Round: 1,
                    Phase: GamePhase.RollPhase,
                    PlayerSide: null,
                    PreviousPhase: previousPhase,
                    TimestampUtc: cmd.TimestampUtc
                )
            );
        }

        return MatchStepResult.Success(state, emitted);
    }

    private MatchStepResult ApplyRevealHiddenCard(RevealHiddenCardCommand cmd, int commandSeq, List<MatchEvent> emitted)
    {
        if (_state.Phase == GamePhase.Setup)
        {
            return MatchStepResult.Failure(_state, "INVALID_PHASE", "Cannot reveal cards before a match starts.");
        }

        if (cmd.CardId <= 0)
        {
            return MatchStepResult.Failure(_state, "INVALID_CARD_ID", "CardId must be a positive integer.");
        }

        var player = _state.GetPlayer(cmd.Player);
        if (TryRevealInZone(player.Hand, cmd.CardInstanceId, cmd.CardId, out var newHand, out var changed, out var conflict))
        {
            return FinalizeCardReveal(player with { Hand = newHand }, cmd, commandSeq, changed, emitted);
        }

        if (conflict)
        {
            return MatchStepResult.Failure(_state, "REVEAL_CONFLICT", $"Card instance {cmd.CardInstanceId} is already known with a different CardId.");
        }

        if (TryRevealInZone(player.Deck, cmd.CardInstanceId, cmd.CardId, out var newDeck, out changed, out conflict))
        {
            return FinalizeCardReveal(player with { Deck = newDeck }, cmd, commandSeq, changed, emitted);
        }

        if (conflict)
        {
            return MatchStepResult.Failure(_state, "REVEAL_CONFLICT", $"Card instance {cmd.CardInstanceId} is already known with a different CardId.");
        }

        if (TryRevealInZone(player.DiscardPile, cmd.CardInstanceId, cmd.CardId, out var newDiscard, out changed, out conflict))
        {
            return FinalizeCardReveal(player with { DiscardPile = newDiscard }, cmd, commandSeq, changed, emitted);
        }

        if (conflict)
        {
            return MatchStepResult.Failure(_state, "REVEAL_CONFLICT", $"Card instance {cmd.CardInstanceId} is already known with a different CardId.");
        }

        return MatchStepResult.Failure(_state, "CARD_INSTANCE_NOT_FOUND", $"Card instance {cmd.CardInstanceId} was not found for {cmd.Player}.");
    }

    private MatchStepResult FinalizeCardReveal(
        PlayerState updatedPlayer,
        RevealHiddenCardCommand cmd,
        int commandSeq,
        bool changed,
        List<MatchEvent> emitted
    )
    {
        var state = _state.WithPlayer(updatedPlayer);
        if (changed)
        {
            state = AppendEvent(
                state,
                emitted,
                seq => new CardRevealedEvent(
                    seq,
                    commandSeq,
                    state.Round,
                    state.Phase,
                    cmd.Player,
                    cmd.CardInstanceId,
                    cmd.CardId,
                    TimestampUtc: cmd.TimestampUtc
                )
            );
        }

        return MatchStepResult.Success(state, emitted);
    }

    private MatchStepResult ApplyRevealHiddenDie(RevealHiddenDieCommand cmd, int commandSeq, List<MatchEvent> emitted)
    {
        if (_state.Phase == GamePhase.Setup)
        {
            return MatchStepResult.Failure(_state, "INVALID_PHASE", "Cannot reveal dice before a match starts.");
        }

        if (cmd.ActualType == DiceType.Unknown)
        {
            return MatchStepResult.Failure(_state, "INVALID_DIE_TYPE", "ActualType must be a concrete die type, not Unknown.");
        }

        var player = _state.GetPlayer(cmd.Player);
        var dice = player.Dice.ToList();
        var index = dice.FindIndex(d => d.DieId == cmd.DieId);
        if (index < 0)
        {
            return MatchStepResult.Failure(_state, "DIE_NOT_FOUND", $"Die {cmd.DieId} was not found for {cmd.Player}.");
        }

        var existing = dice[index];
        if (existing.Type != DiceType.Unknown && existing.Type != cmd.ActualType)
        {
            return MatchStepResult.Failure(_state, "REVEAL_CONFLICT", $"Die {cmd.DieId} is already known as '{existing.Type}', not '{cmd.ActualType}'.");
        }

        var state = _state;
        if (existing.Type == DiceType.Unknown)
        {
            dice[index] = existing with { Type = cmd.ActualType };
            state = state.WithPlayer(player with { Dice = dice });
            state = AppendEvent(
                state,
                emitted,
                seq => new DieRevealedEvent(
                    seq,
                    commandSeq,
                    state.Round,
                    state.Phase,
                    cmd.Player,
                    cmd.DieId,
                    cmd.ActualType,
                    TimestampUtc: cmd.TimestampUtc
                )
            );
        }

        return MatchStepResult.Success(state, emitted);
    }

    private MatchStepResult ApplySupplyRngOutcome(SupplyRngOutcomeCommand cmd, int commandSeq)
    {
        if (_state.Phase is GamePhase.Setup or GamePhase.Finished)
        {
            return MatchStepResult.Failure(_state, "INVALID_PHASE", $"Cannot supply RNG outcomes during phase '{_state.Phase}'.");
        }

        if (_rng is not ExternalMatchRng externalRng)
        {
            return MatchStepResult.Failure(_state, "INVALID_RNG_MODE", "SupplyRngOutcomeCommand is only valid in External RNG mode.");
        }

        if (cmd.QueuedDrawCardIds is not null)
        {
            if (cmd.Player is null)
            {
                return MatchStepResult.Failure(_state, "MISSING_PLAYER", "Player must be specified when supplying queued draw card IDs.");
            }

            if (cmd.QueuedDrawCardIds.Any(id => id <= 0))
            {
                return MatchStepResult.Failure(_state, "INVALID_CARD_ID", "Queued draw card IDs must be positive integers.");
            }

            externalRng.EnqueueDraws(cmd.Player.Value, cmd.QueuedDrawCardIds);
        }

        if (cmd.QueuedDiceRoll is not null)
        {
            if (cmd.Player is null)
            {
                return MatchStepResult.Failure(_state, "MISSING_PLAYER", "Player must be specified when supplying queued dice rolls.");
            }

            externalRng.EnqueueDiceRoll(cmd.Player.Value, cmd.QueuedDiceRoll);
        }

        if (cmd.QueuedChoiceIndex is not null)
        {
            if (cmd.QueuedChoiceIndex.Value < 0)
            {
                return MatchStepResult.Failure(_state, "INVALID_CHOICE_INDEX", "Queued choice index must be non-negative.");
            }

            externalRng.EnqueueChoiceIndex(cmd.QueuedChoiceIndex.Value);
        }

        return MatchStepResult.Success(_state, []);
    }

    private MatchStepResult ApplyConcede(ConcedeCommand cmd, int commandSeq, List<MatchEvent> emitted)
    {
        if (_state.Phase == GamePhase.Setup)
        {
            return MatchStepResult.Failure(_state, "INVALID_PHASE", "Cannot concede before a match starts.");
        }

        if (_state.Phase == GamePhase.Finished)
        {
            return MatchStepResult.Failure(_state, "MATCH_ALREADY_FINISHED", "Match has already ended.");
        }

        var previousPhase = _state.Phase;
        var winner = cmd.Player.Opponent();
        var state = _state with
        {
            Phase = GamePhase.Finished,
            Winner = winner,
            EndReason = "concede"
        };

        state = AppendEvent(
            state,
            emitted,
            seq => new PhaseChangedEvent(
                seq,
                commandSeq,
                state.Round,
                GamePhase.Finished,
                cmd.Player,
                PreviousPhase: previousPhase,
                TimestampUtc: cmd.TimestampUtc
            )
        );

        state = AppendEvent(
            state,
            emitted,
            seq => new MatchEndedEvent(
                seq,
                commandSeq,
                state.Round,
                GamePhase.Finished,
                cmd.Player,
                Winner: winner,
                Reason: "concede",
                TimestampUtc: cmd.TimestampUtc
            )
        );

        return MatchStepResult.Success(state, emitted);
    }

    private MatchStepResult RejectDeferredCommand(string errorCode, string message, GamePhase expectedPhase)
    {
        if (_state.Phase != expectedPhase)
        {
            return MatchStepResult.Failure(
                _state,
                "INVALID_PHASE",
                $"Command requires phase '{expectedPhase}', but match is in '{_state.Phase}'."
            );
        }

        return MatchStepResult.Failure(_state, errorCode, message);
    }

    private static PlayerState CreateInitialPlayer(
        PlayerId id,
        DeckSetup setup,
        RngMode mode,
        IMatchRng rng,
        ref int nextInstanceId
    )
    {
        var characters = setup.RoleCardIds
            .Select((cardId, slot) => CharacterState.CreateInitial(slot, cardId))
            .ToArray();

        var deckCards = new List<CardInstance>(setup.ActionCardIds.Count);
        if (mode == RngMode.Simulated)
        {
            var shuffledIds = setup.ActionCardIds.ToList();
            rng.Shuffle(shuffledIds);
            foreach (var cardId in shuffledIds)
            {
                deckCards.Add(new CardInstance(nextInstanceId++, MaybeKnown<int>.Known(cardId)));
            }
        }
        else if (setup.IsActionOrderKnown)
        {
            foreach (var cardId in setup.ActionCardIds)
            {
                deckCards.Add(new CardInstance(nextInstanceId++, MaybeKnown<int>.Known(cardId)));
            }
        }
        else
        {
            for (var i = 0; i < setup.ActionCardIds.Count; i++)
            {
                deckCards.Add(new CardInstance(nextInstanceId++, MaybeKnown<int>.Unknown));
            }
        }

        return new PlayerState(
            Id: id,
            ActiveCharacterIndex: -1,
            Characters: characters,
            Hand: [],
            Deck: deckCards,
            DiscardPile: [],
            Dice: [],
            Summons: [],
            Supports: [],
            TeamStatuses: []
        );
    }

    private GameState DrawCards(
        GameState state,
        PlayerId playerId,
        int count,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        IReadOnlyList<int>? explicitCardIds = null
    )
    {
        var player = state.GetPlayer(playerId);
        var deck = player.Deck.ToList();
        var hand = player.Hand.ToList();
        var discard = player.DiscardPile.ToList();

        for (var i = 0; i < count; i++)
        {
            if (deck.Count == 0)
            {
                break;
            }

            var drawn = deck[0];
            deck.RemoveAt(0);

            if (explicitCardIds is not null)
            {
                drawn = drawn with { CardId = MaybeKnown<int>.Known(explicitCardIds[i]) };
            }
            else if (!drawn.CardId.IsKnown && state.RngMode == RngMode.External && _rng is not null)
            {
                var queued = _rng.NextDrawCardId(playerId);
                if (queued.IsKnown)
                {
                    drawn = drawn with { CardId = queued };
                }
            }

            var burned = hand.Count >= GameConstants.MaxHandSize;
            if (burned)
            {
                discard.Add(drawn);
            }
            else
            {
                hand.Add(drawn);
            }

            state = AppendEvent(
                state,
                emitted,
                seq => new CardDrawnEvent(
                    seq,
                    commandSeq,
                    state.Round,
                    state.Phase,
                    playerId,
                    drawn.InstanceId,
                    drawn.CardId,
                    OverdrawnBurned: burned,
                    TimestampUtc: timestampUtc
                )
            );
        }

        return state.WithPlayer(player with
        {
            Deck = deck,
            Hand = hand,
            DiscardPile = discard
        });
    }

    private static bool TryRevealInZone(
        IReadOnlyList<CardInstance> zone,
        int instanceId,
        int cardId,
        out List<CardInstance> updated,
        out bool changed,
        out bool conflict
    )
    {
        updated = zone.ToList();
        changed = false;
        conflict = false;

        var idx = updated.FindIndex(c => c.InstanceId == instanceId);
        if (idx < 0)
        {
            return false;
        }

        var existing = updated[idx];
        if (existing.CardId.TryGetValue(out var knownId))
        {
            if (knownId != cardId)
            {
                conflict = true;
                return false;
            }

            return true;
        }

        updated[idx] = existing with { CardId = MaybeKnown<int>.Known(cardId) };
        changed = true;
        return true;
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
