using GitcgEngine.Commands;
using GitcgEngine.Events;
using GitcgEngine.Model;
using GitcgEngine.Rng;

namespace GitcgEngine.Engine;

/// <summary>
/// Event-sourced Genius Invokation TCG state machine.
/// Supports setup, mulligan, starting character selection, RollPhase, ActionPhase,
/// EndPhase, combat/reactions via <see cref="CombatPipeline"/>, hooks via <see cref="TriggerBus"/>,
/// partial-info reveals, pending choices, external RNG injection, undo, and deterministic rebuild.
/// </summary>
public sealed class MatchEngine
{
    private readonly List<MatchCommand> _commands = [];
    private readonly List<MatchEvent> _events = [];
    private readonly Stack<MatchCommand> _redoStack = [];
    private readonly IMatchRuleProvider? _ruleProvider;
    private readonly CombatPipeline _combat = new();
    private readonly TriggerBus _triggers = new();
    private IMatchRng? _rng;
    private GameState _state = GameState.Empty();

    public MatchEngine(IMatchRuleProvider? ruleProvider = null)
    {
        _ruleProvider = ruleProvider;
        _ruleProvider?.RegisterTriggers(_triggers);
    }

    internal MatchEngine(GameState initialState, IMatchRng? rng = null, IMatchRuleProvider? ruleProvider = null)
        : this(ruleProvider)
    {
        _state = initialState;
        _rng = rng;
    }

    public GameState State => _state;

    public IReadOnlyList<MatchCommand> Commands => _commands.AsReadOnly();

    public IReadOnlyList<MatchEvent> Events => _events.AsReadOnly();

    public bool CanUndo => _commands.Count > 0;

    public bool CanRedo => _redoStack.Count > 0;

    /// <summary>
    /// Redo commands ordered from next-to-redo (top of stack) to oldest.
    /// </summary>
    public IReadOnlyList<MatchCommand> RedoCommands => _redoStack.ToArray();

    public void RestoreRedoStack(IEnumerable<MatchCommand> redoCommandsTopFirst)
    {
        ArgumentNullException.ThrowIfNull(redoCommandsTopFirst);
        _redoStack.Clear();
        foreach (var command in redoCommandsTopFirst.Reverse())
        {
            _redoStack.Push(command);
        }
    }

    public TriggerBus Triggers => _triggers;

    public CombatPipeline Combat => _combat;

    public MatchStepResult Apply(MatchCommand command) => ApplyInternal(command, clearRedo: true);

    private MatchStepResult ApplyInternal(MatchCommand command, bool clearRedo)
    {
        ArgumentNullException.ThrowIfNull(command);

        var nextCommandSeq = _commands.Count + 1;
        var emitted = new List<MatchEvent>();

        // Gate commands while a mid-resolution PendingChoice or mandatory defeat switch is active
        if (_state.PendingChoice is not null &&
            command is not (SubmitChoiceCommand or RevealHiddenCardCommand or RevealHiddenDieCommand or SupplyRngOutcomeCommand or ConcedeCommand))
        {
            return MatchStepResult.Failure(_state, "PENDING_CHOICE_ACTIVE", $"Resolve pending choice '{_state.PendingChoice.ChoiceId}' before submitting other actions.");
        }

        if (_state.PendingDefeatSwitchPlayer is not null &&
            command is not (SelectNextActiveAfterDefeatCommand or RevealHiddenCardCommand or RevealHiddenDieCommand or SupplyRngOutcomeCommand or ConcedeCommand))
        {
            return MatchStepResult.Failure(_state, "DEFEAT_SWITCH_REQUIRED", $"{_state.PendingDefeatSwitchPlayer} must select a replacement active character before continuing.");
        }

        var result = command switch
        {
            StartMatchCommand start => ApplyStartMatch(start, nextCommandSeq, emitted),
            ResolveMulliganCommand mulligan => ApplyResolveMulligan(mulligan, nextCommandSeq, emitted),
            SelectStartingCharacterCommand select => ApplySelectStartingCharacter(select, nextCommandSeq, emitted),
            SubmitDiceRollCommand roll => ApplySubmitDiceRoll(roll, nextCommandSeq, emitted),
            UseSkillCommand skill => ApplyUseSkill(skill, nextCommandSeq, emitted),
            PlayCardCommand play => ApplyPlayCard(play, nextCommandSeq, emitted),
            TuneCardCommand tune => ApplyTuneCard(tune, nextCommandSeq, emitted),
            SwitchCharacterCommand sw => ApplySwitchCharacter(sw, nextCommandSeq, emitted),
            DeclareEndRoundCommand end => ApplyDeclareEndRound(end, nextCommandSeq, emitted),
            SelectNextActiveAfterDefeatCommand nextActive => ApplySelectNextActiveAfterDefeat(nextActive, nextCommandSeq, emitted),
            SubmitChoiceCommand choice => ApplySubmitChoice(choice, nextCommandSeq, emitted),
            RevealHiddenCardCommand revealCard => ApplyRevealHiddenCard(revealCard, nextCommandSeq, emitted),
            RevealHiddenDieCommand revealDie => ApplyRevealHiddenDie(revealDie, nextCommandSeq, emitted),
            SupplyRngOutcomeCommand supplyRng => ApplySupplyRngOutcome(supplyRng, nextCommandSeq),
            UseTechniqueCommand tech => ApplyUseTechnique(tech, nextCommandSeq, emitted),
            ConcedeCommand concede => ApplyConcede(concede, nextCommandSeq, emitted),
            _ => MatchStepResult.Failure(_state, "UNKNOWN_COMMAND", $"Unsupported command type '{command.GetType().Name}'.")
        };

        if (!result.Succeeded)
        {
            return result;
        }

        _state = result.State with { LastAcceptedCommandSequence = nextCommandSeq };
        _commands.Add(command);
        _events.AddRange(result.EmittedEvents);
        if (clearRedo)
        {
            _redoStack.Clear();
        }

        return MatchStepResult.Success(_state, result.EmittedEvents);
    }

    public bool UndoLastCommand()
    {
        if (_commands.Count == 0)
        {
            return false;
        }

        var undone = _commands[^1];
        var remaining = _commands.Take(_commands.Count - 1).ToArray();
        var rebuilt = RebuildFromCommands(remaining, _ruleProvider);

        _commands.Clear();
        _commands.AddRange(rebuilt._commands);
        _events.Clear();
        _events.AddRange(rebuilt._events);
        _state = rebuilt._state;
        _rng = rebuilt._rng;
        _redoStack.Push(undone);
        return true;
    }

    public bool RedoLastCommand()
    {
        if (_redoStack.Count == 0)
        {
            return false;
        }

        var command = _redoStack.Pop();
        var result = ApplyInternal(command, clearRedo: false);
        if (!result.Succeeded)
        {
            _redoStack.Clear();
            return false;
        }

        return true;
    }

