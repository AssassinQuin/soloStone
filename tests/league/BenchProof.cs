using System;
using System.IO;
using System.Linq;
using LeagueSim;

// 基准量具口径的 proof（2026-12-19）：搜索的分段计时互不重叠——clone、world、tree、encode、eval 五段的和不超过这个座位
// 搜索的总耗时（每毫秒向下取整，放一个决定 1 毫秒的余量）；评估过叶子的座位 encode 段不为 0；树复用候选的读数在 0 到
// 可搜索的决定数之间（Task 3 接上）。用 tiny-evaluator.onnx、暗影牧对野猪术的主版本牌表打一局。检查信息用英文。
internal static class BenchProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int Simulations = 8;

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string Root() => Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));

    private static string Model() => Path.Combine(Root(), "tests", "league-tools", "data", "tiny-evaluator.onnx");

    [GroupProof("league-bench")]
    internal static void Run()
    {
        string meta = DeckList.FindFile(MetaFile);
        Archetypes.Load(meta);
        var decks = DeckList.AllFromMetaFile(meta);
        DeckList mine = decks.First(deck => deck.Id == "953d43b55ac7"), theirs = decks.First(deck => deck.Id == "067cbecd0b99");
        var first = new MctsPolicy(new OnnxEvaluator(Model()), 60001 * 7919 + 1, Simulations);
        var second = new MctsPolicy(new OnnxEvaluator(Model()), 60001 * 7919 + 2, Simulations);
        Runner.Play(new GameSpec(mine, theirs, 60001, 1), first, second);

        foreach (MctsPolicy seat in new[] { first, second })
        {
            Check(seat.Decisions > 0, "the seat searched at least one decision");
            Check(seat.ReuseCandidates >= 0 && seat.ReuseCandidates <= seat.Decisions,
                $"tree reuse candidates ({seat.ReuseCandidates}) sit between 0 and the decisions searched ({seat.Decisions})");
            long segments = seat.CloneMs + seat.WorldMs + seat.TreeMs + seat.EncodeMs + seat.EvalMs;
            Check(segments <= seat.TotalMs + seat.Decisions,
                $"the five segments ({segments} ms) do not exceed the time searched ({seat.TotalMs} ms)");
        }
        Check(first.EncodeMs > 0 || second.EncodeMs > 0, "leaves were encoded (the encode segment is not 0)");
        string memory = MemoryReport.Read("proof");
        Check(memory.Contains("working set") && memory.Contains("private") && memory.Contains("managed heap"),
            "the memory line carries the working set, the private bytes and the managed heap: " + memory);
        Console.WriteLine("PASS league bench: clone, world, tree, encode and eval are disjoint segments of the time searched; the encode segment is measured");
    }
}
