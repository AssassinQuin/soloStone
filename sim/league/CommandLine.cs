using SabberStoneCore.Enums;

namespace LeagueSim;

/// <summary>命令行参数。不带参数也能跑：野猪术内战 20 局，贪心策略。
/// 往后模拟的标签（--rollouts 配 --rollout-policy）：抽中的合格决定克隆局面往后打到终局，五格结果进样本。</summary>
public sealed class CommandLine
{
    public const string Boarlock = "db69f7397791";

    /// <summary>显式选择赛制时校验正式构筑，未指定时沿用狂野实验牌表。</summary>
    public FormatType? Format { get; private set; }
    public int Games { get; private set; } = 20;
    public int Seed { get; private set; } = 1;
    /// <summary>--parallel N：N 个 worker 并行打这轮的局（默认 1 = 串行，行为不变）。只管普通对局；--matrix 自己有 --shard。</summary>
    public int Parallel { get; private set; } = 1;
    public string Deck { get; private set; } = Boarlock;
    public string Opponent { get; private set; } = Boarlock;
    public string Policy { get; private set; } = "greedy";
    public string OpponentPolicy { get; private set; }
    public bool Check { get; private set; }
    public bool Verbose { get; private set; }
    /// <summary>逐决定写入对局日志的同回合组合探测预算。</summary>
    public int ComboBudget { get; private set; }
    public string LogDir { get; private set; }
    public bool List { get; private set; }
    public bool Describe { get; private set; }
    public List<string> Replays { get; private set; } = new();
    public string ReplayDir { get; private set; }
    public string Cards { get; private set; }
    public string ReplayReport { get; private set; }
    public bool ReplayContinue { get; private set; }
    public string RecordDir { get; private set; }
    public int First { get; private set; } = 1;
    public List<string> Matrix { get; private set; } = new();
    public string Vs { get; private set; }
    public string Shard { get; private set; }
    public string Out { get; private set; }
    public string TraceDir { get; private set; }
    public int TraceGames { get; private set; } = 3;

    // 训练那一线：--as-deck 配 --as-policy（拿着这副牌表的座位用这种策略），--labeler（在旁边标答案的老师），
    // --samples-dir 配 --sample-seats（1、2、deck、both），--policy neural 和 mcts 都要的 --model 和 --temperature；
    // --mcts-simulations 给 mcts 策略用。
    public string AsDeck { get; private set; }
    public string AsPolicy { get; private set; } = "greedy";
    public string Labeler { get; private set; }
    public string SamplesDir { get; private set; }
    public string SampleSeats { get; private set; } = "both";
    public string Model { get; private set; }
    /// <summary>座位 2 的模型（--model2）：配对 A/B 对局用（上一轮的模型对这一轮的，两个座位各一份）；
    /// 没给就是 --model 那一份（自博弈两边同一个模型）。</summary>
    public string Model2 { get; private set; }
    public double Temperature { get; private set; }
    public string DumpModel { get; private set; }
    public int DumpDecisions { get; private set; } = 200;
    public string DumpVocab { get; private set; }
    public int MctsSimulations { get; private set; }
    /// <summary>mcts 一波攒多少个叶子交一次评估（--mcts-wave）；0 = 默认 32。1 = 逐叶（第 3 步的行为，量批次用）。</summary>
    public int MctsWave { get; private set; }
    /// <summary>仅用公开版本牌表构造搜索牌池，候选不足时该次采样作废。</summary>
    public bool StrictPool { get; private set; } = true;
    /// <summary>--profile-search：打开 Search 的三处 CPU 热路径剖面累计（Task 1），汇总行多打一行 profile 读数。</summary>
    public bool ProfileSearch { get; private set; }
    /// <summary>--world-audit：每个抽世界的尝试在对局日志的决定块里多写一行账（三个区逐槽的卡牌 ID、槽数、公开扣减、候选淘汰原因）；
    /// 不给 --log-dir 时逐行打到控制台。诊断用，不改搜索。</summary>
    public bool WorldAudit { get; private set; }

    // 往后模拟的标签：--rollouts 配 --rollout-policy（只能是线策略），--rollout-every / --rollout-steps 给抽样的节奏和步数上限。
    public int Rollouts { get; private set; }            // --rollouts K：每个抽中的决定往后模拟几局；0 = 不做
    public int RolloutEvery { get; private set; } = RolloutLabel.DefaultEvery;   // --rollout-every N：一个座位的合格决定里每 N 个抽 1 个
    public int RolloutSteps { get; private set; } = RolloutLabel.DefaultSteps;   // --rollout-steps CAP：一局往后模拟的步数上限
    public string RolloutPolicy { get; private set; }    // --rollout-policy NAME：往后模拟两边的策略，只能是线策略

    // 重放记录 → 样本：--samples-from-replay 收一份记录（.json）或一个目录，--samples-out 给输出目录。
    public string SamplesFromReplay { get; private set; }
    public string SamplesOut { get; private set; }
    public PolicySettings Settings => new() { Model = Model, Temperature = Temperature, MctsSimulations = MctsSimulations, MctsWave = MctsWave };

