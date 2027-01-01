using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class ElementalReactionTests
{
    private static GameState CreateBattleState(ElementType[]? p2Slot0Aura = null)
    {
        var baseState = GameState.Empty("6.x", RngMode.Simulated, seed: 1UL);
        var p1 = baseState.P1 with
        {
            ActiveCharacterIndex = 0,
            Characters =
            [
                CharacterState.CreateInitial(0, 1614),
                CharacterState.CreateInitial(1, 1315),
                CharacterState.CreateInitial(2, 1612)
            ]
        };
        var p2 = baseState.P2 with
        {
            ActiveCharacterIndex = 0,
            Characters =
            [
                CharacterState.CreateInitial(0, 1310) with { AppliedElements = p2Slot0Aura ?? [] },
                CharacterState.CreateInitial(1, 1408),
                CharacterState.CreateInitial(2, 2306)
            ]
        };
        return baseState with
        {
            Round = 1,
            Phase = GamePhase.ActionPhase,
            ActivePlayer = PlayerId.P1,
            P1 = p1,
            P2 = p2
        };
    }

    [Theory]
    [InlineData(ElementType.Pyro, ElementType.Cryo, ReactionType.Melt, 2, 5)]
    [InlineData(ElementType.Pyro, ElementType.Hydro, ReactionType.Vaporize, 2, 5)]
    [InlineData(ElementType.Cryo, ElementType.Pyro, ReactionType.Melt, 2, 5)]
    [InlineData(ElementType.Hydro, ElementType.Pyro, ReactionType.Vaporize, 2, 5)]
    public void AmplifyingReactions_AddTwoDamageAndConsumeAura(
        ElementType trigger,
        ElementType aura,
        ReactionType expectedReaction,
        int expectedBonus,
        int expectedFinal
    )
    {
        var combat = new CombatPipeline();
        var triggers = new TriggerBus();
        var events = new List<MatchEvent>();
        var state = CreateBattleState([aura]);

        state = combat.DealDamage(state, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, trigger, 3), triggers, 1, null, events);

        Assert.Equal(10 - expectedFinal, state.P2.Characters[0].Hp);
        Assert.Empty(state.P2.Characters[0].AppliedElements);
        var dmg = Assert.Single(events.OfType<DamageCalculatedEvent>());
        Assert.Equal(expectedBonus, dmg.ReactionBonus);
        Assert.Equal(expectedFinal, dmg.FinalDamage);
        Assert.Contains(events, e => e is ElementalReactionTriggeredEvent r && r.Reaction == expectedReaction);
    }

    [Fact]
    public void Overloaded_DealsPlusTwoAndForcesOpponentSwitch()
    {
        var combat = new CombatPipeline();
        var triggers = new TriggerBus();
        var events = new List<MatchEvent>();
        var state = CreateBattleState([ElementType.Pyro]);

        state = combat.DealDamage(state, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, ElementType.Electro, 2), triggers, 1, null, events);

        Assert.Equal(6, state.P2.Characters[0].Hp);
        Assert.Equal(1, state.P2.ActiveCharacterIndex);
        Assert.Contains(events, e => e is ElementalReactionTriggeredEvent r && r.Reaction == ReactionType.Overloaded);
        Assert.Contains(events, e => e is CharacterSwitchedEvent s && s.PlayerSide == PlayerId.P2 && s.ToSlotIndex == 1);
    }

    [Theory]
    [InlineData(ElementType.Electro, ElementType.Hydro, ReactionType.ElectroCharged)]
    [InlineData(ElementType.Cryo, ElementType.Electro, ReactionType.Superconduct)]
    public void SuperconductAndElectroCharged_DealOnePiercingToStandby(
        ElementType trigger,
        ElementType aura,
        ReactionType expectedReaction
    )
    {
        var combat = new CombatPipeline();
        var triggers = new TriggerBus();
        var events = new List<MatchEvent>();
        var state = CreateBattleState([aura]);

        state = combat.DealDamage(state, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, trigger, 2), triggers, 1, null, events);

        Assert.Equal(7, state.P2.Characters[0].Hp);
        Assert.Equal(9, state.P2.Characters[1].Hp);
        Assert.Equal(9, state.P2.Characters[2].Hp);
        Assert.Contains(events, e => e is ElementalReactionTriggeredEvent r && r.Reaction == expectedReaction);
    }

    [Fact]
    public void Swirl_DoesNotStickAnemoAndPropagatesSwirledElementToStandby()
    {
        var combat = new CombatPipeline();
        var triggers = new TriggerBus();
        var events = new List<MatchEvent>();
        var state = CreateBattleState([ElementType.Cryo]);

        state = combat.DealDamage(state, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, ElementType.Anemo, 2), triggers, 1, null, events);

        Assert.Equal(8, state.P2.Characters[0].Hp);
        Assert.Empty(state.P2.Characters[0].AppliedElements);
        Assert.Equal(9, state.P2.Characters[1].Hp);
        Assert.Equal([ElementType.Cryo], state.P2.Characters[1].AppliedElements);
        Assert.Equal(9, state.P2.Characters[2].Hp);
        Assert.Equal([ElementType.Cryo], state.P2.Characters[2].AppliedElements);

        // Standalone Anemo/Geo never stick as auras
        var clean = CreateBattleState();
        clean = combat.DealDamage(clean, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, ElementType.Anemo, 1), triggers, 2, null, []);
        clean = combat.DealDamage(clean, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, ElementType.Geo, 1), triggers, 3, null, []);
        Assert.Empty(clean.P2.Characters[0].AppliedElements);
    }

    [Fact]
    public void Frozen_AppliesStatusAndShattersOnPhysicalForPlusTwo()
    {
        var combat = new CombatPipeline();
        var triggers = new TriggerBus();
        var events = new List<MatchEvent>();
        var state = CreateBattleState([ElementType.Hydro]);

        state = combat.DealDamage(state, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, ElementType.Cryo, 2), triggers, 1, null, events);
        Assert.Equal(7, state.P2.Characters[0].Hp);
        Assert.True(RuleInvariants.IsCharacterFrozen(state.P2.Characters[0]));

        state = combat.DealDamage(state, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, ElementType.Physical, 2), triggers, 2, null, events);
        Assert.Equal(3, state.P2.Characters[0].Hp);
        Assert.False(RuleInvariants.IsCharacterFrozen(state.P2.Characters[0]));
    }

    [Fact]
    public void Crystallize_GrantsShieldThatAbsorbsNonPiercingButNotPiercing()
    {
        var combat = new CombatPipeline();
        var triggers = new TriggerBus();
        var events = new List<MatchEvent>();
        var state = CreateBattleState([ElementType.Hydro]);

        state = combat.DealDamage(state, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, ElementType.Geo, 2), triggers, 1, null, events);
        Assert.Contains(state.P1.TeamStatuses, s => s.StatusKey == CoreStatusKeys.CrystallizeShield && s.Counter?.Value == 1);

        // Piercing ignores shield
        state = combat.DealDamage(state, new DamageRequest(PlayerId.P2, PlayerId.P1, 0, ElementType.Physical, 2, IsPiercing: true), triggers, 2, null, events);
        Assert.Equal(8, state.P1.Characters[0].Hp);
        Assert.Contains(state.P1.TeamStatuses, s => s.StatusKey == CoreStatusKeys.CrystallizeShield && s.Counter?.Value == 1);

        // Non-piercing consumes shield
        state = combat.DealDamage(state, new DamageRequest(PlayerId.P2, PlayerId.P1, 0, ElementType.Physical, 3), triggers, 3, null, events);
        Assert.Equal(6, state.P1.Characters[0].Hp);
        Assert.DoesNotContain(state.P1.TeamStatuses, s => s.StatusKey == CoreStatusKeys.CrystallizeShield);
    }

    [Fact]
    public void Bloom_Quicken_And_Burning_CreateAndConsumeReactionObjects()
    {
        var combat = new CombatPipeline();
        var triggers = new TriggerBus();
        var events = new List<MatchEvent>();

        // Bloom -> Dendro Core (+2 on Pyro)
        var bloomState = CreateBattleState([ElementType.Hydro]);
        bloomState = combat.DealDamage(bloomState, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, ElementType.Dendro, 1), triggers, 1, null, events);
        Assert.Contains(bloomState.P1.TeamStatuses, s => s.StatusKey == CoreStatusKeys.DendroCore);
        bloomState = combat.DealDamage(bloomState, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, ElementType.Pyro, 1), triggers, 2, null, events);
        Assert.Equal(5, bloomState.P2.Characters[0].Hp); // 10 - (1+1) - (1+2)
        Assert.DoesNotContain(bloomState.P1.TeamStatuses, s => s.StatusKey == CoreStatusKeys.DendroCore);

        // Quicken -> Catalyzing Field (+1 x2 on Dendro/Electro)
        var quickenState = CreateBattleState([ElementType.Electro]);
        quickenState = combat.DealDamage(quickenState, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, ElementType.Dendro, 1), triggers, 1, null, events);
        Assert.Contains(quickenState.P1.TeamStatuses, s => s.StatusKey == CoreStatusKeys.CatalyzingField && s.Counter?.Value == 2);
        quickenState = combat.DealDamage(quickenState, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, ElementType.Electro, 1), triggers, 2, null, events);
        Assert.Equal(6, quickenState.P2.Characters[0].Hp); // 10 - (1+1) - (1+1)
        Assert.Contains(quickenState.P1.TeamStatuses, s => s.StatusKey == CoreStatusKeys.CatalyzingField && s.Counter?.Value == 1);

        // Burning -> Burning Flame summon
        var burnState = CreateBattleState([ElementType.Dendro]);
        burnState = combat.DealDamage(burnState, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, ElementType.Pyro, 1), triggers, 1, null, events);
        Assert.Contains(burnState.P1.Summons, s => s.SummonKey == CoreStatusKeys.BurningFlame && s.Counter?.Value == 1);
    }

    [Fact]
    public void DefeatingAllThreeCharacters_FinishesMatch()
    {
        var combat = new CombatPipeline();
        var triggers = new TriggerBus();
        var events = new List<MatchEvent>();
        var state = CreateBattleState();

        state = combat.DealDamage(state, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, ElementType.Physical, 10), triggers, 1, null, events);
        Assert.Equal(PlayerId.P2, state.PendingDefeatSwitchPlayer);
        state = combat.DealDamage(state, new DamageRequest(PlayerId.P1, PlayerId.P2, 1, ElementType.Physical, 10), triggers, 2, null, events);
        Assert.Equal(GamePhase.ActionPhase, state.Phase);
        state = combat.DealDamage(state, new DamageRequest(PlayerId.P1, PlayerId.P2, 2, ElementType.Physical, 10), triggers, 3, null, events);

        Assert.Equal(GamePhase.Finished, state.Phase);
        Assert.Equal(PlayerId.P1, state.Winner);
        Assert.Equal("all_defeated", state.EndReason);
        Assert.Null(state.PendingDefeatSwitchPlayer);
        Assert.Contains(events, e => e is MatchEndedEvent me && me.Winner == PlayerId.P1);
    }
}
