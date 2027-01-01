using GitcgEngine.Cards;
using GitcgEngine.Cards.Packs;
using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class MvpCardHandlersTests
{
    private static readonly int[] AllMvpRoleIds =
        [1104, 1217, 1310, 1315, 1402, 1408, 1413, 1517, 1612, 1614, 2306, 2602];

    private static readonly int[] AllMvpActionIds =
    [
        213151, 214022, 215171, 216141, 226022,
        312004, 312017, 312019, 312021, 312025, 312029, 312030, 313001,
        321012, 321015, 322009, 322035, 323004,
        330012, 330013, 330015,
        331007, 331012, 331301, 331721,
        332001, 332002, 332004, 332006, 332019, 332024, 332025, 332031, 332032, 332036,
        332050, 332051, 332052, 332054, 332055, 332060, 332062, 332064, 332065, 332067,
        333003, 333004, 333013, 333027, 333031
    ];

    private static MatchEngine CreateActionEngine(int[] p1Roles, int[] p1HandIds, DiceType[] p1Dice, CardDefinitionRegistry registry)
    {
        var baseState = GameState.Empty(MvpCurrentPack.Version, RngMode.External);
        var hand = p1HandIds.Select((id, i) => new CardInstance(i + 1, MaybeKnown<int>.Known(id))).ToArray();
        var deck = Enumerable.Range(0, 10).Select(i => new CardInstance(50 + i, MaybeKnown<int>.Known(332004))).ToArray();
        var dice = p1Dice.Select((t, i) => new DieInstance(100 + i, t)).ToArray();

        var p1 = baseState.P1 with
        {
            ActiveCharacterIndex = 0,
            Characters = p1Roles.Select((id, slot) => CharacterState.CreateInitial(slot, id, registry.GetRoleDefinition(id)!.MaxHp, registry.GetRoleDefinition(id)!.MaxEnergy)).ToArray(),
            Hand = hand,
            Deck = deck,
            Dice = dice
        };
        var p2 = baseState.P2 with
        {
            ActiveCharacterIndex = 0,
            Characters = [CharacterState.CreateInitial(0, 1310), CharacterState.CreateInitial(1, 1408), CharacterState.CreateInitial(2, 2306)]
        };

        return new MatchEngine(
            baseState with { Round = 1, Phase = GamePhase.ActionPhase, ActivePlayer = PlayerId.P1, P1 = p1, P2 = p2, NextInstanceId = 500 },
            ruleProvider: registry
        );
    }

    [Fact]
    public void MvpRegistry_LoadsAllTwelveRolesAndFiftyActions_FromEmbeddedJson()
    {
        var registry = MvpCurrentPack.CreateRegistry();

        Assert.Equal(12, registry.Roles.Count);
        Assert.Equal(50, registry.Actions.Count);

        foreach (var roleId in AllMvpRoleIds)
        {
            var role = registry.GetRoleDefinition(roleId);
            Assert.NotNull(role);
            Assert.True(role.Skills.Count >= 3);
            Assert.NotNull(registry.GetSkill(roleId, 0));
            Assert.NotNull(registry.GetSkill(roleId, 1));
            Assert.NotNull(registry.GetSkill(roleId, 2));
        }

        foreach (var actionId in AllMvpActionIds)
        {
            var action = registry.GetActionDefinition(actionId);
            Assert.NotNull(action);
            Assert.NotNull(registry.GetActionCard(actionId));
        }

        Assert.Null(registry.GetRoleDefinition(999999));
        Assert.Null(registry.GetActionDefinition(999999));
        Assert.Null(registry.GetRoleDefinition(1104, "nonexistent-patch"));
    }

    [Fact]
    public void MvpRegistry_MatchesExactHoyolabRoleStats()
    {
        var registry = MvpCurrentPack.CreateRegistry();

        Assert.Equal(ElementType.Cryo, registry.GetCharacterElement(1104));
        Assert.Equal(11, registry.GetRoleDefinition(1104)!.MaxHp);
        Assert.Equal(3, registry.GetRoleDefinition(1104)!.MaxEnergy);

        Assert.Equal(ElementType.Pyro, registry.GetCharacterElement(1315));
        Assert.Equal(0, registry.GetRoleDefinition(1315)!.MaxEnergy);

        Assert.Equal(ElementType.Electro, registry.GetCharacterElement(1413));
        Assert.Equal(4, registry.GetRoleDefinition(1413)!.MaxEnergy);

        Assert.Equal(ElementType.Anemo, registry.GetCharacterElement(1517));
        Assert.Equal(11, registry.GetRoleDefinition(1517)!.MaxHp);

        Assert.Equal(ElementType.Geo, registry.GetCharacterElement(1614));
        Assert.Equal(11, registry.GetRoleDefinition(1614)!.MaxHp);
    }

    [Fact]
    public void MvpRegistry_TransparentlyReportsUnverifiedNewerPatchCards()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var unverified = registry.GetUnverifiedCardIds();

        Assert.Contains(1217, unverified); // Columbina
        Assert.Contains(1315, unverified); // Mavuika
        Assert.Contains(1517, unverified); // Varka
        Assert.Contains(1612, unverified); // Illuga
        Assert.Contains(1614, unverified); // Linnea
        Assert.Contains(331007, unverified); // Elemental Transfiguration: Lava Blessing
        Assert.Contains(331721, unverified); // Moonsign: Ascendant Gleam
        Assert.DoesNotContain(1104, unverified); // Chongyun
        Assert.DoesNotContain(332004, unverified); // Strategize
    }

    [Fact]
    public void Staples_Strategize_Bestest_WovenFlames_And_SwitchBuffs_WorkEndToEnd()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateActionEngine(
            [1310, 1408, 2306],
            [332004, 332001, 331301, 332006, 332002],
            [DiceType.Hydro, DiceType.Cryo, DiceType.Geo],
            registry
        );

        // Strategize (1 same): draws 2
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [100])).Succeeded);
        Assert.Equal(6, engine.State.P1.Hand.Count);

        // The Bestest Travel Companion! (2 unaligned): +2 Omni
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 2, [101, 102])).Succeeded);
        Assert.Equal(2, engine.State.P1.Dice.Count(d => d.Type == DiceType.Omni));

        // Woven Flames (0): +1 Pyro
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 3, [])).Succeeded);
        Assert.Equal(1, engine.State.P1.Dice.Count(d => d.Type == DiceType.Pyro));

        // Leave It to Me! (0) + Changing Shifts (0) -> next switch costs 0 AND is a Fast Action!
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 4, [])).Succeeded);
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 5, [])).Succeeded);

        var sw = engine.Apply(new SwitchCharacterCommand(PlayerId.P1, 1, []));
        Assert.True(sw.Succeeded);
        Assert.Equal(1, engine.State.P1.ActiveCharacterIndex);
        Assert.Equal(PlayerId.P1, engine.State.ActivePlayer); // Fast switch retained turn!
        Assert.Contains(sw.EmittedEvents, e => e is CharacterSwitchedEvent cs && cs.IsFastAction);
    }

    [Fact]
    public void LotusFlowerCrisp_MarksFullnessAndReducesIncomingDamageByThree()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateActionEngine([1104, 1402, 2602], [333003], [DiceType.Cryo], registry);

        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [100], TargetRefs: [0])).Succeeded);
        Assert.True(engine.State.P1.Characters[0].IsFullThisRound);

        var events = new List<MatchEvent>();
        var afterHit = engine.Combat.DealDamage(
            engine.State,
            new DamageRequest(PlayerId.P2, PlayerId.P1, 0, ElementType.Physical, 4),
            engine.Triggers,
            2,
            null,
            events
        );

        Assert.Equal(10, afterHit.P1.Characters[0].Hp); // 11 - (4 - 3)
        Assert.Contains(events, e => e is DamageCalculatedEvent d && d.ShieldOrReduction == 3 && d.FinalDamage == 1);
    }

    [Fact]
    public void CharacterSkills_LyneySummon_And_MavuikaChoicePrompt_ExecuteCleanly()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateActionEngine(
            [1310, 1315, 1612],
            [],
            [DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro],
            registry
        );

        // Lyney skill 1: 3 Pyro DMG + Grin-Malkin Hat summon
        var lyneyRes = engine.Apply(new UseSkillCommand(PlayerId.P1, 1, [100, 101, 102]));
        Assert.True(lyneyRes.Succeeded);
        Assert.Equal(7, engine.State.P2.Characters[0].Hp);
        Assert.Contains(engine.State.P1.Summons, s => s.SummonKey == MvpCurrentPack.GrinMalkinHatSummon);

        // Test Mavuika skill 1 prompt directly
        var mavuikaEngine = CreateActionEngine([1315, 1614, 1612], [], [DiceType.Pyro, DiceType.Pyro, DiceType.Pyro], registry);
        var mavuikaRes = mavuikaEngine.Apply(new UseSkillCommand(PlayerId.P1, 1, [100, 101, 102]));
        Assert.True(mavuikaRes.Succeeded);
        Assert.NotNull(mavuikaEngine.State.PendingChoice);
        Assert.Equal("mavuika_flamestrider", mavuikaEngine.State.PendingChoice!.PromptKey);

        var choiceId = mavuikaEngine.State.PendingChoice.ChoiceId;
        var resolved = mavuikaEngine.Apply(new SubmitChoiceCommand(PlayerId.P1, choiceId, [2]));
        Assert.True(resolved.Succeeded);
        Assert.Null(mavuikaEngine.State.PendingChoice);
        Assert.Contains(resolved.EmittedEvents, e => e is EffectTriggeredEvent eff && eff.EffectKey == "flamestrider:2");
    }
}
