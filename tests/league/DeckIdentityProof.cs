using LeagueSim;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 钉住原始牌表在模拟、搜索中的可见边界，以及野猪术老师使用的公开证据。
internal static class DeckIdentityProof
{
    [GroupProof("deck-identity")]
    internal static void Run()
    {
        var mine = ProofScaffold.SmokeDeck("HERO_07", "mine", ("CS2_231", 10), ("CS2_200", 20));
        var other = ProofScaffold.SmokeDeck("HERO_08", "other", ("CS2_186", 30));
        var game = Runner.NewGame(new GameSpec(mine, other, 13));
        var me = game.Player1;
        Observation Observe(Controller player) => Observation.Build(player.Game, player, Array.Empty<PlayerTask>());
        int[] Original(Observation obs) => Enumerable.Range(obs.CountStart, obs.Counts)
            .Where(row => obs.Num1(row, 0) == Observation.ZoneOriginalDeck)
            .SelectMany(row => Enumerable.Repeat(obs.Card[row], obs.Num1(row, 1))).ToArray();
        int[] expected = mine.Cards.Select(card => CardIndex.Of(card.Id)).OrderBy(id => id).ToArray();
        Proof.Check(Original(Observe(me)).SequenceEqual(expected), "the starting list preserves copies and hides the shuffle");
        Proof.Check(Original(Observe(game.Player2)).SequenceEqual(Enumerable.Repeat(CardIndex.Of("CS2_186"), 30)),
            "the second seat sees only its own list");
        LeagueCardsProof.PutOnTop(me, "SW_075");
        var changed = Observe(me);
        Proof.Check(Original(changed).SequenceEqual(expected) && Archetypes.OwnDeck(me).Size == 30 &&
            changed.MineProfile.SequenceEqual(Archetypes.Profile(mine.Cards.Select(card => card.Id))),
            "adding a card to the live deck cannot change its starting profile or identity");
        var copy = game.CloneForSimulation(72);
        Archetypes.CopyOriginalDeck(me, copy.Player1);
        Proof.Check(Original(Observe(copy.Player1)).SequenceEqual(expected) && Original(Observe(copy.Player2)).Length == 0,
            "a simulation inherits only the searcher's starting list");

        LeagueCardsProof.Summon(game.Player2, "CS2_200");
        LeagueCardsProof.Summon(game.Player2, "CS2_200");
        Proof.Check(BoarlockLinePolicyV2.OpponentKind(me) == BoarlockLinePolicyV2.OppKind.Aggro,
            "early board pressure overrides a combo class prior");
        var curve = new short[Observation.ProfileLen];
        curve[0] = 30;
        curve[11] = 12;
        Proof.Check(BoarlockLinePolicyV2.CurveKind(curve, BoarlockLinePolicyV2.OppKind.Control)
            == BoarlockLinePolicyV2.OppKind.Midrange, "a four-mana minion curve can override the class prior");
        var fixture = LeagueCardsProof.NewGame(true, "SW_075");
        var player = fixture.Player1;
        player.GraveyardZone.Add((Minion)Entity.FromCard(player, Cards.FromId("SW_075")));
        Proof.Check(BoarlockLinePolicyV2.BoarDeaths(player) == 0, "a graveyard entry alone is not a death");
        LeagueCardsProof.Summon(player, "SW_075").ToBeDestroyed = true;
        fixture.DeathProcessingAndAuraUpdate();
        Proof.Check(BoarlockLinePolicyV2.BoarDeaths(player) == 1 && BoarlockLinePolicyV2.BoarDeaths(player.Opponent) == 0,
            "only the controller's actual deaths advance the sword");
    }
}
