using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// mcts 自博弈退化的金丝雀。SelectForSlot 修好之前，「动作数 > 模拟数」时每个根子恰好一次首访、q 全 0 分不开，
// 访问并列按清单序裁决就永远选中 0 号的 END_TURN，整局退化成抽牌比疲劳。修复后的两条裁决（ChosenIndex／
// SelectForSlot）：访问并列取先验高者、再同取清单靠前；q 只认真值，没有真值的子按 FPU 用父均值起底。
// round-6 Gumbel 根目标（缺省开）把退化又多挡了一层：8 模拟下根先按 Gumbel-top-k 选候选集再 halving，
// 终选 argmax σ(logit+g+c_visit·completedQ)——END_TURN 不再靠清单序通吃。金丝雀钉行为面：mcts
// （tiny-evaluator，8 模拟，速度优先；不抽世界——退化在根选择上，与装世界无关）一边对贪心一边打野猪术镜像，
// 数它普通决定里的动作混合：对局要打完、打牌要出现过、END_TURN 占比要明显低于 1——退化形态接近 1.0，
// 健康形态低得多；阈值钉在实测值之上留足余量（Simulations=8 与 0.5 上限维持原值不改：Gumbel 在 8 模拟下正是
// 强项，健康形态只会更低，实测值出来后才谈重钉）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class MctsCanaryProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int Simulations = 8;
    private const int Games = 2;
    // 修复后两局镜像的实测：几十个普通决定里 END_TURN 一次都没出现（占比 0.000，见断言消息里的实测行）；
    // 退化形态近 1.0，0.5 的上限对抖动留足余量、对退化仍一票否决。
    private const double EndTurnRatioLimit = 0.5;

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string Root() => Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));

    private static string Model() => Path.Combine(Root(), "tests", "league-tools", "data", "tiny-evaluator.onnx");

    // 包着 mcts 的计数壳：普通决定（换牌、唯一合法动作不算——与 MctsPolicy.Decisions 同一口径）在委托之前记窗口、
    // 之后按选中的任务类型计数。趁状态没动先判换牌，和 SearchInvariantsProof 的 Capture 同一顺序。
    private sealed class Counting : IPolicy
    {
        private readonly MctsPolicy _inner;
        public int Decisions, EndTurns, Plays, Attacks, Powers, Others;
        public string Name => _inner.Name;
        public Counting(MctsPolicy inner) => _inner = inner;
        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            bool normal = player.Choice?.ChoiceType != ChoiceType.MULLIGAN && legal.Count > 1;
            PlayerTask task = _inner.Choose(game, player, legal);
            if (!normal) return task;
            Decisions++;
            switch (task)
            {
                case EndTurnTask _: EndTurns++; break;
                case PlayCardTask _: Plays++; break;
                case MinionAttackTask _:
                case HeroAttackTask _: Attacks++; break;
                case HeroPowerTask _: Powers++; break;
                default: Others++; break;
            }
            return task;
        }
    }

    [GroupProof("league-mcts-canary")]
    internal static void Run()
    {
        string meta = DeckList.FindFile(MetaFile);
        Archetypes.Load(meta);   // 评估器构造时对卡牌/原型词表，原型表不装就是 0 个、直接报错
        var deck = DeckList.FromMetaFile(meta, CommandLine.Boarlock);
        Check(deck.Cards.Count == 30, $"the Boarlock deck list holds {deck.Cards.Count} cards");
        string model = Model();
        Check(File.Exists(model), "the tiny evaluator fixture is in the tree (" + model + ")");

        int endTurns = 0, plays = 0, attacks = 0, powers = 0, others = 0, decisions = 0, turns = 0;
        using (var evaluator = new OnnxEvaluator(model))
        {
            for (int game = 0; game < Games; game++)
            {
                int seed = 71001 + game;
                var mcts = new MctsPolicy(evaluator, seed * 7919 + 1, Simulations) { WaveSize = Simulations };
                var seat = new Counting(mcts);
                GameResult result = Runner.Play(new GameSpec(deck, deck, seed, game % 2 + 1),
                    seat, new GreedyPolicy(seed * 7919 + 2));
                Check(result.Finished,
                    $"seed {seed}: the mirror game finishes ({(result.Finished ? $"{result.Turns} turns, winner {result.Winner}" : "NOT FINISHED: " + result.Error)})");
                Check(mcts.Fallbacks == 0,
                    $"seed {seed}: no decision falls back to the first legal action ({mcts.Fallbacks}; a fallback lands on END_TURN and poisons the ratio)");
                Check(seat.Decisions == mcts.Decisions && seat.Decisions > 0,
                    $"seed {seed}: the counting window matches the searched decisions ({seat.Decisions} of {mcts.Decisions})");
                endTurns += seat.EndTurns; plays += seat.Plays; attacks += seat.Attacks;
                powers += seat.Powers; others += seat.Others; decisions += seat.Decisions; turns += result.Turns;
            }
        }

        double ratio = decisions > 0 ? (double)endTurns / decisions : 1.0;
        Check(decisions > 0, $"the mirror games left {decisions} normal decisions on the mcts seat");
        Check(plays > 0,
            $"the mcts seat played at least one card ({plays} plays, {attacks} attacks, {powers} hero powers, {others} other choices)");
        Check(ratio < EndTurnRatioLimit,
            $"the mcts seat chose END_TURN on {endTurns} of {decisions} normal decisions ({ratio:F3} measured; the all-END_TURN flywheel sits near 1.0), below {EndTurnRatioLimit}");
        Console.WriteLine($"PASS league mcts canary: {Games} Boarlock mirror games against greedy ({turns} turns finished),"
            + $" the mcts seat searched {decisions} normal decisions with no fallback and its action mix was"
            + $" {plays} plays, {attacks} attacks, {powers} hero powers, {others} other choices, {endTurns} END_TURN"
            + $" (ratio {ratio:F3} < {EndTurnRatioLimit})");
    }
}
