using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 固定种子验证公开池重抽、回合边界计数和同回合候选的预算。
internal static class SearchPlanningProof
{
    [GroupProof("league-search-planning")]
    internal static void Run()
    {
        Archetypes.Load(DeckList.FindFile("data/league/wild-meta-2026-12.json"));
        // 后手公开获得的额外手牌不能挤占三十张起始牌表的槽位。
        var priest = DeckList.FromMetaFile(DeckList.FindFile("data/league/wild-meta-2026-12.json"), "953d43b55ac7");
        var boar = DeckList.FromMetaFile(DeckList.FindFile("data/league/wild-meta-2026-12.json"), CommandLine.Boarlock);
        foreach (var spec in new[] { new GameSpec(priest, boar, 9731102, 2), new GameSpec(boar, priest, 9731201, 1) })
        {
            Game opening = Runner.NewGame(spec);
            for (int i = 0; i < 2; i++)
                MechanicProof.Check(Runner.Act(opening, Runner.Legal(opening).OfType<ChooseTask>()
                    .OrderByDescending(t => t.Choices.Count).First()), "keep opening cards");
            var opponent = opening.CurrentPlayer.Opponent;
            var world = WorldSampler.Sample(opening, opponent, null, null, 7, strictPool: true);
            MechanicProof.Check(world.Redrawn == 30 && world.KeepShort == 0 && world.Residual == 0
                && world.HandSlots.Count(c => c == null) == 1,
                $"seed {spec.Seed}: deal all and only the opening deck");
        }
        var mine = ProofScaffold.SmokeDeck("HERO_07", "mine", ("CS2_168", 8));
        var large = ProofScaffold.SmokeDeck("HERO_01", "large", ("CS2_168", 34));
        Game game = Runner.NewGame(new GameSpec(mine, large, 17) { Shuffled = false });
        var candidates = Archetypes.ForClass(game.Player2.Hero.Card.Class);
        int small = candidates.ToList().FindIndex(c =>
            Archetypes.VersionLists(Archetypes.IndexOf(c.Name)).All(v => v.Cards.Sum(row => row.Count) <= 30));
        MechanicProof.Check(small >= 0, "fixture has a short public archetype");
        var belief = new float[Observation.MaxCandidates];
        for (int i = 0; i < candidates.Count; i++) belief[i] = i == small ? 1 : 1e-7f;
        var sample = WorldSampler.Sample(game, game.Player2, belief, null, 7, strictPool: true);
        MechanicProof.Check(sample.ArchetypeIndex != Archetypes.IndexOf(candidates[small].Name)
            && sample.Redrawn >= 34 && sample.KeepShort == 0 && sample.Residual == 0,
            "an impossible first draw retries a complete public world");

        var other = ProofScaffold.SmokeDeck("HERO_07", "other", ("CS2_168", 8));
        game = Runner.NewGame(new GameSpec(mine, other, 17) { Shuffled = false });
        for (int i = 0; i < 2; i++)
            MechanicProof.Check(Runner.Act(game, Runner.Legal(game).OfType<ChooseTask>()
                .OrderByDescending(t => t.Choices.Count).First()), "keep all");
        MechanicProof.SetHand(game.Player1);
        MechanicProof.Mana(game.Player1, 0);
        var search = new Search(game, game.Player1, Runner.Legal(game), new Probe(), 42, 1);
        search.Step();
        MechanicProof.Check(search.Completed == 1 && search.MaxDepthSteps == 1 && search.DepthSteps == 1
            && search.OpponentTurnSamples == 1 && search.NextOwnTurnSamples == 0 && search.SecondOwnTurnSamples == 0,
            "one forced end turn reaches the opponent exactly once");

        MechanicProof.SetHand(game.Player1, "CS2_029", "CS2_029");
        MechanicProof.Mana(game.Player1, 8);
        MechanicProof.Damage(game, game.Player2.Hero, 20);
        int health = game.Player2.Hero.Health;
        var shortRun = TacticalProbe.Find(game, 7, 1, 2);
        var line = TacticalProbe.Find(game, 7, 64, 2);
        MechanicProof.Check(shortRun.Actions.Count == 0 && shortRun.Attempts == 1
            && line.Actions.Count == 2 && line.Attempts <= 64 && game.Player2.Hero.Health == health
            && game.Player1.HandZone.Count == 2, "two spells win only inside the sampled clone and within budget");
        using var stream = new MemoryStream();
        using var recorder = new RecordingPolicy(1, new GreedyPolicy(5), new SampleWriter(stream), null, null, null,
            visits: (_, _, legal) => new int[legal.Count]);
        var result = Runner.Play(game, recorder, new GreedyPolicy(6), maxActions: 1);
        recorder.CompleteGame(result);
        recorder.Finish(0, 0);
        stream.Position = 0;
        MechanicProof.Check(SampleSet.Read(stream).Games.Single().Quality.HasFlag(SampleQuality.SearchFallback),
            "a search without visits marks the entire record");
    }

    private sealed class Probe : IEvaluator
    {
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch) =>
            batch.Select(o => new EvaluatorResult { Logits = new float[Math.Max(1, o.ActionCount)], Value = .5f }).ToArray();
        public void Dispose() { }
    }
}