    public static MatchEngine RebuildFromCommands(
        IEnumerable<MatchCommand> commands,
        IMatchRuleProvider? ruleProvider = null
    )
    {
        ArgumentNullException.ThrowIfNull(commands);

        var engine = new MatchEngine(ruleProvider);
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

    /// <summary>
    /// Computes effective skill dice cost after active cost-reduction triggers (dry-run, no state mutation).
    /// </summary>
    public DiceCost? GetEffectiveSkillCost(PlayerId playerId, int skillIndex)
    {
        var player = _state.GetPlayer(playerId);
        if (player.ActiveCharacterIndex < 0 || player.ActiveCharacterIndex >= player.Characters.Count)
        {
            return null;
        }

        var activeChar = player.Characters[player.ActiveCharacterIndex];
        var spec = _ruleProvider?.GetSkill(activeChar.CardId, skillIndex);
        if (spec is null)
        {
            return null;
        }

        var baseCost = _ruleProvider?.GetSkillCostOverride(activeChar, skillIndex) ?? spec.Cost;
        var ctx = new TriggerContext
        {
            Hook = TriggerHook.OnBeforeDiceSpend,
            State = _state,
            EmittedEvents = [],
            CommandSeq = _commands.Count + 1,
            Player = playerId,
            CharacterSlotIndex = player.ActiveCharacterIndex,
            SpendKind = DiceSpendKind.Skill,
            SkillType = spec.SkillType,
            SkillIndex = skillIndex,
            OriginalDiceCost = baseCost.TotalDice,
            IsDryRun = true,
            RuleProvider = _ruleProvider
        };
        _triggers.Fire(ctx);
        return ApplyDiceReduction(baseCost, ctx.UnalignedReduction, ctx.DiceCostReduction);
    }

    /// <summary>
    /// Computes effective action card dice cost after card-attached CostReduction, Empowerment, and play-time triggers (dry-run).
    /// </summary>
    public DiceCost? GetEffectiveCardCost(PlayerId playerId, int handCardInstanceId, int? revealedCardId = null)
    {
        var player = _state.GetPlayer(playerId);
        var card = player.Hand.FirstOrDefault(c => c.InstanceId == handCardInstanceId);
        if (card is null)
        {
            return null;
        }

        var cardId = card.CardId.TryGetValue(out var knownId) ? knownId : revealedCardId;
        if (cardId is not > 0)
        {
            return null;
        }

        var spec = _ruleProvider?.GetActionCard(cardId.Value);
        if (spec is null)
        {
            return null;
        }

        var baseCost = card.HasEmpowerment ? DiceCost.Any(spec.Cost.TotalDice) : spec.Cost;
        var currentCost = ApplyDiceReduction(baseCost, 0, card.CostReduction);

        var ctx = new TriggerContext
        {
            Hook = TriggerHook.OnBeforeDiceSpend,
            State = _state,
            EmittedEvents = [],
            CommandSeq = _commands.Count + 1,
            Player = playerId,
            CharacterSlotIndex = player.ActiveCharacterIndex,
            SpendKind = DiceSpendKind.Card,
            CardType = spec.CardType,
            CardId = cardId.Value,
            CardInstanceId = card.InstanceId,
            OriginalDiceCost = currentCost.TotalDice,
            IsDryRun = true,
            RuleProvider = _ruleProvider
        };
        _triggers.Fire(ctx);
        return ApplyDiceReduction(currentCost, ctx.UnalignedReduction, ctx.DiceCostReduction);
    }

    /// <summary>
    /// Returns the effective dice cost of the active character's equipped Technique (dry-run).
    /// </summary>
    public DiceCost? GetEffectiveTechniqueCost(PlayerId playerId)
    {
        var player = _state.GetPlayer(playerId);
        if (player.ActiveCharacterIndex < 0 || player.ActiveCharacterIndex >= player.Characters.Count)
        {
            return null;
        }

        var activeChar = player.Characters[player.ActiveCharacterIndex];
        if (activeChar.TechniqueCardId is not > 0 || activeChar.TechniqueUsages <= 0)
        {
            return null;
        }

        return _ruleProvider?.GetTechniqueCost(activeChar.TechniqueCardId.Value) ?? DiceCost.Any(1);
    }

    /// <summary>
    /// Checks whether the active character currently meets non-dice prerequisites for its equipped Technique (dry-run).
    /// </summary>
    public bool CanUseTechnique(PlayerId playerId, out string? reason)
    {
        var player = _state.GetPlayer(playerId);
        if (player.ActiveCharacterIndex < 0 || player.ActiveCharacterIndex >= player.Characters.Count)
        {
            reason = "No active character.";
            return false;
        }

        var activeChar = player.Characters[player.ActiveCharacterIndex];
        if (activeChar.IsDefeated)
        {
            reason = "Active character is defeated.";
            return false;
        }

        if (RuleInvariants.IsCharacterFrozen(activeChar))
        {
            reason = "Character is Frozen.";
            return false;
        }

        if (activeChar.TechniqueCardId is not > 0 || activeChar.TechniqueUsages <= 0)
        {
            reason = "No usable Technique equipped.";
            return false;
        }

        if (_ruleProvider is not null && !_ruleProvider.CanUseTechnique(_state, playerId, player.ActiveCharacterIndex, activeChar.TechniqueCardId.Value, out _, out var msg))
        {
            reason = msg ?? "Technique condition not met.";
            return false;
        }

        reason = null;
        return true;
    }

    /// <summary>
    /// Computes effective character switch dice cost after active switch triggers (dry-run).
    /// </summary>
    public DiceCost GetEffectiveSwitchCost(PlayerId playerId, int targetSlotIndex)
    {
        var ctx = new TriggerContext
        {
            Hook = TriggerHook.OnBeforeSwitch,
            State = _state,
            EmittedEvents = [],
            CommandSeq = _commands.Count + 1,
            Player = playerId,
            TargetCharacterSlotIndex = targetSlotIndex,
            SpendKind = DiceSpendKind.Switch,
            OriginalDiceCost = 1,
            IsDryRun = true,
            RuleProvider = _ruleProvider
        };
        _triggers.Fire(ctx);
        return ApplyDiceReduction(DiceCost.Any(1), ctx.UnalignedReduction, ctx.DiceCostReduction);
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

        if (_ruleProvider is not null)
        {
            if (!_ruleProvider.ValidateDeck(cmd.P1Deck, out var r1Err, out var r1Msg))
            {
                return MatchStepResult.Failure(_state, r1Err ?? "INVALID_DECK", $"P1 deck invalid: {r1Msg}");
            }

            if (!_ruleProvider.ValidateDeck(cmd.P2Deck, out var r2Err, out var r2Msg))
            {
                return MatchStepResult.Failure(_state, r2Err ?? "INVALID_DECK", $"P2 deck invalid: {r2Msg}");
            }
        }

        var resolvedSeed = cmd.Mode == RngMode.Simulated ? (cmd.Seed ?? 0UL) : cmd.Seed;
        IMatchRng rng = cmd.Mode == RngMode.Simulated
            ? new SeededMatchRng(resolvedSeed!.Value)
            : new ExternalMatchRng();

        var firstPlayer = cmd.InitialFirstPlayer
            ?? (rng.ChooseIndex("initial_first_player", 2) == 1 ? PlayerId.P2 : PlayerId.P1);

        var nextInstanceId = 1;
        var p1State = CreateInitialPlayer(PlayerId.P1, cmd.P1Deck, cmd.Mode, rng, _ruleProvider, ref nextInstanceId);
        var p2State = CreateInitialPlayer(PlayerId.P2, cmd.P2Deck, cmd.Mode, rng, _ruleProvider, ref nextInstanceId);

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

        state = AppendEvent(state, emitted, seq => new MatchStartedEvent(
            seq, commandSeq, 0, GamePhase.Mulligan, null, state.GameVersion, state.RngMode, state.Seed,
            firstPlayer, cmd.P1Deck.RoleCardIds.ToArray(), cmd.P2Deck.RoleCardIds.ToArray(), cmd.TimestampUtc));

        state = AppendEvent(state, emitted, seq => new PhaseChangedEvent(
            seq, commandSeq, 0, GamePhase.Mulligan, null, GamePhase.Setup, cmd.TimestampUtc));

        state = DrawCards(state, PlayerId.P1, GameConstants.OpeningHandSize, commandSeq, cmd.TimestampUtc, emitted);
        state = DrawCards(state, PlayerId.P2, GameConstants.OpeningHandSize, commandSeq, cmd.TimestampUtc, emitted);

        if (_ruleProvider is not null)
        {
            var startCtx = new RuleExecutionContext
            {
                State = state,
                Player = firstPlayer,
                CommandSeq = commandSeq,
                TimestampUtc = cmd.TimestampUtc,
                EmittedEvents = emitted,
                Combat = _combat,
                Triggers = _triggers,
                Rng = _rng,
                RuleProvider = _ruleProvider
            };
            _ruleProvider.OnMatchStarted(startCtx);
            state = startCtx.State;
        }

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
            state = AppendEvent(state, emitted, seq => new CardDiscardedEvent(
                seq, commandSeq, state.Round, state.Phase, cmd.Player, card.InstanceId, card.CardId, "mulligan_return", cmd.TimestampUtc));
        }

        var returnedCardIds = new HashSet<int>();
        foreach (var card in returned)
        {
            if (card.CardId.TryGetValue(out var cid))
            {
                returnedCardIds.Add(cid);
            }
        }

        foreach (var card in returned)
        {
            if (_rng is not null && state.RngMode == RngMode.Simulated)
            {
                var insertAt = _rng.ChooseIndex("mulligan_insert", deck.Count + 1) ?? deck.Count;
                deck.Insert(insertAt, card);
            }
            else
            {
                deck.Add(card);
            }
        }

        state = state.WithPlayer(player with { Hand = hand, Deck = deck });

        if (replacedIds.Count > 0)
        {
            var skipCardIds = state.RngMode == RngMode.Simulated && cmd.ReplacementCardIds is null
                ? returnedCardIds
                : null;
            state = DrawCards(state, cmd.Player, replacedIds.Count, commandSeq, cmd.TimestampUtc, emitted, cmd.ReplacementCardIds, skipCardIds);
        }

        state = state.WithPlayer(state.GetPlayer(cmd.Player) with { HasCompletedMulligan = true });

        if (state.P1.HasCompletedMulligan && state.P2.HasCompletedMulligan)
        {
            var previousPhase = state.Phase;
            state = state with { Phase = GamePhase.SelectStartingCharacter };
            state = AppendEvent(state, emitted, seq => new PhaseChangedEvent(
                seq, commandSeq, state.Round, GamePhase.SelectStartingCharacter, null, previousPhase, cmd.TimestampUtc));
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

        state = AppendEvent(state, emitted, seq => new CharacterSelectedEvent(
            seq, commandSeq, state.Round, state.Phase, cmd.Player, cmd.CharacterSlotIndex, character.CardId, "starting_character", cmd.TimestampUtc));

        if (state.P1.HasSelectedStartingCharacter && state.P2.HasSelectedStartingCharacter)
        {
            var previousPhase = state.Phase;
            state = state with { Round = 1, Phase = GamePhase.RollPhase };
            state = AppendEvent(state, emitted, seq => new RoundStartedEvent(seq, commandSeq, 1, GamePhase.RollPhase, null, state.ActivePlayer, cmd.TimestampUtc));
            state = AppendEvent(state, emitted, seq => new PhaseChangedEvent(seq, commandSeq, 1, GamePhase.RollPhase, null, previousPhase, cmd.TimestampUtc));
            state = FireHook(state, TriggerHook.OnRoundStart, commandSeq, cmd.TimestampUtc, emitted, state.ActivePlayer);
        }

        return MatchStepResult.Success(state, emitted);
    }

    private MatchStepResult ApplySubmitDiceRoll(SubmitDiceRollCommand cmd, int commandSeq, List<MatchEvent> emitted)
    {
        if (_state.Phase != GamePhase.RollPhase)
        {
            return MatchStepResult.Failure(_state, "INVALID_PHASE", $"Dice rolling is only valid during '{GamePhase.RollPhase}', not '{_state.Phase}'.");
        }

        var state = _state;
        var player = state.GetPlayer(cmd.Player);

        if (!cmd.IsReroll)
        {
            if (player.HasRolledThisRound)
            {
                return MatchStepResult.Failure(state, "ALREADY_ROLLED", $"{cmd.Player} has already rolled dice for round {state.Round}.");
            }

            IReadOnlyList<DiceType> rolledTypes;
            if (cmd.Dice.Count > 0)
            {
                if (cmd.Dice.Count != GameConstants.RoundDiceCount)
                {
                    return MatchStepResult.Failure(state, "INVALID_DICE_COUNT", $"Initial roll must contain exactly {GameConstants.RoundDiceCount} dice.");
                }

                rolledTypes = cmd.Dice;
            }
            else if (_rng is not null)
            {
                rolledTypes = _rng.RollDice(cmd.Player, GameConstants.RoundDiceCount);
            }
            else
            {
                return MatchStepResult.Failure(state, "INVALID_DICE_COUNT", $"Initial roll must contain exactly {GameConstants.RoundDiceCount} dice.");
            }

            var nextId = state.NextInstanceId;
            var diceInstances = RuleInvariants.SortDice(
                player,
                rolledTypes.Select(t => new DieInstance(nextId++, t)).ToArray(),
                _ruleProvider);
            state = state with { NextInstanceId = nextId };
            state = state.WithPlayer(player with
            {
                Dice = diceInstances,
                HasRolledThisRound = true
            });

            if (state.RngMode == RngMode.Simulated)
            {
                state = FireHook(state, TriggerHook.OnAfterDiceRoll, commandSeq, cmd.TimestampUtc, emitted, cmd.Player);
                var afterRollPlayer = state.GetPlayer(cmd.Player);
                diceInstances = RuleInvariants.SortDice(afterRollPlayer, afterRollPlayer.Dice, _ruleProvider);
                state = state.WithPlayer(afterRollPlayer with { Dice = diceInstances });
            }

            state = AppendEvent(state, emitted, seq => new DiceRolledEvent(
                seq, commandSeq, state.Round, state.Phase, cmd.Player, diceInstances, cmd.TimestampUtc));
        }
        else
        {
            if (!player.HasRolledThisRound)
            {
                return MatchStepResult.Failure(state, "NOT_ROLLED_YET", $"{cmd.Player} must roll initial dice before rerolling.");
            }

            if (player.RerollsRemaining <= 0)
            {
                return MatchStepResult.Failure(state, "NO_REROLLS_REMAINING", $"{cmd.Player} has no rerolls remaining this round.");
            }

            var rerollIds = cmd.RerollDieIds ?? [];
            if (rerollIds.Distinct().Count() != rerollIds.Count)
            {
                return MatchStepResult.Failure(state, "DUPLICATE_DIE_ID", "RerollDieIds must not contain duplicates.");
            }

            var dice = player.Dice.ToList();
            var newDice = new List<DieInstance>(rerollIds.Count);

            if (rerollIds.Count > 0)
            {
                IReadOnlyList<DiceType> replacementTypes;
                if (cmd.Dice.Count > 0)
                {
                    if (cmd.Dice.Count != rerollIds.Count)
                    {
                        return MatchStepResult.Failure(state, "INVALID_DICE_COUNT", "Reroll replacement dice count must match RerollDieIds count.");
                    }

                    replacementTypes = cmd.Dice;
                }
                else if (_rng is not null)
                {
                    replacementTypes = _rng.RollDice(cmd.Player, rerollIds.Count);
                }
                else
                {
                    return MatchStepResult.Failure(state, "INVALID_DICE_COUNT", "Reroll replacement dice count must match RerollDieIds count.");
                }

                for (var i = 0; i < rerollIds.Count; i++)
                {
                    var idx = dice.FindIndex(d => d.DieId == rerollIds[i]);
                    if (idx < 0)
                    {
                        return MatchStepResult.Failure(state, "DIE_NOT_FOUND", $"Die {rerollIds[i]} was not found for {cmd.Player}.");
                    }

                    var updatedDie = dice[idx] with { Type = replacementTypes[i] };
                    dice[idx] = updatedDie;
                    newDice.Add(updatedDie);
                }
            }

            state = state.WithPlayer(player with
            {
                Dice = RuleInvariants.SortDice(player, dice, _ruleProvider),
                RerollsRemaining = player.RerollsRemaining - 1
            });

            state = AppendEvent(state, emitted, seq => new DiceRerolledEvent(
                seq, commandSeq, state.Round, state.Phase, cmd.Player, rerollIds.ToArray(), newDice, cmd.TimestampUtc));
        }

        // Transition to ActionPhase once both players completed initial roll + reroll (or skipped)
        if (state.P1.HasRolledThisRound && state.P1.RerollsRemaining == 0 &&
            state.P2.HasRolledThisRound && state.P2.RerollsRemaining == 0)
        {
            var prev = state.Phase;
            state = state with { Phase = GamePhase.ActionPhase };
            state = AppendEvent(state, emitted, seq => new PhaseChangedEvent(
                seq, commandSeq, state.Round, GamePhase.ActionPhase, null, prev, cmd.TimestampUtc));
            state = FireHook(state, TriggerHook.OnActionPhaseStart, commandSeq, cmd.TimestampUtc, emitted, state.ActivePlayer);
            state = RunTurnStartAndPreparedSkills(state, commandSeq, cmd.TimestampUtc, emitted);
        }

        return MatchStepResult.Success(state, emitted);
    }

    private MatchStepResult ApplyUseSkill(UseSkillCommand cmd, int commandSeq, List<MatchEvent> emitted)
    {
        if (!ValidateActionTurn(cmd.Player, out var errCode, out var errMsg))
        {
            return MatchStepResult.Failure(_state, errCode!, errMsg!);
        }

        var player = _state.GetPlayer(cmd.Player);
        var activeChar = player.Characters[player.ActiveCharacterIndex];
        if (activeChar.IsDefeated)
        {
            return MatchStepResult.Failure(_state, "CHARACTER_DEFEATED", "Active character is defeated.");
        }

        if (RuleInvariants.IsCharacterFrozen(activeChar))
        {
            return MatchStepResult.Failure(_state, "CHARACTER_FROZEN", "Frozen characters cannot use skills.");
        }

        var spec = _ruleProvider?.GetSkill(activeChar.CardId, cmd.SkillIndex);
        var cost = _ruleProvider?.GetSkillCostOverride(activeChar, cmd.SkillIndex)
            ?? spec?.Cost
            ?? DiceCost.Any(cmd.SpentDieIds.Count);
        var energyCost = spec?.EnergyCost ?? 0;

        if (energyCost > 0 && activeChar.Energy < energyCost)
        {
            return MatchStepResult.Failure(_state, "INSUFFICIENT_ENERGY", $"Skill requires {energyCost} energy, character has {activeChar.Energy}.");
        }

        // Mavuika Burst (1315, skill 2) requires 3 Fighting Spirit (SpecialEnergy)
        if (activeChar.CardId == 1315 && cmd.SkillIndex == 2 && (activeChar.FightingSpirit ?? 0) < 3)
        {
            return MatchStepResult.Failure(_state, "INSUFFICIENT_FIGHTING_SPIRIT", $"Hour of Burning Skies requires at least 3 Fighting Spirit, Mavuika has {activeChar.FightingSpirit ?? 0}.");
        }

        var state = _state;
        var skillType = spec?.SkillType ?? InferSkillType(cmd.SkillIndex);
        var diceCtx = new TriggerContext
        {
            Hook = TriggerHook.OnBeforeDiceSpend,
            State = state,
            EmittedEvents = emitted,
            CommandSeq = commandSeq,
            TimestampUtc = cmd.TimestampUtc,
            Player = cmd.Player,
            CharacterSlotIndex = player.ActiveCharacterIndex,
            SpendKind = DiceSpendKind.Skill,
            SkillType = skillType,
            SkillIndex = cmd.SkillIndex,
            OriginalDiceCost = cost.TotalDice,
            Combat = _combat,
            Triggers = _triggers,
            RuleProvider = _ruleProvider,
            Rng = _rng
        };
        _triggers.Fire(diceCtx);
        state = diceCtx.State;

        var adjustedCost = ApplyDiceReduction(cost, diceCtx.UnalignedReduction, diceCtx.DiceCostReduction);
        if (!DicePaymentValidator.TryValidatePayment(state.GetPlayer(cmd.Player), state.RngMode, cmd.SpentDieIds, adjustedCost, out var spentDice, out errCode, out errMsg))
        {
            return MatchStepResult.Failure(_state, errCode!, errMsg!);
        }

        state = SpendDice(state, cmd.Player, spentDice, $"skill:{cmd.SkillIndex}", commandSeq, cmd.TimestampUtc, emitted);

        var beforeSkillCtx = new TriggerContext
        {
            Hook = TriggerHook.OnBeforeSkill,
            State = state,
            EmittedEvents = emitted,
            CommandSeq = commandSeq,
            TimestampUtc = cmd.TimestampUtc,
            Player = cmd.Player,
            CharacterSlotIndex = player.ActiveCharacterIndex,
            SkillType = skillType,
            SkillIndex = cmd.SkillIndex,
            IsSkillAction = true,
            Combat = _combat,
            Triggers = _triggers,
            RuleProvider = _ruleProvider,
            Rng = _rng
        };
        _triggers.Fire(beforeSkillCtx);
        state = beforeSkillCtx.State;

        state = AppendEvent(state, emitted, seq => new SkillDeclaredEvent(
            seq, commandSeq, state.Round, state.Phase, cmd.Player, player.ActiveCharacterIndex, activeChar.CardId, cmd.SkillIndex, skillType, cmd.TimestampUtc));

        if (energyCost > 0)
        {
            state = _combat.ChangeEnergy(state, cmd.Player, player.ActiveCharacterIndex, -energyCost, "skill_cost", commandSeq, cmd.TimestampUtc, emitted);
        }
        else if (!beforeSkillCtx.SuppressEnergyGain && (spec is null || spec.EnergyGain > 0))
        {
            var gain = spec?.EnergyGain ?? 1;
            state = _combat.ChangeEnergy(state, cmd.Player, player.ActiveCharacterIndex, gain, "skill_gain", commandSeq, cmd.TimestampUtc, emitted);
        }

        if (spec?.Resolve is not null)
        {
            var execCtx = new RuleExecutionContext
            {
                State = state,
                Player = cmd.Player,
                CommandSeq = commandSeq,
                TimestampUtc = cmd.TimestampUtc,
                EmittedEvents = emitted,
                Combat = _combat,
                Triggers = _triggers,
                SourceCardId = activeChar.CardId,
                TargetCharacterSlotIndex = cmd.TargetCharacterSlotIndex,
                CurrentSkillType = skillType,
                Rng = _rng,
                RuleProvider = _ruleProvider
            };
            spec.Resolve(execCtx);
            state = execCtx.State;
        }

        var afterSkillCtx = new TriggerContext
        {
            Hook = TriggerHook.OnAfterSkill,
            State = state,
            EmittedEvents = emitted,
            CommandSeq = commandSeq,
            TimestampUtc = cmd.TimestampUtc,
            Player = cmd.Player,
            CharacterSlotIndex = player.ActiveCharacterIndex,
            SkillType = skillType,
            SkillIndex = cmd.SkillIndex,
            IsSkillAction = true,
            Combat = _combat,
            Triggers = _triggers,
            RuleProvider = _ruleProvider,
            Rng = _rng
        };
        _triggers.Fire(afterSkillCtx);
        state = afterSkillCtx.State;

        // Clear PlungingStatus after any character skill completes
        var afterPlungeOwner = state.GetPlayer(cmd.Player);
        if (afterPlungeOwner.PlungingStatus != PlungingStatus.None)
        {
            state = state.WithPlayer(afterPlungeOwner with { PlungingStatus = PlungingStatus.None });
        }

        if (state.Phase != GamePhase.Finished && state.PendingChoice is null)
        {
            if (state.PendingDefeatSwitchPlayer is not null)
            {
                state = state with { PendingTurnPassAfterDefeatSwitch = true };
            }
            else
            {
                state = PassTurnIfOpponentActive(state, cmd.Player);
                state = RunTurnStartAndPreparedSkills(state, commandSeq, cmd.TimestampUtc, emitted);
            }
        }

        return MatchStepResult.Success(state, emitted);
    }

    private MatchStepResult ApplyPlayCard(PlayCardCommand cmd, int commandSeq, List<MatchEvent> emitted)
    {
        if (!ValidateActionTurn(cmd.Player, out var errCode, out var errMsg))
        {
            return MatchStepResult.Failure(_state, errCode!, errMsg!);
        }

        var state = _state;
        var player = state.GetPlayer(cmd.Player);
        var handIdx = player.Hand.ToList().FindIndex(c => c.InstanceId == cmd.HandCardInstanceId);
        if (handIdx < 0)
        {
            return MatchStepResult.Failure(state, "INVALID_CARD_INSTANCE", $"Card instance {cmd.HandCardInstanceId} is not in {cmd.Player}'s hand.");
        }

        var handCard = player.Hand[handIdx];
        int cardId;
        if (handCard.CardId.TryGetValue(out var knownId))
        {
            if (cmd.RevealedCardId.HasValue && cmd.RevealedCardId.Value != knownId)
            {
                return MatchStepResult.Failure(state, "REVEAL_CONFLICT", $"Card instance {cmd.HandCardInstanceId} is already known as {knownId}.");
            }

            cardId = knownId;
        }
        else if (cmd.RevealedCardId is > 0)
        {
            cardId = cmd.RevealedCardId.Value;
            var handList = player.Hand.ToList();
            handList[handIdx] = handCard with { CardId = MaybeKnown<int>.Known(cardId) };
            state = state.WithPlayer(player with { Hand = handList });
            state = AppendEvent(state, emitted, seq => new CardRevealedEvent(
                seq, commandSeq, state.Round, state.Phase, cmd.Player, handCard.InstanceId, cardId, cmd.TimestampUtc));
        }
        else
        {
            return MatchStepResult.Failure(state, "CARD_ID_REQUIRED", "Playing an unknown hand card requires RevealedCardId.");
        }

        var spec = _ruleProvider?.GetActionCard(cardId);
        if (spec is not null)
        {
            if (spec.CardType == ActionCardType.ArcaneLegend && !RuleInvariants.CanPlayArcaneLegend(state.GetPlayer(cmd.Player)))
            {
                return MatchStepResult.Failure(_state, "ARCANE_LEGEND_ALREADY_USED", $"{cmd.Player} has already played an Arcane Legend card this match.");
            }

            if (spec.CardType == ActionCardType.Food && !spec.IsTeamFood)
            {
                var targetSlot = cmd.TargetRefs is { Count: > 0 } ? cmd.TargetRefs[0] : state.GetPlayer(cmd.Player).ActiveCharacterIndex;
                var targetPlayerState = state.GetPlayer(cmd.Player);
                if (targetSlot < 0 || targetSlot >= targetPlayerState.Characters.Count)
                {
                    return MatchStepResult.Failure(_state, "INVALID_CHARACTER_SLOT", $"Invalid food target slot {targetSlot}.");
                }

                if (!RuleInvariants.CanPlayFood(targetPlayerState.Characters[targetSlot]))
                {
                    return MatchStepResult.Failure(_state, "CHARACTER_FULL", "Target character is already full this round or defeated.");
                }
            }
            else if (spec.CardType == ActionCardType.Food && spec.IsTeamFood)
            {
                if (!state.GetPlayer(cmd.Player).Characters.Any(RuleInvariants.CanPlayFood))
                {
                    return MatchStepResult.Failure(_state, "CHARACTER_FULL", "All ally characters are already full this round or defeated.");
                }
            }

            if (_ruleProvider is not null && !_ruleProvider.CanPlayActionCard(state, cmd.Player, cardId, cmd.TargetRefs, out var filterErr, out var filterMsg))
            {
                return MatchStepResult.Failure(_state, filterErr ?? "CARD_CONDITION_NOT_MET", filterMsg ?? "Action card play condition is not met.");
            }
        }

        var baseCost = spec?.Cost ?? DiceCost.Any(cmd.SpentDieIds.Count);
        if (handCard.HasEmpowerment)
        {
            baseCost = DiceCost.Any(baseCost.TotalDice);
        }

        var currentCost = ApplyDiceReduction(baseCost, 0, handCard.CostReduction);
        var diceCtx = new TriggerContext
        {
            Hook = TriggerHook.OnBeforeDiceSpend,
            State = state,
            EmittedEvents = emitted,
            CommandSeq = commandSeq,
            TimestampUtc = cmd.TimestampUtc,
            Player = cmd.Player,
            CharacterSlotIndex = state.GetPlayer(cmd.Player).ActiveCharacterIndex,
            SpendKind = DiceSpendKind.Card,
            CardType = spec?.CardType,
            CardId = cardId,
            CardInstanceId = handCard.InstanceId,
            OriginalDiceCost = currentCost.TotalDice,
            Combat = _combat,
            Triggers = _triggers,
            RuleProvider = _ruleProvider,
            Rng = _rng
        };
        _triggers.Fire(diceCtx);
        state = diceCtx.State;

        var adjustedCost = ApplyDiceReduction(currentCost, diceCtx.UnalignedReduction, diceCtx.DiceCostReduction);
        if (!DicePaymentValidator.TryValidatePayment(state.GetPlayer(cmd.Player), state.RngMode, cmd.SpentDieIds, adjustedCost, out var spentDice, out errCode, out errMsg))
        {
            return MatchStepResult.Failure(_state, errCode!, errMsg!);
        }

        state = SpendDice(state, cmd.Player, spentDice, $"card:{cardId}", commandSeq, cmd.TimestampUtc, emitted);

        // Remove card from hand (move to discard when DiscardOnPlay)
        player = state.GetPlayer(cmd.Player);
        var hand = player.Hand.ToList();
        var discard = player.DiscardPile.ToList();
        var played = hand.First(c => c.InstanceId == cmd.HandCardInstanceId);
        hand.RemoveAll(c => c.InstanceId == cmd.HandCardInstanceId);
        if (spec?.DiscardOnPlay ?? true)
        {
            discard.Add(played);
        }

        var usedArcane = player.UsedArcaneLegend || spec?.CardType == ActionCardType.ArcaneLegend;
        state = state.WithPlayer(player with
        {
            Hand = hand,
            DiscardPile = discard,
            UsedArcaneLegend = usedArcane,
            CardsPlayedThisRound = player.CardsPlayedThisRound + 1
        });

        var beforePlayCtx = new TriggerContext
        {
            Hook = TriggerHook.OnBeforeCardPlay,
            State = state,
            EmittedEvents = emitted,
            CommandSeq = commandSeq,
            TimestampUtc = cmd.TimestampUtc,
            Player = cmd.Player,
            CardType = spec?.CardType,
            CardId = cardId,
            CardInstanceId = played.InstanceId,
            OriginalDiceCost = currentCost.TotalDice,
            Combat = _combat,
            Triggers = _triggers,
            RuleProvider = _ruleProvider,
            Rng = _rng
        };
        _triggers.Fire(beforePlayCtx);
        state = beforePlayCtx.State;

        state = AppendEvent(state, emitted, seq => new CardPlayedEvent(
            seq, commandSeq, state.Round, state.Phase, cmd.Player, played.InstanceId, cardId, cmd.TargetRefs, cmd.TimestampUtc));

        var passTurn = !(spec?.IsFastAction ?? true);
        if (spec?.Resolve is not null)
        {
            var execCtx = new RuleExecutionContext
            {
                State = state,
                Player = cmd.Player,
                CommandSeq = commandSeq,
                TimestampUtc = cmd.TimestampUtc,
                EmittedEvents = emitted,
                Combat = _combat,
                Triggers = _triggers,
                SourceCardId = cardId,
                TargetRefs = cmd.TargetRefs ?? [],
                PlayedCardInstanceId = played.InstanceId,
                Rng = _rng,
                RuleProvider = _ruleProvider
            };
            spec.Resolve(execCtx);
            state = execCtx.State;
            if (execCtx.ForceFastAction)
            {
                passTurn = false;
            }
            else if (execCtx.OverridePassTurn)
            {
                passTurn = true;
            }
        }

        // Apply Satiated (Fullness) after food effect resolves so team food handlers (e.g. Fish and Chips)
        // can accurately exclude characters that were already Satiated before this card was played.
        if (spec?.CardType == ActionCardType.Food)
        {
            if (spec.IsTeamFood)
            {
                var pState = state.GetPlayer(cmd.Player);
                for (var s = 0; s < pState.Characters.Count; s++)
                {
                    if (RuleInvariants.CanPlayFood(pState.Characters[s]))
                    {
                        state = RuleInvariants.MarkCharacterFull(state, cmd.Player, s);
                    }
                }
            }
            else
            {
                var foodSlot = cmd.TargetRefs is { Count: > 0 } ? cmd.TargetRefs[0] : state.GetPlayer(cmd.Player).ActiveCharacterIndex;
                state = RuleInvariants.MarkCharacterFull(state, cmd.Player, foodSlot);
            }
        }

        var afterPlayCtx = new TriggerContext
        {
            Hook = TriggerHook.OnAfterCardPlay,
            State = state,
            EmittedEvents = emitted,
            CommandSeq = commandSeq,
            TimestampUtc = cmd.TimestampUtc,
            Player = cmd.Player,
            CardType = spec?.CardType,
            CardId = cardId,
            CardInstanceId = played.InstanceId,
            OriginalDiceCost = currentCost.TotalDice,
            EffectiveDiceCost = adjustedCost.TotalDice,
            Combat = _combat,
            Triggers = _triggers,
            RuleProvider = _ruleProvider,
            Rng = _rng
        };
        _triggers.Fire(afterPlayCtx);
        state = afterPlayCtx.State;

        if (passTurn && state.Phase != GamePhase.Finished && state.PendingChoice is null)
        {
            if (state.PendingDefeatSwitchPlayer is not null)
            {
                state = state with { PendingTurnPassAfterDefeatSwitch = true };
            }
            else
            {
                state = PassTurnIfOpponentActive(state, cmd.Player);
                state = RunTurnStartAndPreparedSkills(state, commandSeq, cmd.TimestampUtc, emitted);
            }
        }
        else if (state.Phase == GamePhase.ActionPhase)
        {
            // Fast action keeps turn: refresh canCharged for the player's next choice (matches piovium action loop)
            state = RefreshCanCharged(state, cmd.Player);
        }

        return MatchStepResult.Success(state, emitted);
    }

    private MatchStepResult ApplyTuneCard(TuneCardCommand cmd, int commandSeq, List<MatchEvent> emitted)
    {
        if (!ValidateActionTurn(cmd.Player, out var errCode, out var errMsg))
        {
            return MatchStepResult.Failure(_state, errCode!, errMsg!);
        }

        var state = _state;
        var player = state.GetPlayer(cmd.Player);
        var hand = player.Hand.ToList();
        var handIdx = hand.FindIndex(c => c.InstanceId == cmd.HandCardInstanceId);
        if (handIdx < 0)
        {
            return MatchStepResult.Failure(state, "INVALID_CARD_INSTANCE", $"Card instance {cmd.HandCardInstanceId} is not in {cmd.Player}'s hand.");
        }

        var dice = player.Dice.ToList();
        var dieIdx = dice.FindIndex(d => d.DieId == cmd.ConvertedDieId);
        if (dieIdx < 0)
        {
            return MatchStepResult.Failure(state, "DIE_NOT_FOUND", $"Die {cmd.ConvertedDieId} was not found for {cmd.Player}.");
        }

        var card = hand[handIdx];
        int cardId;
        if (card.CardId.TryGetValue(out var knownId))
        {
            cardId = knownId;
        }
        else if (cmd.RevealedCardId is > 0)
        {
            cardId = cmd.RevealedCardId.Value;
            card = card with { CardId = MaybeKnown<int>.Known(cardId) };
            state = AppendEvent(state, emitted, seq => new CardRevealedEvent(
                seq, commandSeq, state.Round, state.Phase, cmd.Player, card.InstanceId, cardId, cmd.TimestampUtc));
        }
        else
        {
            cardId = 0;
        }

        var activeChar = player.Characters[player.ActiveCharacterIndex];
        var targetElement = _ruleProvider?.GetCharacterElement(activeChar.CardId);
        var toType = card.HasEmpowerment
            ? DiceType.Omni
            : (targetElement.HasValue ? DicePaymentValidator.ToDiceType(targetElement.Value) : DiceType.Omni);
        var fromType = dice[dieIdx].Type;
        if (fromType == DiceType.Omni)
        {
            return MatchStepResult.Failure(state, "INVALID_TUNE_DIE", "Omni dice cannot be used for Elemental Tuning.");
        }

        if (fromType != DiceType.Unknown && fromType == toType)
        {
            return MatchStepResult.Failure(state, "INVALID_TUNE_DIE", $"Die is already {toType} and cannot be tuned to {toType}.");
        }

        hand.RemoveAt(handIdx);
        var discard = player.DiscardPile.ToList();
        discard.Add(card);
        dice[dieIdx] = dice[dieIdx] with { Type = toType };

        state = state.WithPlayer(player with
        {
            Hand = hand,
            DiscardPile = discard,
            Dice = RuleInvariants.SortDice(player, dice, _ruleProvider)
        });
        state = AppendEvent(state, emitted, seq => new CardDiscardedEvent(
            seq, commandSeq, state.Round, state.Phase, cmd.Player, card.InstanceId, card.CardId, "tune", cmd.TimestampUtc));
        state = AppendEvent(state, emitted, seq => new CardTunedEvent(
            seq, commandSeq, state.Round, state.Phase, cmd.Player, card.InstanceId, cardId, cmd.ConvertedDieId, fromType, toType, cmd.TimestampUtc));

        // Tuning is always a Fast Action: turn does not pass, refresh canCharged for the next choice.
        state = RefreshCanCharged(state, cmd.Player);
        return MatchStepResult.Success(state, emitted);
    }

    private MatchStepResult ApplySwitchCharacter(SwitchCharacterCommand cmd, int commandSeq, List<MatchEvent> emitted)
    {
        if (!ValidateActionTurn(cmd.Player, out var errCode, out var errMsg))
        {
            return MatchStepResult.Failure(_state, errCode!, errMsg!);
        }

        var state = _state;
        var player = state.GetPlayer(cmd.Player);
        if (cmd.TargetCharacterSlotIndex < 0 || cmd.TargetCharacterSlotIndex >= player.Characters.Count)
        {
            return MatchStepResult.Failure(state, "INVALID_CHARACTER_SLOT", $"Character slot {cmd.TargetCharacterSlotIndex} is out of range.");
        }

        if (cmd.TargetCharacterSlotIndex == player.ActiveCharacterIndex)
        {
            return MatchStepResult.Failure(state, "ALREADY_ACTIVE", "Target character is already active.");
        }

        var targetChar = player.Characters[cmd.TargetCharacterSlotIndex];
        if (targetChar.IsDefeated)
        {
            return MatchStepResult.Failure(state, "CHARACTER_DEFEATED", "Cannot switch to a defeated character.");
        }

        var switchCtx = new TriggerContext
        {
            Hook = TriggerHook.OnBeforeSwitch,
            State = state,
            EmittedEvents = emitted,
            CommandSeq = commandSeq,
            TimestampUtc = cmd.TimestampUtc,
            Player = cmd.Player,
            TargetCharacterSlotIndex = cmd.TargetCharacterSlotIndex
        };
        _triggers.Fire(switchCtx);
        state = switchCtx.State;

        var cost = ApplyDiceReduction(DiceCost.Any(1), switchCtx.UnalignedReduction, switchCtx.DiceCostReduction);
        if (!DicePaymentValidator.TryValidatePayment(state.GetPlayer(cmd.Player), state.RngMode, cmd.SpentDieIds, cost, out var spentDice, out errCode, out errMsg))
        {
            return MatchStepResult.Failure(_state, errCode!, errMsg!);
        }

        if (spentDice.Count > 0)
        {
            state = SpendDice(state, cmd.Player, spentDice, "switch", commandSeq, cmd.TimestampUtc, emitted);
        }

        player = state.GetPlayer(cmd.Player);
        var fromSlot = player.ActiveCharacterIndex;
        // Switching away cancels any prepared skill on the outgoing character and sets PlungingStatus = Ready in ActionPhase.
        var switchChars = player.Characters.ToList();
        if (fromSlot >= 0 && fromSlot < switchChars.Count && switchChars[fromSlot].PreparedSkill is not null)
        {
            switchChars[fromSlot] = switchChars[fromSlot] with { PreparedSkill = null };
        }
        state = state.WithPlayer(player with
        {
            ActiveCharacterIndex = cmd.TargetCharacterSlotIndex,
            Characters = switchChars,
            PlungingStatus = state.Phase == GamePhase.ActionPhase ? PlungingStatus.Ready : player.PlungingStatus
        });

        // Track opponent switch count for Overloaded: Pursuing Fire / Thunderstrike
        var opp = state.GetPlayer(cmd.Player.Opponent());
        state = state.WithPlayer(opp with { OpponentSwitchesTotal = opp.OpponentSwitchesTotal + 1 });

        state = AppendEvent(state, emitted, seq => new CharacterSwitchedEvent(
            seq, commandSeq, state.Round, state.Phase, cmd.Player, fromSlot, cmd.TargetCharacterSlotIndex, targetChar.CardId, switchCtx.IsFastAction, cmd.TimestampUtc));

        var afterSwitchCtx = new TriggerContext
        {
            Hook = TriggerHook.OnAfterSwitch,
            State = state,
            EmittedEvents = emitted,
            CommandSeq = commandSeq,
            TimestampUtc = cmd.TimestampUtc,
            Player = cmd.Player,
            TargetCharacterSlotIndex = cmd.TargetCharacterSlotIndex,
            Combat = _combat,
            Triggers = _triggers,
            RuleProvider = _ruleProvider,
            Rng = _rng
        };
        _triggers.Fire(afterSwitchCtx);
        state = afterSwitchCtx.State;

        if (!switchCtx.IsFastAction && state.Phase != GamePhase.Finished)
        {
            if (state.PendingDefeatSwitchPlayer is not null)
            {
                state = state with { PendingTurnPassAfterDefeatSwitch = true };
            }
            else
            {
                state = PassTurnIfOpponentActive(state, cmd.Player);
                state = RunTurnStartAndPreparedSkills(state, commandSeq, cmd.TimestampUtc, emitted);
            }
        }
        else if (state.Phase == GamePhase.ActionPhase)
        {
            state = RefreshCanCharged(state, cmd.Player);
        }

        return MatchStepResult.Success(state, emitted);
    }

    private MatchStepResult ApplySelectNextActiveAfterDefeat(SelectNextActiveAfterDefeatCommand cmd, int commandSeq, List<MatchEvent> emitted)
    {
        if (_state.PendingDefeatSwitchPlayer != cmd.Player)
        {
            return MatchStepResult.Failure(_state, "NO_DEFEAT_SWITCH_PENDING", $"{cmd.Player} does not have a pending post-defeat character switch.");
        }

        var player = _state.GetPlayer(cmd.Player);
        if (cmd.CharacterSlotIndex < 0 || cmd.CharacterSlotIndex >= player.Characters.Count)
        {
            return MatchStepResult.Failure(_state, "INVALID_CHARACTER_SLOT", $"Character slot {cmd.CharacterSlotIndex} is out of range.");
        }

        var target = player.Characters[cmd.CharacterSlotIndex];
        if (target.IsDefeated)
        {
            return MatchStepResult.Failure(_state, "CHARACTER_DEFEATED", "Replacement character must be alive.");
        }

        var state = _state with { PendingDefeatSwitchPlayer = null };
        state = state.WithPlayer(player with { ActiveCharacterIndex = cmd.CharacterSlotIndex });

        state = AppendEvent(state, emitted, seq => new CharacterSelectedEvent(
            seq, commandSeq, state.Round, state.Phase, cmd.Player, cmd.CharacterSlotIndex, target.CardId, "after_defeat", cmd.TimestampUtc));

        if (state.PendingEndPhaseResume is not null)
        {
            state = ContinueEndPhase(state, commandSeq, cmd.TimestampUtc, emitted);
        }
        else if (state.PendingTurnPassAfterDefeatSwitch && state.Phase == GamePhase.ActionPhase)
        {
            state = state with { PendingTurnPassAfterDefeatSwitch = false };
            state = PassTurnIfOpponentActive(state, state.ActivePlayer);
            state = RunTurnStartAndPreparedSkills(state, commandSeq, cmd.TimestampUtc, emitted);
        }

        return MatchStepResult.Success(state, emitted);
    }

    private MatchStepResult ApplySubmitChoice(SubmitChoiceCommand cmd, int commandSeq, List<MatchEvent> emitted)
    {
        var pending = _state.PendingChoice;
        if (pending is null)
        {
            return MatchStepResult.Failure(_state, "NO_PENDING_CHOICE", "There is no active pending choice.");
        }

        if (pending.Player != cmd.Player)
        {
            return MatchStepResult.Failure(_state, "NOT_CHOICE_OWNER", $"Pending choice belongs to {pending.Player}, not {cmd.Player}.");
        }

        if (!string.Equals(pending.ChoiceId, cmd.ChoiceId, StringComparison.Ordinal))
        {
            return MatchStepResult.Failure(_state, "INVALID_CHOICE_ID", $"Expected choiceId '{pending.ChoiceId}', received '{cmd.ChoiceId}'.");
        }

        var selected = cmd.SelectedOptionIds ?? [];
        if (selected.Count < pending.MinSelections || selected.Count > pending.MaxSelections)
        {
            return MatchStepResult.Failure(_state, "INVALID_CHOICE_COUNT", $"Expected between {pending.MinSelections} and {pending.MaxSelections} selections.");
        }

        if (pending.OptionIds.Count > 0 && selected.Any(id => !pending.OptionIds.Contains(id)))
        {
            return MatchStepResult.Failure(_state, "INVALID_CHOICE_OPTION", "One or more selected option IDs are not valid options.");
        }

        var state = _state with { PendingChoice = null };
        state = AppendEvent(state, emitted, seq => new ChoiceSubmittedEvent(
            seq, commandSeq, state.Round, state.Phase, cmd.Player, pending.ChoiceId, selected.ToArray(), cmd.TimestampUtc));

        if (_ruleProvider is not null)
        {
            var execCtx = new RuleExecutionContext
            {
                State = state,
                Player = cmd.Player,
                CommandSeq = commandSeq,
                TimestampUtc = cmd.TimestampUtc,
                EmittedEvents = emitted,
                Combat = _combat,
                Triggers = _triggers,
                Rng = _rng,
                RuleProvider = _ruleProvider
            };
            _ruleProvider.ResolveChoice(execCtx, pending, selected);
            state = execCtx.State;
        }

        return MatchStepResult.Success(state, emitted);
    }

    private MatchStepResult ApplyDeclareEndRound(DeclareEndRoundCommand cmd, int commandSeq, List<MatchEvent> emitted)
    {
        if (!ValidateActionTurn(cmd.Player, out var errCode, out var errMsg))
        {
            return MatchStepResult.Failure(_state, errCode!, errMsg!);
        }

        var state = _state;
        state = FireHook(state, TriggerHook.OnBeforeDeclareEndRound, commandSeq, cmd.TimestampUtc, emitted, cmd.Player);
        var player = state.GetPlayer(cmd.Player);
        var becameFirst = state.FirstPlayerNextRound is null;
        if (becameFirst)
        {
            state = state with { FirstPlayerNextRound = cmd.Player };
        }

        state = state.WithPlayer(player with { HasDeclaredRoundEnd = true });
        state = AppendEvent(state, emitted, seq => new RoundEndDeclaredEvent(
            seq, commandSeq, state.Round, state.Phase, cmd.Player, becameFirst, cmd.TimestampUtc));

        if (!state.GetPlayer(cmd.Player.Opponent()).HasDeclaredRoundEnd)
        {
            state = state with { ActivePlayer = cmd.Player.Opponent() };
            state = RunTurnStartAndPreparedSkills(state, commandSeq, cmd.TimestampUtc, emitted);
            return MatchStepResult.Success(state, emitted);
        }

        // Both players ended the round -> clear declaredEnd before End Phase (matches piovium: e.g. "I'd Rather Lose Money Myself..." creates Omni)
        var prevPhase = state.Phase;
        var firstOrder = state.FirstPlayerNextRound ?? PlayerId.P1;
        state = state with { Phase = GamePhase.EndPhase };
        state = state.WithPlayer(state.P1 with { HasDeclaredRoundEnd = false });
        state = state.WithPlayer(state.P2 with { HasDeclaredRoundEnd = false });
        state = AppendEvent(state, emitted, seq => new PhaseChangedEvent(
            seq, commandSeq, state.Round, GamePhase.EndPhase, null, prevPhase, cmd.TimestampUtc));

        state = FireHook(state, TriggerHook.OnEndPhase, commandSeq, cmd.TimestampUtc, emitted, firstOrder);
        if (state.Phase == GamePhase.Finished)
        {
            return MatchStepResult.Success(state, emitted);
        }

        state = state with { PendingEndPhaseResume = new EndPhaseResumeState(firstOrder, Stage: 0, OwnerIndex: 0, RemainingIds: null) };
        if (state.PendingDefeatSwitchPlayer is not null)
        {
            return MatchStepResult.Success(state, emitted);
        }

        state = ContinueEndPhase(state, commandSeq, cmd.TimestampUtc, emitted);
        return MatchStepResult.Success(state, emitted);
    }

    private GameState ContinueEndPhase(
        GameState state,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted
    )
    {
        var resume = state.PendingEndPhaseResume;
        if (resume is null || state.Phase == GamePhase.Finished)
        {
            return state with { PendingEndPhaseResume = null };
        }

        var firstOrder = resume.FirstOrder;
        var stage = resume.Stage;
        var ownerIdx = resume.OwnerIndex;
        var remainingIds = resume.RemainingIds;

        // Stage 0: Summons (firstOrder then opponent)
        while (stage == 0 && ownerIdx < 2)
        {
            var owner = ownerIdx == 0 ? firstOrder : firstOrder.Opponent();
            var ids = remainingIds ?? state.GetPlayer(owner).Summons.Select(s => s.InstanceId).ToArray();
            for (var i = 0; i < ids.Count; i++)
            {
                if (state.Phase == GamePhase.Finished)
                {
                    return state with { PendingEndPhaseResume = null };
                }

                state = ExecuteSingleSummonEndPhase(state, owner, ids[i], commandSeq, timestampUtc, emitted);
                if (state.Phase == GamePhase.Finished)
                {
                    return state with { PendingEndPhaseResume = null };
                }

                if (state.PendingDefeatSwitchPlayer is not null)
                {
                    var rest = ids.Skip(i + 1).ToArray();
                    return rest.Length > 0
                        ? state with { PendingEndPhaseResume = new EndPhaseResumeState(firstOrder, 0, ownerIdx, rest) }
                        : state with { PendingEndPhaseResume = new EndPhaseResumeState(firstOrder, ownerIdx == 0 ? 0 : 1, ownerIdx == 0 ? 1 : 0, null) };
                }
            }

            ownerIdx++;
            remainingIds = null;
        }

        if (stage == 0)
        {
            stage = 1;
            ownerIdx = 0;
            remainingIds = null;
        }

        // Stage 1: Electric Shock cards in hand (firstOrder then opponent)
        while (stage == 1 && ownerIdx < 2)
        {
            var owner = ownerIdx == 0 ? firstOrder : firstOrder.Opponent();
            var ids = remainingIds ?? state.GetPlayer(owner).Hand.Where(c => c.ElectricShockStacks > 0).Select(c => c.InstanceId).ToArray();
            for (var i = 0; i < ids.Count; i++)
            {
                if (state.Phase == GamePhase.Finished)
                {
                    return state with { PendingEndPhaseResume = null };
                }

                var card = state.GetPlayer(owner).Hand.FirstOrDefault(c => c.InstanceId == ids[i]);
                if (card is null || card.ElectricShockStacks <= 0) continue;
                var targetSlot = RuleInvariants.FindHighestHpAliveSlot(state.GetPlayer(owner));
                if (targetSlot < 0) break;

                state = _combat.DealDamage(
                    state,
                    new DamageRequest(owner.Opponent(), owner, targetSlot, ElementType.Physical, card.ElectricShockStacks, IsPiercing: true, AllowBonusModifiers: false),
                    _triggers,
                    commandSeq,
                    timestampUtc,
                    emitted
                );

                if (state.Phase == GamePhase.Finished)
                {
                    return state with { PendingEndPhaseResume = null };
                }

                if (state.PendingDefeatSwitchPlayer is not null)
                {
                    var rest = ids.Skip(i + 1).ToArray();
                    return rest.Length > 0
                        ? state with { PendingEndPhaseResume = new EndPhaseResumeState(firstOrder, 1, ownerIdx, rest) }
                        : state with { PendingEndPhaseResume = new EndPhaseResumeState(firstOrder, ownerIdx == 0 ? 1 : 2, ownerIdx == 0 ? 1 : 0, null) };
                }
            }

            ownerIdx++;
            remainingIds = null;
        }

        // Stage 2: Draw 2, tick durations, reset fullness & plunging status, enforce MaxRounds, start next round
        state = state with { PendingEndPhaseResume = null };
        state = DrawCards(state, firstOrder, GameConstants.EndRoundDrawCount, commandSeq, timestampUtc, emitted);
        state = DrawCards(state, firstOrder.Opponent(), GameConstants.EndRoundDrawCount, commandSeq, timestampUtc, emitted);

        state = TickEndPhaseStatuses(state, PlayerId.P1, commandSeq, timestampUtc, emitted);
        state = TickEndPhaseStatuses(state, PlayerId.P2, commandSeq, timestampUtc, emitted);
        state = RuleInvariants.ResetAllFullness(state);

        if (state.Round >= GameConstants.MaxRounds)
        {
            var endPrev = state.Phase;
            state = state with
            {
                Phase = GamePhase.Finished,
                Winner = null,
                EndReason = "max_rounds"
            };
            state = AppendEvent(state, emitted, seq => new PhaseChangedEvent(seq, commandSeq, state.Round, GamePhase.Finished, null, endPrev, timestampUtc));
            state = AppendEvent(state, emitted, seq => new MatchEndedEvent(seq, commandSeq, state.Round, GamePhase.Finished, null, null, "max_rounds", timestampUtc));
            return state;
        }

        var nextRound = state.Round + 1;
        state = state with
        {
            Round = nextRound,
            Phase = GamePhase.RollPhase,
            ActivePlayer = firstOrder,
            FirstPlayerNextRound = null
        };

        state = state.WithPlayer(state.P1 with
        {
            HasDeclaredRoundEnd = false,
            HasRolledThisRound = false,
            RerollsRemaining = GameConstants.DefaultRerollsPerRollPhase,
            Dice = [],
            UsedThisRoundKeys = [],
            CardsPlayedThisRound = 0,
            PlungingStatus = PlungingStatus.None
        });
        state = state.WithPlayer(state.P2 with
        {
            HasDeclaredRoundEnd = false,
            HasRolledThisRound = false,
            RerollsRemaining = GameConstants.DefaultRerollsPerRollPhase,
            Dice = [],
            UsedThisRoundKeys = [],
            CardsPlayedThisRound = 0,
            PlungingStatus = PlungingStatus.None
        });

        state = AppendEvent(state, emitted, seq => new RoundStartedEvent(seq, commandSeq, nextRound, GamePhase.RollPhase, null, firstOrder, timestampUtc));
        state = AppendEvent(state, emitted, seq => new PhaseChangedEvent(seq, commandSeq, nextRound, GamePhase.RollPhase, null, GamePhase.EndPhase, timestampUtc));
        state = FireHook(state, TriggerHook.OnRoundStart, commandSeq, timestampUtc, emitted, firstOrder);

        return state;
    }

    private GameState ExecuteSingleSummonEndPhase(
        GameState state,
        PlayerId owner,
        int summonInstanceId,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted
    )
    {
        var summon = state.GetPlayer(owner).Summons.FirstOrDefault(s => s.InstanceId == summonInstanceId);
        if (summon is null)
        {
            return state;
        }

        if (string.Equals(summon.SummonKey, CoreStatusKeys.BurningFlame, StringComparison.Ordinal))
        {
            var opponent = owner.Opponent();
            var oppActive = state.GetPlayer(opponent).ActiveCharacterIndex;
            state = _combat.DealDamage(
                state,
                new DamageRequest(owner, opponent, oppActive, ElementType.Pyro, 1, IsPiercing: false, SourceCardId: summon.SourceCardId, IsSummonDamage: true),
                _triggers,
                commandSeq,
                timestampUtc,
                emitted,
                ruleProvider: _ruleProvider
            );
        }
        else if (_ruleProvider is not null)
        {
            var execCtx = new RuleExecutionContext
            {
                State = state,
                Player = owner,
                CommandSeq = commandSeq,
                TimestampUtc = timestampUtc,
                EmittedEvents = emitted,
                Combat = _combat,
                Triggers = _triggers,
                SourceCardId = summon.SourceCardId,
                Rng = _rng,
                RuleProvider = _ruleProvider
            };
            _ruleProvider.ExecuteSummonEndPhase(execCtx, owner, summon);
            state = execCtx.State;
        }

        // Decrement Usage counter and remove when depleted
        var player = state.GetPlayer(owner);
        var summons = player.Summons.ToList();
        var idx = summons.FindIndex(s => s.InstanceId == summon.InstanceId);
        if (idx < 0)
        {
            return state;
        }

        var current = summons[idx];
        var nextCounter = RuleInvariants.DecrementCounter(current.Counter, CounterKind.Usage, 1);
        if (nextCounter is null && current.Counter?.Kind == CounterKind.Usage)
        {
            summons.RemoveAt(idx);
            state = state.WithPlayer(player with
            {
                Summons = summons,
                DiscardedSummonsCount = player.DiscardedSummonsCount + 1
            });
            state = AppendEvent(state, emitted, seq => new SummonChangedEvent(
                seq, commandSeq, state.Round, state.Phase, owner, "removed", current with { Counter = current.Counter with { Value = 0 } }, timestampUtc));
            if (_ruleProvider is not null)
            {
                var disposeCtx = new RuleExecutionContext
                {
                    State = state,
                    Player = owner,
                    CommandSeq = commandSeq,
                    TimestampUtc = timestampUtc,
                    EmittedEvents = emitted,
                    Combat = _combat,
                    Triggers = _triggers,
                    SourceCardId = current.SourceCardId,
                    Rng = _rng,
                    RuleProvider = _ruleProvider
                };
                _ruleProvider.OnSummonDisposedAtZeroUsage(disposeCtx, owner, current with { Counter = current.Counter with { Value = 0 } });
                state = disposeCtx.State;
            }
        }
        else if (nextCounter != current.Counter)
        {
            var updated = current with { Counter = nextCounter };
            summons[idx] = updated;
            state = state.WithPlayer(player with { Summons = summons });
            state = AppendEvent(state, emitted, seq => new SummonChangedEvent(
                seq, commandSeq, state.Round, state.Phase, owner, "updated", updated, timestampUtc));
        }

        return state;
    }

    private static GameState TickEndPhaseStatuses(
        GameState state,
        PlayerId playerId,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted
    )
    {
        var player = state.GetPlayer(playerId);
        var characters = player.Characters.ToList();

        for (var i = 0; i < characters.Count; i++)
        {
            var ch = characters[i];
            var remaining = new List<StatusInstance>();
            foreach (var status in ch.EffectiveStatuses)
            {
                if (status.Counter?.Kind == CounterKind.DurationRounds)
                {
                    var next = RuleInvariants.DecrementCounter(status.Counter, CounterKind.DurationRounds, 1);
                    if (next is null)
                    {
                        state = AppendEvent(state, emitted, seq => new StatusChangedEvent(
                            seq, commandSeq, state.Round, state.Phase, playerId, "removed", status, i, timestampUtc));
                        continue;
                    }

                    var updated = status with { Counter = next };
                    remaining.Add(updated);
                    state = AppendEvent(state, emitted, seq => new StatusChangedEvent(
                        seq, commandSeq, state.Round, state.Phase, playerId, "updated", updated, i, timestampUtc));
                }
                else
                {
                    remaining.Add(status);
                }
            }

            characters[i] = ch with { Statuses = remaining };
        }

        var teamRemaining = new List<StatusInstance>();
        foreach (var status in player.TeamStatuses)
        {
            if (status.Counter?.Kind == CounterKind.DurationRounds)
            {
                var next = RuleInvariants.DecrementCounter(status.Counter, CounterKind.DurationRounds, 1);
                if (next is null)
                {
                    state = AppendEvent(state, emitted, seq => new StatusChangedEvent(
                        seq, commandSeq, state.Round, state.Phase, playerId, "removed", status, null, timestampUtc));
                    continue;
                }

                var updated = status with { Counter = next };
                teamRemaining.Add(updated);
                state = AppendEvent(state, emitted, seq => new StatusChangedEvent(
                    seq, commandSeq, state.Round, state.Phase, playerId, "updated", updated, null, timestampUtc));
            }
            else
            {
                teamRemaining.Add(status);
            }
        }

        return state.WithPlayer(state.GetPlayer(playerId) with { Characters = characters, TeamStatuses = teamRemaining });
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
            state = AppendEvent(state, emitted, seq => new CardRevealedEvent(
                seq, commandSeq, state.Round, state.Phase, cmd.Player, cmd.CardInstanceId, cmd.CardId, cmd.TimestampUtc));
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
            state = state.WithPlayer(player with { Dice = RuleInvariants.SortDice(player, dice, _ruleProvider) });
            state = AppendEvent(state, emitted, seq => new DieRevealedEvent(
                seq, commandSeq, state.Round, state.Phase, cmd.Player, cmd.DieId, cmd.ActualType, cmd.TimestampUtc));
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

    private MatchStepResult ApplyUseTechnique(UseTechniqueCommand cmd, int commandSeq, List<MatchEvent> emitted)
    {
        if (!ValidateActionTurn(cmd.Player, out var errCode, out var errMsg))
        {
            return MatchStepResult.Failure(_state, errCode!, errMsg!);
        }

        var state = _state;
        var player = state.GetPlayer(cmd.Player);
        var activeSlot = player.ActiveCharacterIndex;
        var activeChar = player.Characters[activeSlot];
        if (activeChar.IsDefeated)
        {
            return MatchStepResult.Failure(state, "CHARACTER_DEFEATED", "Active character is defeated.");
        }

        if (RuleInvariants.IsCharacterFrozen(activeChar))
        {
            return MatchStepResult.Failure(state, "CHARACTER_FROZEN", "Frozen characters cannot use techniques.");
        }

        if (activeChar.TechniqueCardId is not > 0 || activeChar.TechniqueUsages <= 0)
        {
            return MatchStepResult.Failure(state, "NO_TECHNIQUE_EQUIPPED", "Active character has no usable Technique equipped.");
        }

        var techId = activeChar.TechniqueCardId.Value;
        if (_ruleProvider is not null && !_ruleProvider.CanUseTechnique(state, cmd.Player, activeSlot, techId, out var techErr, out var techMsg))
        {
            return MatchStepResult.Failure(_state, techErr ?? "TECHNIQUE_CONDITION_NOT_MET", techMsg ?? "Technique condition is not met.");
        }

        // Technique cost comes from the rule provider (e.g., Xenochromatic Hunter's Ray = 2 Void, Full Throttle = 2 Void, Blazing Trail = 0)
        var cost = _ruleProvider?.GetTechniqueCost(techId) ?? DiceCost.Any(1);
        if (!DicePaymentValidator.TryValidatePayment(player, state.RngMode, cmd.SpentDieIds, cost, out var spentDice, out errCode, out errMsg))
        {
            return MatchStepResult.Failure(_state, errCode!, errMsg!);
        }

        if (spentDice.Count > 0)
        {
            state = SpendDice(state, cmd.Player, spentDice, $"technique:{techId}", commandSeq, cmd.TimestampUtc, emitted);
        }

        var execCtx = new RuleExecutionContext
        {
            State = state,
            Player = cmd.Player,
            CommandSeq = commandSeq,
            TimestampUtc = cmd.TimestampUtc,
            EmittedEvents = emitted,
            Combat = _combat,
            Triggers = _triggers,
            SourceCardId = techId,
            Rng = _rng,
            RuleProvider = _ruleProvider
        };
        _ruleProvider?.ResolveTechnique(execCtx, activeSlot, techId);
        state = execCtx.State;

        // Decrement technique usage
        player = state.GetPlayer(cmd.Player);
        var chars = player.Characters.ToList();
        var updatedCh = chars[activeSlot];
        var nextUsages = Math.Max(0, updatedCh.TechniqueUsages - 1);
        chars[activeSlot] = updatedCh with
        {
            TechniqueUsages = nextUsages,
            TechniqueCardId = nextUsages == 0 ? null : updatedCh.TechniqueCardId
        };
        state = state.WithPlayer(player with { Characters = chars });

        if (nextUsages == 0 && _ruleProvider is not null)
        {
            var depCtx = new RuleExecutionContext
            {
                State = state,
                Player = cmd.Player,
                CommandSeq = commandSeq,
                TimestampUtc = cmd.TimestampUtc,
                EmittedEvents = emitted,
                Combat = _combat,
                Triggers = _triggers,
                SourceCardId = techId,
                Rng = _rng,
                RuleProvider = _ruleProvider
            };
            _ruleProvider.OnTechniqueDepleted(depCtx, activeSlot, techId);
            state = depCtx.State;
        }

        if (!execCtx.ForceFastAction && state.Phase != GamePhase.Finished && state.PendingChoice is null)
        {
            if (state.PendingDefeatSwitchPlayer is not null)
            {
                state = state with { PendingTurnPassAfterDefeatSwitch = true };
            }
            else
            {
                state = PassTurnIfOpponentActive(state, cmd.Player);
                state = RunTurnStartAndPreparedSkills(state, commandSeq, cmd.TimestampUtc, emitted);
            }
        }
        else if (state.Phase == GamePhase.ActionPhase)
        {
            state = RefreshCanCharged(state, cmd.Player);
        }

        return MatchStepResult.Success(state, emitted);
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
            EndReason = "concede",
            PendingChoice = null,
            PendingDefeatSwitchPlayer = null
        };

        state = AppendEvent(state, emitted, seq => new PhaseChangedEvent(seq, commandSeq, state.Round, GamePhase.Finished, cmd.Player, previousPhase, cmd.TimestampUtc));
        state = AppendEvent(state, emitted, seq => new MatchEndedEvent(seq, commandSeq, state.Round, GamePhase.Finished, cmd.Player, winner, "concede", cmd.TimestampUtc));

        return MatchStepResult.Success(state, emitted);
    }

    private bool ValidateActionTurn(PlayerId player, out string? errorCode, out string? errorMessage)
    {
        if (_state.Phase != GamePhase.ActionPhase)
        {
            errorCode = "INVALID_PHASE";
            errorMessage = $"Action requires phase '{GamePhase.ActionPhase}', but match is in '{_state.Phase}'.";
            return false;
        }

        if (_state.ActivePlayer != player)
        {
            errorCode = "NOT_YOUR_TURN";
            errorMessage = $"It is {_state.ActivePlayer}'s turn, not {player}'s.";
            return false;
        }

        if (_state.GetPlayer(player).HasDeclaredRoundEnd)
        {
            errorCode = "ROUND_ALREADY_ENDED";
            errorMessage = $"{player} has already declared end of round.";
            return false;
        }

        errorCode = null;
        errorMessage = null;
        return true;
    }

    internal static DiceCost ApplyDiceReduction(DiceCost cost, int anyReduction) =>
        ApplyDiceReduction(cost, 0, anyReduction);

    internal static DiceCost ApplyDiceReduction(DiceCost cost, int unalignedReduction, int anyReduction)
    {
        var unaligned = Math.Max(0, cost.Unaligned);
        var same = Math.Max(0, cost.SameElement);
        var matching = Math.Max(0, cost.MatchingElement);

        if (unalignedReduction > 0)
        {
            unaligned = Math.Max(0, unaligned - unalignedReduction);
        }

        // Official GITCG / piovium deductOmniCost order: Matching Element -> Same Element -> Unaligned
        if (anyReduction > 0)
        {
            var remainingReduction = anyReduction;
            var takeM = Math.Min(matching, remainingReduction);
            matching -= takeM;
            remainingReduction -= takeM;
            var takeS = Math.Min(same, remainingReduction);
            same -= takeS;
            remainingReduction -= takeS;
            var takeU = Math.Min(unaligned, remainingReduction);
            unaligned -= takeU;
        }

        var fixedElement = matching == 0 ? ElementType.None : cost.FixedElement;
        return cost with
        {
            Unaligned = unaligned,
            SameElement = same,
            MatchingElement = matching,
            FixedElement = fixedElement
        };
    }

    private static GameState SpendDice(
        GameState state,
        PlayerId playerId,
        List<DieInstance> spentDice,
        string reason,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted
    )
    {
        var spentIds = spentDice.Select(d => d.DieId).ToHashSet();
        var player = state.GetPlayer(playerId);
        var remaining = player.Dice.Where(d => !spentIds.Contains(d.DieId)).ToArray();
        state = state.WithPlayer(player with { Dice = remaining });
        return AppendEvent(state, emitted, seq => new DiceSpentEvent(
            seq, commandSeq, state.Round, state.Phase, playerId, spentDice, reason, timestampUtc));
    }

    private static GameState PassTurnIfOpponentActive(GameState state, PlayerId currentPlayer)
    {
        var opponent = currentPlayer.Opponent();
        return state.GetPlayer(opponent).HasDeclaredRoundEnd
            ? state
            : state with { ActivePlayer = opponent };
    }

    private static SkillType InferSkillType(int skillIndex) => skillIndex switch
    {
        0 => SkillType.NormalAttack,
        1 => SkillType.ElementalSkill,
        2 => SkillType.ElementalBurst,
        _ => SkillType.Passive
    };

    private static GameState RefreshCanCharged(GameState state, PlayerId playerId)
    {
        var p = state.GetPlayer(playerId);
        return state.WithPlayer(p with { CanChargedThisAction = p.Dice.Count % 2 == 0 });
    }

    private GameState RunTurnStartAndPreparedSkills(
        GameState state,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted
    )
    {
        for (var guard = 0; guard < 8 && state.Phase == GamePhase.ActionPhase && state.PendingChoice is null && state.PendingDefeatSwitchPlayer is null; guard++)
        {
            var current = state.ActivePlayer;
            var player = state.GetPlayer(current);
            if (player.HasDeclaredRoundEnd)
            {
                break;
            }

            state = FireHook(state, TriggerHook.OnBeforeCharacterAction, commandSeq, timestampUtc, emitted, current);
            if (state.Phase != GamePhase.ActionPhase || state.PendingChoice is not null || state.PendingDefeatSwitchPlayer is not null)
            {
                break;
            }

            player = state.GetPlayer(current);
            var activeSlot = player.ActiveCharacterIndex;
            if (activeSlot < 0 || activeSlot >= player.Characters.Count)
            {
                break;
            }

            var activeChar = player.Characters[activeSlot];
            if (activeChar.PreparedSkill is null)
            {
                break;
            }

            // Frozen cancels prepared skill on turn start
            if (RuleInvariants.IsCharacterFrozen(activeChar))
            {
                state = RuleInvariants.SetPreparedSkill(state, current, activeSlot, null);
                break;
            }

            state = RuleInvariants.TickPreparedSkill(state, current, activeSlot, out var ready, out var triggered);
            if (!ready || triggered is null)
            {
                break;
            }

            if (_ruleProvider is not null)
            {
                var execCtx = new RuleExecutionContext
                {
                    State = state,
                    Player = current,
                    CommandSeq = commandSeq,
                    TimestampUtc = timestampUtc,
                    EmittedEvents = emitted,
                    Combat = _combat,
                    Triggers = _triggers,
                    SourceCardId = triggered.CharacterCardId,
                    Rng = _rng,
                    RuleProvider = _ruleProvider
                };
                _ruleProvider.ResolvePreparedSkill(execCtx, activeSlot, triggered);
                state = execCtx.State;
            }

            if (state.Phase == GamePhase.Finished || state.PendingChoice is not null)
            {
                break;
            }

            if (state.PendingDefeatSwitchPlayer is not null)
            {
                state = state with { PendingTurnPassAfterDefeatSwitch = true };
                break;
            }

            var next = PassTurnIfOpponentActive(state, current);
            if (next.ActivePlayer == current)
            {
                state = next;
                break;
            }

            state = next;
        }

        return state;
    }

    private GameState FireHook(
        GameState state,
        TriggerHook hook,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        PlayerId? player
    )
    {
        if (hook == TriggerHook.OnBeforeCharacterAction && player.HasValue)
        {
            state = RefreshCanCharged(state, player.Value);
        }

        var ctx = new TriggerContext
        {
            Hook = hook,
            State = state,
            EmittedEvents = emitted,
            CommandSeq = commandSeq,
            TimestampUtc = timestampUtc,
            Player = player,
            Combat = _combat,
            Triggers = _triggers,
            RuleProvider = _ruleProvider,
            Rng = _rng
        };
        _triggers.Fire(ctx);
        return ctx.State;
    }

    private static PlayerState CreateInitialPlayer(
        PlayerId id,
        DeckSetup setup,
        RngMode mode,
        IMatchRng rng,
        IMatchRuleProvider? ruleProvider,
        ref int nextInstanceId
    )
    {
        var characters = setup.RoleCardIds
            .Select((cardId, slot) => CharacterState.CreateInitial(
                slot,
                cardId,
                ruleProvider?.GetCharacterMaxHp(cardId) ?? GameConstants.DefaultCharacterMaxHp,
                ruleProvider?.GetCharacterMaxEnergy(cardId) ?? GameConstants.DefaultCharacterMaxEnergy
            ))
            .ToArray();

        var deckCards = new List<CardInstance>(setup.ActionCardIds.Count);
        if (mode == RngMode.Simulated)
        {
            var shuffledIds = setup.ActionCardIds.ToList();
            rng.Shuffle(shuffledIds);

            // Guarantee Arcane Legend cards start in opening hand (matches piovium: move legend cards to top of pile)
            if (ruleProvider is not null)
            {
                var insertAt = 0;
                for (var i = 0; i < shuffledIds.Count && insertAt < GameConstants.OpeningHandSize; i++)
                {
                    if (ruleProvider.IsCardType(shuffledIds[i], ActionCardType.ArcaneLegend))
                    {
                        (shuffledIds[i], shuffledIds[insertAt]) = (shuffledIds[insertAt], shuffledIds[i]);
                        insertAt++;
                    }
                }
            }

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
            TeamStatuses: [],
            InitialDeckActionCardIds: setup.ActionCardIds.ToArray(),
            InitialTalentCount: ruleProvider is null ? 0 : setup.ActionCardIds.Count(ruleProvider.IsTalentCard)
        );
    }

    private GameState DrawCards(
        GameState state,
        PlayerId playerId,
        int count,
        int commandSeq,
        DateTimeOffset? timestampUtc,
        List<MatchEvent> emitted,
        IReadOnlyList<int>? explicitCardIds = null,
        IReadOnlySet<int>? skipCardIds = null
    )
    {
        for (var i = 0; i < count; i++)
        {
            var player = state.GetPlayer(playerId);
            if (player.Deck.Count == 0)
            {
                break;
            }

            var deck = player.Deck.ToList();
            var pickIdx = 0;
            if (skipCardIds is { Count: > 0 })
            {
                while (pickIdx < deck.Count &&
                       deck[pickIdx].CardId.TryGetValue(out var candidateId) &&
                       skipCardIds.Contains(candidateId))
                {
                    pickIdx++;
                }

                if (pickIdx >= deck.Count)
                {
                    pickIdx = 0;
                }
            }

            var drawn = deck[pickIdx];
            deck.RemoveAt(pickIdx);
            state = state.WithPlayer(player with { Deck = deck });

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

            state = RuleInvariants.AddCardToHand(state, playerId, drawn, commandSeq, timestampUtc, emitted, out _);
        }

        return state;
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
