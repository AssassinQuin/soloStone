namespace LeagueSim;

/// <summary>命令行参数。不带参数也能跑：野猪术内战 20 局，贪心策略。</summary>
public sealed class CommandLine
{
    public const string Boarlock = "db69f7397791";

    public int Games { get; private set; } = 20;
    public int Seed { get; private set; } = 1;
    public string Deck { get; private set; } = Boarlock;
    public string Opponent { get; private set; } = Boarlock;
    public string Policy { get; private set; } = "greedy";
    public string OpponentPolicy { get; private set; }
    public bool Check { get; private set; }
    public bool Verbose { get; private set; }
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
    public double Temperature { get; private set; }
    public string DumpModel { get; private set; }
    public int DumpDecisions { get; private set; } = 200;
    public string DumpVocab { get; private set; }
    public int MctsSimulations { get; private set; }
    /// <summary>mcts 一波攒多少个叶子交一次评估（--mcts-wave）；0 = 默认 32。1 = 逐叶（第 3 步的行为，量批次用）。</summary>
    public int MctsWave { get; private set; }

    // 重放记录 → 样本：--samples-from-replay 收一份记录（.json）或一个目录，--samples-out 给输出目录。
    public string SamplesFromReplay { get; private set; }
    public string SamplesOut { get; private set; }
    public PolicySettings Settings => new() { Model = Model, Temperature = Temperature, MctsSimulations = MctsSimulations, MctsWave = MctsWave };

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
                case "--deck": options.Deck = Next(); break;
                case "--opponent": options.Opponent = Next(); break;
                case "--policy": options.Policy = Next(); break;
                case "--opponent-policy": options.OpponentPolicy = Next(); break;
                case "--check": options.Check = true; break;
                case "--verbose": options.Verbose = true; break;
                case "--log-dir": options.LogDir = Next(); break;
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
                case "--temperature": options.Temperature = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
                case "--mcts-simulations": options.MctsSimulations = int.Parse(Next()); break;
                case "--mcts-wave": options.MctsWave = int.Parse(Next()); break;
                case "--dump-model": options.DumpModel = Next(); break;
                case "--dump-decisions": options.DumpDecisions = int.Parse(Next()); break;
                case "--dump-vocab": options.DumpVocab = Next(); break;
                default: throw new ArgumentException("unknown option " + args[i]);
            }
        }
        if (options.First != 1 && options.First != 2) throw new ArgumentException("--first is 1 or 2");
        if (options.MctsWave < 0) throw new ArgumentException("--mcts-wave is 0 (the default) or the number of leaves per batch");
        return options;
    }
}
