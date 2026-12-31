using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 对手暗区换成候选外的牌，公开观察、抽样和搜索结果应保持一致。
internal static class AuditHiddenResidualProof
{
    [GroupProof("audit-hidden-residual")]
    internal static void Run()
    {
        string meta = DeckList.FindFile("data/league/wild-meta-2026-12.json");
        Archetypes.Load(meta);
        var deck = DeckList.AllFromMetaFile(meta).First(d => d.Id == CommandLine.Boarlock);
        var candidates = Archetypes.ForClass(deck.Hero.Class);
        int row = candidates.ToList().FindIndex(c => c.Name == deck.Archetype);
        var belief = new float[Observation.MaxCandidates];
        belief[row] = 1;
        string inside = candidates[row].CardIds.First(id => HiddenZoneRules.DefinitionSwappable(Cards.FromId(id)));
        string outside = new[] { "CS2_168", "CS2_172", "CS2_200" }.First(id => candidates.All(c => !c.Contains(id)));
        Game Make(string id)
        {
            var theirs = ProofScaffold.SmokeDeck("HERO_07", "other", (id, 8));
            var game = Runner.NewGame(new GameSpec(deck, theirs, 11) { Shuffled = false });
            for (int i = 0; i < 2; i++)
                MechanicProof.Check(Runner.Act(game, Runner.Legal(game).OfType<ChooseTask>().Last()), "keep the opening hand");
            // 这个用例要求每个手牌槽都是匿名的，包括通常公开的后手额外牌。
            foreach (var card in game.Player2.HandZone)
                HiddenZoneRules.SetKnownToOpponent(card, false);
            MechanicProof.Mana(game.Player1, 10);
            return game;
        }
        var a = Make(inside);
        var b = Make(outside);
        byte[] View(Game g) => Observation.Build(g, g.Player1, Runner.Legal(g)).Bytes();
        MechanicProof.Check(View(a).SequenceEqual(View(b)), "the root must have identical visible inputs");
        var legacy = WorldSampler.Sample(b, b.Player2, belief, null, 71);
        MechanicProof.Check(legacy.Residual >= 8, "legacy sampling retains foreign cards");
        WorldSample Draw(Game g) => WorldSampler.Sample(g, g.Player2, belief, null, 71, strictPool: true);
        // 来路不是开局的槽走重抽、不读真牌；FromDeck 的池是对方自己的牌库、根方看不见，严格模式连列都不列，按版本牌表有放回抽一张。
        // 这张标记两边各标同一张：槽的构成相同，世界才该相同；b 的真牌（候选外的 outside）在它的来路池里也列不出来，世界里不能有它。
        HiddenZoneRules.SetProvenance(a.Player2.HandZone[0], new Provenance(ProvenanceKind.FromDeck));
        HiddenZoneRules.SetProvenance(b.Player2.HandZone[0], new Provenance(ProvenanceKind.FromDeck));
        var x = Draw(a);
        var y = Draw(b);
        MechanicProof.Check(x.Residual == 0 && y.ResidualEntityIds.Count == 0 && y.KeepShort == 0
            && x.HandSlots.SequenceEqual(y.HandSlots) && x.DeckSlots.SequenceEqual(y.DeckSlots)
            && y.HandSlots.Concat(y.DeckSlots).All(c => c != null && c.Id != outside),
            "no private residual or unchanged anonymous slot may enter the sampled world"
            + $" (hand [{string.Join("/", x.HandSlots.Select(c => c?.Id))}] vs [{string.Join("/", y.HandSlots.Select(c => c?.Id))}],"
            + $" residual {x.Residual}/{y.Residual}, short {y.KeepShort})");

        using var evaluator = new Probe(belief);
        Search RunSearch(Game game, string id)
        {
            var legal = Runner.Legal(game);
            MechanicProof.Check(legal.Count > 1, "exercise a real decision");
            var search = new Search(game, game.Player1, legal, evaluator, 7, 8, new[] { id }, strictPool: true);
            while (!search.Done) search.Step();
            MechanicProof.Check(search.Completed == 8 && search.WorldsSampled == 8 && search.Voided == 0
                && search.ResidualKept == 0, "all eight strict worlds must complete without residuals");
            return search;
        }
        var first = RunSearch(a, inside);
        var second = RunSearch(b, outside);
        MechanicProof.Check(first.ChosenIndex == second.ChosenIndex && first.RootValue == second.RootValue
            && first.RawVisitCounts.SequenceEqual(second.RawVisitCounts) && first.VisitCounts.SequenceEqual(second.VisitCounts),
            "same decision, value and visits after changing only the opponent's private cards");
    }

    private sealed class Probe(float[] belief) : IEvaluator
    {
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch) =>
            batch.Select(o => new EvaluatorResult {
                Logits = new float[Math.Max(1, o.ActionCount)], Keep = new float[10], Belief = belief,
                Value = o.Bytes().Aggregate(0u, (h, b) => unchecked(h * 31 + b)) % 997 / 997f
            }).ToArray();
        public void Dispose() { }
    }
}
