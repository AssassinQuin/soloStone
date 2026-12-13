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
                default: throw new ArgumentException("unknown option " + args[i]);
            }
        }
        if (options.First != 1 && options.First != 2) throw new ArgumentException("--first is 1 or 2");
        return options;
    }
}
