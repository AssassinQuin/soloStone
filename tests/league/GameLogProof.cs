using System.Globalization;
using System.Text.RegularExpressions;
using LeagueSim;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 对局日志（sim/league/GameLog.cs，负责人 2026-12-17 的要求：自博弈的对局数据要有全日志，拿出某局就能
// 分析蒙特卡洛树搜索有没有生效、核对模拟得对不对）。这里钉住：
// mcts 内战的一局写出一个日志文件，头部带牌表、种子、先手、策略和复跑命令；
// 每个可搜索的决定有一个决定块——每个候选一行（原始访问数、平均价值），访问数总和 = 根访问数，
// 根价值和每个候选价值都在 0..1，没有退回；选中的下标是搜索自己的 ChosenIndex（Gumbel 根目标开时是候选集上
// σ(logit+g+c_visit·completedQ) 的 argmax，日志读数复算不了；SOLOSTONE_GUMBEL=0 回退路径是访问最多者、并列按先验高者；
// SOLOSTONE_PICK_TEMP 开（缺省 0＝argmax）时换成访问分布的采样——这里的断言只钉缺省关的路径）；
// 换牌记成「未搜索」；动作行数 = 对局的动作数，尾行和 GameResult 一致；
// 同一份种子重打一遍，两个日志文件逐字节相同——日志能逐字节复现，就是「模拟是否正确」的可执行判据。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class GameLogProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";

    // mcts 的先验和值从这里来：旧 fixture 模型（tools/league/train/fixture.py 生成的 tiny-policy.onnx）。
    // 它没有 outputs/route_classes 元数据——评估器装载时按旧约定走（八个输出、route 宽 8），这条 proof 顺带钉住
    // 旧模型的装载路径（V2 第 7 步起的新 fixture 是 tiny-evaluator.onnx，league-evaluator / league-neural-policy /
    // league-search 用它）。
    private static string Model()
    {
        string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));
        return Path.Combine(root, "tests", "league-tools", "data", "tiny-policy.onnx");
    }

    [GroupProof("game-log")]
    internal static void Run()
    {
        string meta = DeckList.FindFile(MetaFile);
        Archetypes.Load(meta);   // 模型的词表核对（OnnxEvaluator 装载时）要原型表；Program 启动时装，proof 自己装。
        var deck = DeckList.FromMetaFile(meta, CommandLine.Boarlock);
        string dirA = Path.Combine(Path.GetTempPath(), "game-log-proof-a");
        string dirB = Path.Combine(Path.GetTempPath(), "game-log-proof-b");
        var (result, path, mctsSeats) = LogOne(dirA, deck, 5);
        int blocks = 0;
        try
        {
            string[] lines = File.ReadAllLines(path);

            // 头：两副牌表、种子和先手、复跑命令都在。
            Check(lines.Count(line => line.StartsWith("# deck1 ", StringComparison.Ordinal) && line.Contains(deck.Id)) == 1,
                "the header names deck 1: " + lines.FirstOrDefault(line => line.StartsWith("# deck1 ", StringComparison.Ordinal)));
            Check(lines.Any(line => line.StartsWith("# seed 5, first player 1,", StringComparison.Ordinal)),
                "the header names the seed and the first player: " + lines.FirstOrDefault(line => line.StartsWith("# seed", StringComparison.Ordinal)));
            Check(lines.Any(line => line.StartsWith("# rerun: dotnet run", StringComparison.Ordinal)),
                "the header carries a rerun command: " + lines.FirstOrDefault(line => line.StartsWith("# rerun", StringComparison.Ordinal)));

            // 决定块：数 = 两个 mcts 座位的可搜索决定数；换牌两块都记成「未搜索」；没有退回。
            var heads = lines.Where(line => line.StartsWith("# decision", StringComparison.Ordinal)).ToList();
            blocks = SearchBlocks(lines).Count;
            Check(blocks > 0 && blocks == heads.Count(line => line.Contains(" simulations, root visits ")),
                $"every searched decision has a block: {blocks} blocks against {heads.Count} decision lines");
            Check(blocks == mctsSeats.Sum(policy => policy.Decisions),
                $"the logged searched decisions match the policy counters: {blocks} blocks, "
                + string.Join(" + ", mctsSeats.Select(policy => policy.Decisions)) + " per seat");
            Check(heads.Count(line => line.Contains("mulligan") && line.Contains("not searched")) == 2,
                $"both mulligan decisions are logged as not searched: {heads.Count(line => line.Contains("mulligan"))} mulligan lines");
            Check(heads.Any(line => line.Contains("seat 1")) && heads.Any(line => line.Contains("seat 2")),
                "both seats have decision lines");
            Check(lines.Count(line => line.Contains("fell back")) == 0 && mctsSeats.All(policy => policy.Fallbacks == 0),
                "no search fell back to the first legal action");

            // 每个搜索块：候选行从 0 起连续编号；访问数总和 = 根访问数；选中 = 访问最多者、并列按先验高者
            // （Search.ChosenIndex 的合同，先验由候选行带出、对拍可复算）；价值都在 0..1。
            foreach (var block in SearchBlocks(lines))
            {
                string head = block[0];
                int rootVisits = int.Parse(Regex.Match(head, @"root visits (\d+)").Groups[1].Value);
                int chose = int.Parse(Regex.Match(head, @"chose #(\d+)").Groups[1].Value);
                double rootValue = double.Parse(Regex.Match(head, @"root value ([-\d.]+)").Groups[1].Value, CultureInfo.InvariantCulture);
                Check(rootValue >= 0 && rootValue <= 1, $"root value outside 0..1: {head}");
                int sum = 0, bestVisits = -1, bestIndex = -1, expectedIndex = 0, worldLines = 0;
                float bestPrior = -1f;
                foreach (string line in block.Skip(1))
                {
                    // 第 5 步的读数行（这次搜索最后一条世界记录：arch/ver/redraw/resid/short；不抽世界时 -1 和 0），
                    // 紧跟在块头后面、候选行前面，每个搜索过的决定块恰好一行。
                    if (line.StartsWith("#   world: ", StringComparison.Ordinal)) { worldLines++; continue; }
                    Match candidate = Regex.Match(line, @"^#   #(\d+) (.+)  visits (\d+)");
                    Check(candidate.Success, "a candidate line is not in the pinned format: " + line);
                    if (!candidate.Success) continue;
                    int index = int.Parse(candidate.Groups[1].Value);
                    Check(index == expectedIndex++, "candidate lines are not numbered in legal order: " + line);
                    int visits = int.Parse(candidate.Groups[3].Value);
                    sum += visits;
                    Match prior = Regex.Match(line, @" prior ([-+0-9.eE]+)");
                    Check(prior.Success, "a candidate line does not carry its prior: " + line);
                    float parsedPrior = prior.Success ? float.Parse(prior.Groups[1].Value, CultureInfo.InvariantCulture) : -1f;
                    if (visits > bestVisits || (visits == bestVisits && parsedPrior > bestPrior))
                    {
                        bestVisits = visits;
                        bestPrior = parsedPrior;
                        bestIndex = index;
                    }
                    Match value = Regex.Match(line, @" value ([-\d.]+)$");
                    if (value.Success)
                    {
                        double parsed = double.Parse(value.Groups[1].Value, CultureInfo.InvariantCulture);
                        Check(parsed >= 0 && parsed <= 1, $"candidate value outside 0..1: {line}");
                    }
                    else Check(visits == 0, "a visited candidate has no value: " + line);
                }
                Check(sum == rootVisits, $"candidate visits {sum} do not add up to the root's {rootVisits}: {head}");
                Check(worldLines == 1, $"the block carries exactly one world readout line ({worldLines}): {head}");
                if (Search.Gumbel)
                    Check(chose >= 0 && chose < expectedIndex,
                        $"the gumbel root picked candidate #{chose} of {expectedIndex} candidates: {head}");
                else
                    Check(bestIndex == chose, $"the tree chose #{chose} but the most-visited candidate with the prior tie-break is #{bestIndex}: {head}");
            }

            // 动作行 = 每个动作一行（四栏：步、回合、动作、双方可见状态）；尾行和 GameResult 一致。
            var actions = lines.Where(line => line.Length > 0 && !line.StartsWith('#')).ToList();
            Check(actions.Count == result.Actions,
                $"every action is one line: {actions.Count} lines against {result.Actions} actions");
            Check(actions.All(line => line.Split('\t').Length == 4), "an action line does not have the four pinned columns: " + actions.FirstOrDefault(line => line.Split('\t').Length != 4));
            string tail = lines.Last();
            Check(tail.StartsWith("# result: finished", StringComparison.Ordinal) && tail.Contains($"winner {result.Winner}")
                    && tail.Contains($"turns {result.Turns}, actions {result.Actions}"),
                "the footer restates the result: " + tail);

            // 同一份种子重打一遍：日志逐字节相同（日志里没有时间戳这类跑一次变一样的东西）。
            var (_, pathB, _) = LogOne(dirB, deck, 5);
            Check(File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(pathB)),
                "the same seed and policies wrote a different log the second time: " + path + " vs " + pathB);
        }
        finally
        {
            // 第二遍没写出目录时（对局中途抛了），删一个不存在的目录会盖住真正的异常；存在才删。
            if (Directory.Exists(dirA)) Directory.Delete(dirA, recursive: true);
            if (Directory.Exists(dirB)) Directory.Delete(dirB, recursive: true);
        }
        Check(result.Finished, "the logged game finished: " + result.Error);
        Console.WriteLine($"PASS game log: an mcts mirror game wrote one log per game ({result.Actions} action lines, "
            + $"{blocks} searched decisions across 2 seats, both mulligans marked not searched, no fallback);"
            + " candidate visits add up to the root's, the pick is the search's chosen index"
            + " (most-visited with ties by prior on the fallback path, the gumbel score argmax otherwise,"
            + " the visit-distribution sample only when SOLOSTONE_PICK_TEMP is on — these runs pin the default-off pick), values stay in 0..1;"
            + " every searched block carries one world readout line (step 5; -1/0 when no world is sampled);"
            + " a rerun with the same seed wrote a byte-identical file");
    }

    // 打一局 mcts 内战并把日志写进 dir：走 SeatPolicies.Log 这一回路（Program 的 --log-dir 也是这么接的）。
    // 返回对局结果、日志文件的位置和两个座位的 mcts 策略（聚合计数在它们身上）。
    private static (GameResult Result, string Path, List<MctsPolicy> Seats) LogOne(string dir, DeckList deck, int seed)
    {
        var options = CommandLine.Parse(new[] { "--policy", "mcts", "--opponent-policy", "mcts", "--model", Model(), "--mcts-simulations", "12",
            "--log-dir", dir, "--check" });
        using var seats = SeatPolicies.Open(options, "game-log-proof");
        var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
        var log = GameLog.Open(options.LogDir, $"game-{spec.Seed}-first{spec.FirstPlayer}.log", spec, seats.Description, options.Check,
            "dotnet run -c Release --project sim/league/LeagueSim.csproj -- --deck " + deck.Id + " --seed " + spec.Seed);
        seats.Log = log;
        IPolicy first = seats.Seat(1, deck, spec.Seed), second = seats.Seat(2, deck, spec.Seed);
        GameResult result = Runner.Play(spec, first, second, check: options.Check,
            traced: (game, task, step, done) => log.Action(step, game.Turn, done, game));
        log.Result(result);
        log.Save();
        return (result, log.FilePath, seats.MctsSeats.ToList());
    }

    // 决定块：从「# decision … simulations, root visits …」那行起，到下一个不是候选行的行为止。
    private static List<string[]> SearchBlocks(string[] lines)
    {
        var blocks = new List<string[]>();
        for (int i = 0; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith("# decision", StringComparison.Ordinal) || !lines[i].Contains(" simulations, root visits ")) continue;
            var block = new List<string> { lines[i] };
            for (int j = i + 1; j < lines.Length && lines[j].StartsWith("#   ", StringComparison.Ordinal); j++) block.Add(lines[j]);
            blocks.Add(block.ToArray());
        }
        return blocks;
    }

    private static void Check(bool condition, string message) => Proof.Check(condition, message);
}
