using GitcgEngine.Cards;
using GitcgEngine.Cards.Packs;
using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class ArcaneAndTransfigurationTests
{
    private static MatchEngine CreateActionEngine(
        int[] p1Roles,
        int[] p2Roles,
        int[] p1Hand,
        DiceType[] p1Dice,
        CardDefinitionRegistry registry,
        int[]? p1Deck = null,
        DiceType[]? p2Dice = null
    )
    {
        var baseState = GameState.Empty(MvpCurrentPack.Version, RngMode.External);
        var p1 = baseState.P1 with
        {
            ActiveCharacterIndex = 0,
            Characters = p1Roles.Select((id, slot) => CharacterState.CreateInitial(slot, id, registry.GetRoleDefinition(id)!.MaxHp, registry.GetRoleDefinition(id)!.MaxEnergy)).ToArray(),
            Hand = p1Hand.Select((id, i) => new CardInstance(i + 1, MaybeKnown<int>.Known(id))).ToArray(),
            Deck = (p1Deck ?? Enumerable.Repeat(332004, 15).ToArray()).Select((id, i) => new CardInstance(50 + i, MaybeKnown<int>.Known(id))).ToArray(),
            Dice = p1Dice.Select((t, i) => new DieInstance(100 + i, t)).ToArray(),
            InitialDeckActionCardIds = p1Deck ?? Enumerable.Repeat(332004, 30).ToArray()
        };
        var p2 = baseState.P2 with
        {
            ActiveCharacterIndex = 0,
            Characters = p2Roles.Select((id, slot) => CharacterState.CreateInitial(slot, id, registry.GetRoleDefinition(id)!.MaxHp, registry.GetRoleDefinition(id)!.MaxEnergy)).ToArray(),
            Deck = Enumerable.Range(0, 15).Select(i => new CardInstance(250 + i, MaybeKnown<int>.Known(332004))).ToArray(),
            Dice = (p2Dice ?? [DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro]).Select((t, i) => new DieInstance(300 + i, t)).ToArray()
        };

        return new MatchEngine(
            baseState with { Round = 1, Phase = GamePhase.ActionPhase, ActivePlayer = PlayerId.P1, P1 = p1, P2 = p2, NextInstanceId = 500 },
            ruleProvider: registry
        );
    }

    [Fact]
    public void ArcaneLegend_GuaranteedInOpeningHand_InSimulatedMode()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var actionCards = Enumerable.Repeat(332004, 29).Append(330012).ToArray(); // 1 Arcane Legend
        var deck = new DeckSetup([1104, 1402, 2602], actionCards);

        // Verify across many seeds that the Arcane Legend is ALWAYS in the opening 5-card hand
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var engine = new MatchEngine(registry);
            var start = engine.Apply(new StartMatchCommand(MvpCurrentPack.Version, RngMode.Simulated, deck, deck, Seed: seed));
            Assert.True(start.Succeeded);
            Assert.Contains(engine.State.P1.Hand, c => c.CardId.TryGetValue(out var cid) && cid == 330012);
            Assert.Contains(engine.State.P2.Hand, c => c.CardId.TryGetValue(out var cid) && cid == 330012);
        }
    }

    [Fact]
    public void DeckValidation_RejectsMultipleArcaneLegends_And_InvalidTransfigurationElements()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var validDeck = new DeckSetup([1104, 1402, 2602], Enumerable.Repeat(332004, 30).ToArray());

        // 2 Arcane Legends must be rejected
        var twoLegends = new DeckSetup([1104, 1402, 2602], Enumerable.Repeat(332004, 28).Concat([330012, 330013]).ToArray());
        var e1 = new MatchEngine(registry);
        var r1 = e1.Apply(new StartMatchCommand(MvpCurrentPack.Version, RngMode.Simulated, twoLegends, validDeck, Seed: 1));
        Assert.False(r1.Succeeded);
        Assert.Equal("ARCANE_LEGEND_DECK_LIMIT", r1.ErrorCode);

        // Lava Blessing (331007) requires Pyro + Geo
        var badLava = new DeckSetup([1104, 1402, 2602], Enumerable.Repeat(332004, 29).Append(331007).ToArray());
        var e2 = new MatchEngine(registry);
        var r2 = e2.Apply(new StartMatchCommand(MvpCurrentPack.Version, RngMode.Simulated, badLava, validDeck, Seed: 1));
        Assert.False(r2.Succeeded);
        Assert.Equal("TRANSFIGURATION_ELEMENT_MISMATCH", r2.ErrorCode);

        // Overload Blessing (331012) requires Pyro + Electro
        var badOverload = new DeckSetup([1104, 1402, 2602], Enumerable.Repeat(332004, 29).Append(331012).ToArray());
        var e3 = new MatchEngine(registry);
        var r3 = e3.Apply(new StartMatchCommand(MvpCurrentPack.Version, RngMode.Simulated, badOverload, validDeck, Seed: 1));
        Assert.False(r3.Succeeded);
        Assert.Equal("TRANSFIGURATION_ELEMENT_MISMATCH", r3.ErrorCode);

        // Valid Pyro + Geo + Electro deck accepts both Transfiguration cards
        var goodTransfig = new DeckSetup([1310, 1402, 2602], Enumerable.Repeat(332004, 28).Concat([331007, 331012]).ToArray());
        var e4 = new MatchEngine(registry);
        Assert.True(e4.Apply(new StartMatchCommand(MvpCurrentPack.Version, RngMode.Simulated, goodTransfig, validDeck, Seed: 1)).Succeeded);
    }

    [Fact]
    public void TransfigurationGeneratedCards_MatchPioviumCosts()
    {
        var registry = MvpCurrentPack.CreateRegistry();

        var turnfire = registry.GetActionDefinition(MvpCurrentPack.LavaBlessingTurnfireCardId)!.Cost;
        Assert.Equal(ElementType.Pyro, turnfire.FixedElement);
        Assert.Equal(2, turnfire.MatchingElement);

        var remelting = registry.GetActionDefinition(MvpCurrentPack.LavaBlessingRemeltingCardId)!.Cost;
        Assert.Equal(ElementType.Geo, remelting.FixedElement);
        Assert.Equal(3, remelting.MatchingElement);

        var pursuing = registry.GetActionDefinition(MvpCurrentPack.OverloadedPursuingFireCardId)!.Cost;
        Assert.Equal(ElementType.Pyro, pursuing.FixedElement);
        Assert.Equal(1, pursuing.MatchingElement);

        var thunder = registry.GetActionDefinition(MvpCurrentPack.OverloadedThunderstrikeCardId)!.Cost;
        Assert.Equal(ElementType.Electro, thunder.FixedElement);
        Assert.Equal(2, thunder.MatchingElement);
    }

    [Fact]
    public void OverloadedPursuingFire_TriggersOnBeforeActionAfterThreeOpponentSwitches()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateActionEngine(
            [1310, 1402, 1408], [1104, 1402, 2602],
            [MvpCurrentPack.OverloadedPursuingFireCardId, 332001], // Pursuing Fire (1 Pyro) + Bestest (2 unaligned)
            [DiceType.Pyro], registry, p1Deck: [332004, 332004]
        );

        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [100])).Succeeded);
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);

        // P2 switches 3 times while P1 has already ended round
        Assert.True(engine.Apply(new SwitchCharacterCommand(PlayerId.P2, 1, [300])).Succeeded);
        Assert.True(engine.Apply(new SwitchCharacterCommand(PlayerId.P2, 2, [301])).Succeeded);
        var sw3 = engine.Apply(new SwitchCharacterCommand(PlayerId.P2, 0, [302]));
        Assert.True(sw3.Succeeded);

        // Must NOT trigger immediately during opponent's switch!
        Assert.DoesNotContain(sw3.EmittedEvents, e => e is CardPlayedEvent cp && cp.PlayerSide == PlayerId.P1);
        Assert.Equal(3, engine.State.P1.TeamStatuses.First(s => s.StatusKey == MvpCurrentPack.OverloadPursuingCountStatus).Counter!.Value);

        // Triggers on P1's next beforeAction (after Round 2 Roll Phase -> ActionPhase)
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, Enumerable.Repeat(DiceType.Pyro, 8).ToArray())).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P2, Enumerable.Repeat(DiceType.Cryo, 8).ToArray())).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, [], IsReroll: true, RerollDieIds: [])).Succeeded);
        var actionStart = engine.Apply(new SubmitDiceRollCommand(PlayerId.P2, [], IsReroll: true, RerollDieIds: []));
        Assert.True(actionStart.Succeeded);

        // P1 auto-played Bestest Travel Companion (cost 2) for free (+2 Omni!) and consumed switchCount
        Assert.Contains(actionStart.EmittedEvents, e => e is CardPlayedEvent cp && cp.PlayerSide == PlayerId.P1 && cp.CardId == 332001);
        Assert.DoesNotContain(engine.State.P1.TeamStatuses, s => s.StatusKey == MvpCurrentPack.OverloadPursuingCountStatus);
    }

    [Fact]
    public void OverloadedThunderstrike_DealsOneThenTwoMax_AndResetsAtRoundEnd()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateActionEngine(
            [1310, 1402, 1408], [1104, 1402, 2602],
            [MvpCurrentPack.OverloadedThunderstrikeCardId], [DiceType.Electro, DiceType.Electro], registry
        );

        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);

        // Switch 1 -> 1 Piercing; Switch 2 -> 2 Piercing; Switch 3 -> still capped at 2 Piercing!
        var s1 = engine.Apply(new SwitchCharacterCommand(PlayerId.P2, 1, [300]));
        var s2 = engine.Apply(new SwitchCharacterCommand(PlayerId.P2, 2, [301]));
        var s3 = engine.Apply(new SwitchCharacterCommand(PlayerId.P2, 0, [302]));
        Assert.Contains(s1.EmittedEvents, e => e is DamageCalculatedEvent d && d.IsPiercing && d.BaseDamage == 1);
        Assert.Contains(s2.EmittedEvents, e => e is DamageCalculatedEvent d && d.IsPiercing && d.BaseDamage == 2);
        Assert.Contains(s3.EmittedEvents, e => e is DamageCalculatedEvent d && d.IsPiercing && d.BaseDamage == 2);

        // End Round resets Thunderstrike damageValue back to 1
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);
        Assert.DoesNotContain(engine.State.P1.TeamStatuses, s => s.StatusKey == MvpCurrentPack.OverloadThunderBonusStatus);
    }

    [Fact]
    public void LavaBlessingRemelting_TriggersWhenOpponentTakesSelfPyroDamage()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateActionEngine(
            [2602, 1310, 1104], [1310, 1408, 2306],
            [MvpCurrentPack.LavaBlessingRemeltingCardId], [DiceType.Geo, DiceType.Geo, DiceType.Geo], registry
        );

        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101, 102])).Succeeded);
        var events = new List<MatchEvent>();
        // Simulate P2 taking Pyro damage from an external/self source (attacker = null)
        var after = engine.Combat.DealDamage(engine.State, new DamageRequest(null, PlayerId.P2, 0, ElementType.Pyro, 1), engine.Triggers, 2, null, events);
        Assert.Contains(after.P1.TeamStatuses, s => s.StatusKey == CoreStatusKeys.CrystallizeShield && s.Counter?.Value == 2);
    }

    [Fact]
    public void Transfiguration_AutoDeploysAtRound1ActionPhaseStart_WhenTeamHasExactTwoElements()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        // Exact Pyro + Geo team (Lyney, Azhdaha, Linnea) with Lava Blessing (331007)
        var lavaDeck = new DeckSetup([1310, 2602, 1614], Enumerable.Repeat(332004, 29).Append(331007).ToArray());
        // Exact Pyro + Electro team (Lyney, Razor, Yae Miko) with Overload Blessing (331012)
        var overloadDeck = new DeckSetup([1310, 1402, 1408], Enumerable.Repeat(332004, 29).Append(331012).ToArray());

        // Test BOTH Simulated and External mode!
        foreach (var mode in new[] { RngMode.Simulated, RngMode.External })
        {
            var engine = new MatchEngine(registry);
            Assert.True(engine.Apply(new StartMatchCommand(MvpCurrentPack.Version, mode, lavaDeck, overloadDeck, Seed: 42, InitialFirstPlayer: PlayerId.P1)).Succeeded);
            Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P1, [])).Succeeded);
            Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P2, [])).Succeeded);
            Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P1, 0)).Succeeded);
            Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P2, 0)).Succeeded);

            var allDendro = Enumerable.Repeat(DiceType.Dendro, 8).ToArray();
            Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, allDendro)).Succeeded);
            Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P2, allDendro)).Succeeded);
            Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, [], IsReroll: true, RerollDieIds: [])).Succeeded);
            var startAction = engine.Apply(new SubmitDiceRollCommand(PlayerId.P2, [], IsReroll: true, RerollDieIds: []));
            Assert.True(startAction.Succeeded);

            // P1 Lava Blessing auto-deployed and converted 4 dice to 2 Pyro + 2 Geo
            Assert.Contains(engine.State.P1.Supports, s => s.SupportKey == MvpCurrentPack.LavaBlessingSupport);
            Assert.Equal(2, engine.State.P1.Dice.Count(d => d.Type == DiceType.Pyro));
            Assert.Equal(2, engine.State.P1.Dice.Count(d => d.Type == DiceType.Geo));

            // P2 Overload Blessing auto-deployed and converted 4 dice to 2 Electro + 2 Pyro
            Assert.Contains(engine.State.P2.Supports, s => s.SupportKey == MvpCurrentPack.OverloadBlessingSupport);
            Assert.Equal(2, engine.State.P2.Dice.Count(d => d.Type == DiceType.Electro));
            Assert.Equal(2, engine.State.P2.Dice.Count(d => d.Type == DiceType.Pyro));
        }

        // 3-element team (Pyro + Geo + Electro) MUST NOT auto-deploy Lava Blessing
        var threeElemDeck = new DeckSetup([1310, 2602, 1402], Enumerable.Repeat(332004, 29).Append(331007).ToArray());
        var e3 = new MatchEngine(registry);
        Assert.True(e3.Apply(new StartMatchCommand(MvpCurrentPack.Version, RngMode.External, threeElemDeck, threeElemDeck, InitialFirstPlayer: PlayerId.P1)).Succeeded);
        Assert.True(e3.Apply(new ResolveMulliganCommand(PlayerId.P1, [])).Succeeded);
        Assert.True(e3.Apply(new ResolveMulliganCommand(PlayerId.P2, [])).Succeeded);
        Assert.True(e3.Apply(new SelectStartingCharacterCommand(PlayerId.P1, 0)).Succeeded);
        Assert.True(e3.Apply(new SelectStartingCharacterCommand(PlayerId.P2, 0)).Succeeded);
        var dendro = Enumerable.Repeat(DiceType.Dendro, 8).ToArray();
        Assert.True(e3.Apply(new SubmitDiceRollCommand(PlayerId.P1, dendro)).Succeeded);
        Assert.True(e3.Apply(new SubmitDiceRollCommand(PlayerId.P2, dendro)).Succeeded);
        Assert.True(e3.Apply(new SubmitDiceRollCommand(PlayerId.P1, [], IsReroll: true, RerollDieIds: [])).Succeeded);
        Assert.True(e3.Apply(new SubmitDiceRollCommand(PlayerId.P2, [], IsReroll: true, RerollDieIds: [])).Succeeded);
        Assert.DoesNotContain(e3.State.P1.Supports, s => s.SupportKey == MvpCurrentPack.LavaBlessingSupport);
    }
}
