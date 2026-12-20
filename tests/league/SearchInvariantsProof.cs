using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LeagueSim;

// 搜索的不变值 proof（优化计划 2026-12-19，Task 1、4 共用；设计 docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md 第 3.2 节）：
// ③ 虚拟损失守恒——下行每占一条边（slot.VirtualLosses.Add）都恰好撤一次，作废和故障的槽也不例外；
// Search 每波收尾后查一遍，proof 里读两个座位的累计计数（正常恒为 0）。
// 场景一：带世界的 mcts（tiny-evaluator.onnx、16 模拟、对手真实主牌表）打 6 局，两个座位的 VirtualLossLeft 都是 0。
// 场景二：故障注入——第 k 次评估抛异常的评估器（k 取 3、5、9）各打 2 局，制造「评估失败」的槽（results == null 那条路），
// 虚拟损失照撤、VirtualLossLeft 仍是 0，且 EvalFailures > 0（注入确实走到了那条路）。
// 没覆盖：克隆失败、装世界失败的路径没有现成的注入口。检查信息用英文。
internal static class SearchInvariantsProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int Simulations = 16;
    private const int Games = 6;

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string Root() => Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));

    private static string Model() => Path.Combine(Root(), "tests", "league-tools", "data", "tiny-evaluator.onnx");

    // 第 k 次评估抛异常的评估器：制造「评估失败」的槽（Search 里 results == null 的那条路），看虚拟损失撤不撤。
    private sealed class FlakyEvaluator : IEvaluator
    {
        private readonly IEvaluator _inner;
        private int _calls;
        private readonly int _throwsAt;
        public FlakyEvaluator(IEvaluator inner, int throwsAt) { _inner = inner; _throwsAt = throwsAt; }
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch) => ++_calls == _throwsAt ? throw new InvalidOperationException("injected") : _inner.Evaluate(batch);
        public void Dispose() => _inner.Dispose();
    }

    [GroupProof("league-search-invariants")]
    internal static void Run()
    {
        string meta = DeckList.FindFile(MetaFile);
        Archetypes.Load(meta);
        var decks = DeckList.AllFromMetaFile(meta);
        DeckList mine = decks.First(deck => deck.Id == "953d43b55ac7"), theirs = decks.First(deck => deck.Id == "067cbecd0b99");
        string model = Model();
        Check(File.Exists(model), "the tiny evaluator fixture is in the tree (" + model + ")");
        IReadOnlyList<string> mineList = mine.Cards.Select(card => card.Id).ToList();
        IReadOnlyList<string> theirsList = theirs.Cards.Select(card => card.Id).ToList();

        // ③ 带世界的 mcts 内战 6 局：每个可搜索的决定都抽世界、走波次，两个座位的虚拟损失都守恒。
        int searched = 0;
        for (int game = 0; game < Games; game++)
        {
            int seed = 61001 + game;
            var first = new MctsPolicy(new OnnxEvaluator(model), seed * 7919 + 1, Simulations, theirsList);
            var second = new MctsPolicy(new OnnxEvaluator(model), seed * 7919 + 2, Simulations, mineList);
            Runner.Play(new GameSpec(mine, theirs, seed, 1), first, second);
            foreach (MctsPolicy seat in new[] { first, second })
            {
                searched += seat.Decisions;
                Check(seat.VirtualLossLeft == 0,
                    $"game {seed}: seat {seat.Name} leaves no virtual loss (left {seat.VirtualLossLeft}, decisions {seat.Decisions})");
            }
        }
        Check(searched > 0, $"the six worlds games searched at least one decision ({searched})");

        // ③ 故障注入：评估器抛异常 → results == null，这一波的槽全部作废，走过的虚损失照撤。
        foreach (int throwsAt in new[] { 3, 5, 9 })
            for (int game = 0; game < 2; game++)
            {
                int seed = 62000 + throwsAt * 10 + game;
                var first = new MctsPolicy(new FlakyEvaluator(new OnnxEvaluator(model), throwsAt), seed * 7919 + 1, Simulations, theirsList);
                var second = new MctsPolicy(new FlakyEvaluator(new OnnxEvaluator(model), throwsAt), seed * 7919 + 2, Simulations, mineList);
                Runner.Play(new GameSpec(mine, theirs, seed, 1), first, second);
                int failures = first.EvalFailures + second.EvalFailures;
                Check(first.VirtualLossLeft == 0 && second.VirtualLossLeft == 0,
                    $"throwing at evaluation {throwsAt} (seed {seed}): no virtual loss is left (seat 1 {first.VirtualLossLeft}, seat 2 {second.VirtualLossLeft})");
                Check(failures > 0,
                    $"throwing at evaluation {throwsAt} (seed {seed}): the injected throw reached the failed-evaluation path"
                    + $" (eval failures {failures}, root eval failed slots {first.RootEvalFailedSlots + second.RootEvalFailedSlots})");
                Check(first.Decisions + second.Decisions > 0,
                    $"throwing at evaluation {throwsAt} (seed {seed}): the seats still searched ({first.Decisions + second.Decisions} decisions)");
            }

        Console.WriteLine("PASS league search invariants: virtual losses are conserved across every wave (six worlds mcts games leave no loss on either seat;"
            + " an evaluator that throws at evaluations 3, 5 and 9 voids the wave and still removes every virtual loss, with EvalFailures > 0)");
    }
}
