using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 军师入口（sim/league/Advise.cs，--advise-record）：负责人打过的那局在引擎里重演，每个属于他座位的决定上问一次模型，
// 建议写成一个块一个决定。钉住（评估器用七头 fixture 和两个桩，不起真模型）：
//   记录里负责人座位的每个决定恰好一块——换牌一块，option/end_turn/choice 步各一块（引擎记录确定性重演，一步不少）；
//   每块的前三个候选的下标都落在这一手的合法动作数里，advised 的下标也是；候选至多三条、互不重复；
//   换牌块评的就是发到的那几张开局牌（引擎记录的开局和手牌一致，多重集相等）；
//   只有价值头的模型（V 桩）不崩：普通决定各有一行拒答、换牌块按「全留」建议，价值头的分照报、块里没有候选；
//   恒报「没见过的卡」的桩：每个决定一行拒答、块里没有候选、拒答行带着没见过的张数。
// 记录的来源是一局脚本局：换牌全留，第一手先出牌、之后先攻击后出牌，每边做满十手后只结束回合——
// 记录里有换牌、有打出、有攻击，对局打到疲劳分胜负。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class AdviseProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string Model()
    {
        string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));
        string model = Path.Combine(root, "tests", "league-tools", "data", "tiny-evaluator.onnx");
        Check(File.Exists(model), "the tiny evaluator fixture is in the tree (" + model + ")");
        return model;
    }

    [GroupProof("league-advise")]
    internal static void Run()
    {
        Archetypes.Load(DeckList.FindFile(MetaFile));
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);

        // —— 记录：一局脚本局（两边同一个写法，各一份策略）——
        GameResult played = RecordedGame.Play(
            new GameSpec(boarlock, boarlock, Seed: 5, FirstPlayer: 1) { Shuffled = false },
            new ScriptedPolicy(), new ScriptedPolicy(), out ReplayRecord record);
        Check(record.MulliganOf(1)?.Keep != null && record.MulliganOf(2)?.Keep != null,
            "the record carries both seats' mulligans");
        Check(record.Steps.Any(step => step.Block == "PLAY"), "the record holds a play step");
        Check(record.Steps.Any(step => step.Block == "ATTACK"), "the record holds an attack step");
        Check(record.Steps.Count >= 10, $"the record holds a handful of steps ({record.Steps.Count};"
            + $" the scripted game finished: {played.Finished})");

        // —— 七头 fixture：一块一个决定，候选都在这一手的合法清单里，换牌评的就是开局那几张 ——
        string advicePath = Path.Combine(Path.GetTempPath(), "league-advise-" + Guid.NewGuid().ToString("N") + ".txt");
        string model = Model();
        Advise.Summary summary;
        using (var evaluator = new OnnxEvaluator(model))
        using (var writer = new StreamWriter(advicePath))
            summary = Advise.AdviseRecord(record, 1, evaluator, writer, Path.GetFileName(model));
        var blocks = ParseBlocks(File.ReadAllLines(advicePath));

        int expected = 1 + record.Steps.Count(step => step.Actor == 1 && step.Kind is "option" or "end_turn" or "choice");
        Check(blocks.Count == expected, $"one block per decision of seat 1: {blocks.Count} blocks, expected {expected}"
            + $" (1 mulligan + {expected - 1} steps)");
        Check(blocks.Count == summary.Decisions, $"the summary counts the same decisions ({summary.Decisions})");
        Check(summary.Report.FullyMatched, $"the scripted engine record replays cleanly ({summary.Report})");
        Check(blocks[0].Kind == "mulligan", $"the first block is the mulligan ({blocks[0].Header})");

        var opening = record.MulliganOf(1).Opening.OrderBy(id => id, StringComparer.Ordinal).ToList();
        var kept = blocks[0].KeepCards.OrderBy(id => id, StringComparer.Ordinal).ToList();
        Check(kept.Count > 0 && kept.SequenceEqual(opening),
            $"the mulligan block advises on the dealt opening hand ([{string.Join(" ", kept)}]"
            + $" against [{string.Join(" ", opening)}])");

        foreach (var block in blocks)
        {
            foreach (string index in block.OptionIndexes.Concat(block.Advised))
                Check(int.TryParse(index, out int i) && i >= 0 && i < block.Legal,
                    $"candidate index {index} of [{block.Header}] is within the decision's legal count ({block.Legal})");
            if (block.Kind == "mulligan") continue;
            Check(block.OptionIndexes.Count <= 3, "at most three candidates per action block");
            Check(block.OptionIndexes.Distinct().Count() == block.OptionIndexes.Count, "candidates are distinct options");
            Check(block.Advised.Count == 1, "each action block names the model's pick");
            Check(block.Value != null, "every block reports the model's value");
        }
        Check(blocks.Count(block => block.Kind != "mulligan" && block.OptionIndexes.Count == 3) > 0,
            "at least one action block shows three candidates");
        Check(blocks.All(block => block.KeepCards.Count == 0 || block.Kind == "mulligan"),
            "keep lines appear in the mulligan block only");

        // —— V 模型（只有价值头）：不崩；普通决定各一行拒答、换牌按全留；价值照报、块里没有候选 ——
        string vRaw;
        using (var writer = new StringWriter())
        {
            Advise.Summary vSummary = Advise.AdviseRecord(record, 1, new ValueOnlyEvaluator(), writer, "value-only stub");
            Check(vSummary.Decisions == expected, $"the V model still gets a block per decision ({vSummary.Decisions})");
            Check(vSummary.Refusals == vSummary.Decisions - 1,
                $"every action decision is refused, only the mulligan keeps all ({vSummary.Refusals} of {vSummary.Decisions})");
            Check(vSummary.Skipped == 0, $"nothing is skipped on the V model ({vSummary.Skipped})");
            vRaw = writer.ToString();
        }
        Check(vRaw.Contains("refused no-policy-head"), "the V model's action blocks say they have no candidates");
        Check(vRaw.Contains("keep all"), "the V model's mulligan block advises keep-all");
        Check(vRaw.Contains("value 0.5"), "the V model still reports its value head");
        Check(!vRaw.Contains("  option "), "the V model gives no candidates");

        // —— 恒报「没见过的卡」的桩：每个决定一行拒答，拒答行带着没见过的张数 ——
        string unseenRaw;
        using (var writer = new StringWriter())
        {
            Advise.Summary unseenSummary = Advise.AdviseRecord(record, 1, new UnseenEvaluator(), writer, "unseen stub");
            Check(unseenSummary.Decisions == expected && unseenSummary.Refusals == unseenSummary.Decisions,
                $"every decision is refused when the model reports unseen cards ({unseenSummary.Refusals} of {unseenSummary.Decisions})");
            Check(!writer.ToString().Contains("  option "), "a refused decision carries no candidates");
            unseenRaw = writer.ToString();
        }
        Check(unseenRaw.Contains("refused unseen 1"), "the refusal line names the unseen-card count");

        Console.WriteLine("PASS league advise: --advise-record walks a recorded game and asks the model on every decision of"
            + " the owner's seat; one block per decision (the mulligan plus every option/end_turn/choice step),"
            + " every candidate index within that decision's legal count, at most three distinct candidates plus the model's pick,"
            + " and the mulligan block scored exactly the dealt opening hand;"
            + " a value-only model gets a block per decision with a refusal line per action decision, keep-all on the mulligan"
            + " and its value reported; a stub that always reports unseen cards refuses every decision with the count;"
            + " and the scripted record (mulligan, plays, attacks) replays cleanly through the advise pass");
    }

    // —— 原始建议的解析（格式见 Advise.cs 的类注释）——

    private sealed class Block
    {
        internal string Header;
        internal string Kind;                       // mulligan / action
        internal string Value;
        internal int Legal;
        internal List<string> OptionIndexes = new();
        internal List<string> Advised = new();
        internal List<string> KeepCards = new();
    }

    private static List<Block> ParseBlocks(string[] lines)
    {
        var blocks = new List<Block>();
        Block current = null;
        foreach (string line in lines)
        {
            if (line.StartsWith("decision ", StringComparison.Ordinal))
            {
                string[] parts = line.Split(' ');
                current = new Block { Header = line, Kind = parts[5], Value = parts[7],
                    Legal = int.Parse(parts[9]) };
                blocks.Add(current);
            }
            else if (current == null) continue;
            else if (line.StartsWith("  option ", StringComparison.Ordinal))
                current.OptionIndexes.Add(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]);
            else if (line.StartsWith("  advised ", StringComparison.Ordinal))
                current.Advised.Add(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]);
            else if (line.StartsWith("  keep ", StringComparison.Ordinal) && line.Contains(" call "))
                current.KeepCards.Add(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[2]);
        }
        return blocks;
    }

    // —— 记录的来源：一局脚本局 ——

    /// <summary>换牌全留；第一手先出牌，之后先攻击后出牌；每边做满十手后只结束回合（对局打到疲劳分胜负）。</summary>
    private sealed class ScriptedPolicy : IPolicy
    {
        private int _taken;

        public string Name => "scripted";

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            if (player.Choice?.ChoiceType == ChoiceType.MULLIGAN) return legal[^1];   // 全留（留下的牌最多的那份选项）
            _taken++;
            PlayerTask task = _taken == 1
                ? legal.FirstOrDefault(item => item.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                    ?? legal.FirstOrDefault(item => item.PlayerTaskType == PlayerTaskType.MINION_ATTACK)
                : legal.FirstOrDefault(item => item.PlayerTaskType == PlayerTaskType.MINION_ATTACK)
                    ?? legal.FirstOrDefault(item => item.PlayerTaskType == PlayerTaskType.PLAY_CARD);
            return task ?? EndTurn(legal);
        }

        private static PlayerTask EndTurn(IReadOnlyList<PlayerTask> legal) =>
            legal.OfType<EndTurnTask>().FirstOrDefault() ?? legal[0];
    }

    /// <summary>只有价值头的评估器桩（SearchProof 的 ValueOnlyEvaluator 同一个模式）：Logits/Keep 都是 null，值恒 0.5。</summary>
    private sealed class ValueOnlyEvaluator : IEvaluator
    {
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
        {
            var results = new EvaluatorResult[batch.Count];
            for (int i = 0; i < results.Length; i++)
                results[i] = new EvaluatorResult { Value = 0.5f, WinNow = 0.5f, LoseSoon = 0.5f, Unseen = 0 };
            return results;
        }

        void IDisposable.Dispose() { }
    }

    /// <summary>恒报「没见过的卡」的评估器桩：每个决定都拒答。</summary>
    private sealed class UnseenEvaluator : IEvaluator
    {
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
        {
            var results = new EvaluatorResult[batch.Count];
            for (int i = 0; i < results.Length; i++)
                results[i] = new EvaluatorResult { Value = 0.5f, Unseen = 1 };
            return results;
        }

        void IDisposable.Dispose() { }
    }
}