    /// <summary>座位 2 的设置：给了 --model2 就把 Model 换成它，其余照旧（Sampling 建座位 2 的策略时用）。</summary>
    public PolicySettings Settings2 => new() { Model = Model2 ?? Model, Temperature = Temperature, MctsSimulations = MctsSimulations, MctsWave = MctsWave };

    public static CommandLine Parse(string[] args)
    {
        var options = new CommandLine();
        for (int i = 0; i < args.Length; i++)
        {
            string Next()
            {
                if (i + 1 >= args.Length) throw new ArgumentException("option " + args[i] + " needs a value");
                return args[++i];
            }
            switch (args[i])
            {
                case "--games": options.Games = int.Parse(Next()); break;
                case "--seed": options.Seed = int.Parse(Next()); break;
                case "--parallel": options.Parallel = int.Parse(Next()); break;
                case "--deck": options.Deck = Next(); break;
                case "--opponent": options.Opponent = Next(); break;
                case "--policy": options.Policy = Next(); break;
                case "--opponent-policy": options.OpponentPolicy = Next(); break;
                case "--check": options.Check = true; break;
                case "--verbose": options.Verbose = true; break;
                case "--combo-budget": options.ComboBudget = int.Parse(Next()); break;
                case "--log-dir": options.LogDir = Next(); break;
                case "--format":
                    options.Format = Next() switch {
                        "standard" => FormatType.FT_STANDARD, "wild" => FormatType.FT_WILD,
                        _ => throw new ArgumentException("--format expects standard or wild")
                    };
                    break;
                case "--list": options.List = true; break;
                case "--describe": options.Describe = true; break;
                case "--replay": options.Replays.Add(Next()); break;
                case "--replay-dir": options.ReplayDir = Next(); break;
                case "--cards": options.Cards = Next(); break;
                case "--replay-report": options.ReplayReport = Next(); break;
                case "--replay-continue": options.ReplayContinue = true; break;
                case "--record-dir": options.RecordDir = Next(); break;
                case "--first": options.First = int.Parse(Next()); break;
                case "--matrix": options.Matrix.Add(Next()); break;
                case "--vs": options.Vs = Next(); break;
                case "--shard": options.Shard = Next(); break;
                case "--out": options.Out = Next(); break;
                case "--trace-dir": options.TraceDir = Next(); break;
                case "--trace-games": options.TraceGames = int.Parse(Next()); break;
                case "--as-deck": options.AsDeck = Next(); break;
                case "--as-policy": options.AsPolicy = Next(); break;
                case "--labeler": options.Labeler = Next(); break;
                case "--samples-dir": options.SamplesDir = Next(); break;
                case "--sample-seats": options.SampleSeats = Next(); break;
                case "--samples-from-replay": options.SamplesFromReplay = Next(); break;
                case "--samples-out": options.SamplesOut = Next(); break;
                case "--model": options.Model = Next(); break;
                case "--model2": options.Model2 = Next(); break;
                case "--temperature": options.Temperature = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
                case "--mcts-simulations": options.MctsSimulations = int.Parse(Next()); break;
                case "--allow-private-pool": options.StrictPool = false; break;
                case "--strict-pool": options.StrictPool = true; break;
                case "--mcts-wave": options.MctsWave = int.Parse(Next()); break;
                case "--profile-search": options.ProfileSearch = true; break;
                case "--world-audit": options.WorldAudit = true; break;
                case "--rollouts": options.Rollouts = int.Parse(Next()); break;
                case "--rollout-every": options.RolloutEvery = int.Parse(Next()); break;
                case "--rollout-steps": options.RolloutSteps = int.Parse(Next()); break;
                case "--rollout-policy": options.RolloutPolicy = Next(); break;
                case "--dump-model": options.DumpModel = Next(); break;
                case "--dump-decisions": options.DumpDecisions = int.Parse(Next()); break;
                case "--dump-vocab": options.DumpVocab = Next(); break;
                default: throw new ArgumentException("unknown option " + args[i]);
            }
        }
        if (options.First != 1 && options.First != 2) throw new ArgumentException("--first is 1 or 2");
        if (options.Parallel < 1) throw new ArgumentException("--parallel is 1 (serial, unchanged) or the number of workers");
        if (options.ComboBudget < 0 || options.ComboBudget > 0 && (options.LogDir == null || options.RecordDir != null))
            throw new ArgumentException("--combo-budget needs a nonnegative budget and --log-dir without --record-dir");
        if (options.MctsWave < 0) throw new ArgumentException("--mcts-wave is 0 (the default) or the number of leaves per batch");
        if (options.Rollouts < 0) throw new ArgumentException("--rollouts is 0 (off) or the number of roll-forward games per drawn decision");
        if (options.RolloutEvery < 1) throw new ArgumentException("--rollout-every draws 1 decision in N, N is 1 or more");
        if (options.RolloutSteps < 1) throw new ArgumentException("--rollout-steps caps the steps of a roll-forward game, 1 or more");
        if (options.Rollouts > 0 && options.RolloutPolicy == null)
            throw new ArgumentException("--rollouts needs --rollout-policy (a line policy such as line-boarlock)");
        if (options.RolloutPolicy != null && !options.RolloutPolicy.StartsWith("line-"))
            throw new ArgumentException("the roll-forward labels are played by a line policy (--rollout-policy line-…); greedy, random, neural and mcts never play them");
        return options;
    }
}
