using System.Diagnostics;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace LeagueSim;

/// <summary>往后模拟一局的结局，按结局和结束时轮到谁分。终结：对局结束时轮到我出牌、赢的是我；
/// 威胁：轮到对方出牌、赢的是对方；都不是：其余打完了的（我自己回合里死掉——卖血、疲劳——在这一格，它不是对手的威胁）。
/// 没打完的（到步数上限）和崩了的（抛了异常）不在三格之内，各自计数。</summary>
public enum RolloutOutcome { Finish, Threat, Other }

/// <summary>一次往后模拟的分格：K 局里终结、威胁、其余、崩了、没打完的各几局，五格加起来永远等于 K。
/// 崩了的加没打完的超过 K 的一半，这个标签整个作废（<see cref="Valid"/>）。</summary>
public sealed class RolloutLabel
{
    public const int DefaultK = 16, DefaultEvery = 64, DefaultSteps = 400;
    public int K, Finish, Threat, Crash, Unfinished;
    /// <summary>这一组往后模拟的墙钟毫秒；只用来累文件尾的 label ms。</summary>
    public long Ms;
    /// <summary>打完的前推局数，含终结、威胁及其他结局。</summary>
    public int Completed => K - Crash - Unfinished;
    public int Other => Completed - Finish - Threat;
    /// <summary>崩了的和没打完的合起来没超过一半，标签可信。</summary>
    public bool Valid => IsValid(K, Completed);
    /// <summary>至少打完一局，且打完的局数不少于失败的局数时，标签有效。</summary>
    internal static bool IsValid(int attempted, int completed) => completed > 0 && completed >= attempted - completed;
    /// <summary>终结：对局结束时轮到我出牌、赢的是我；威胁：轮到对方出牌、赢的是对方；其余打完了的都是 Other（赢家 0 一样）。</summary>
    public static RolloutOutcome Classify(int winner, int turnSeat, int mySeat)
    {
        if (winner == mySeat && turnSeat == mySeat) return RolloutOutcome.Finish;
        int other = LeagueInvariants.Other(mySeat);
        if (winner == other && turnSeat == other) return RolloutOutcome.Threat;
        return RolloutOutcome.Other;
    }
    public override string ToString()
    {
        string counts = $"{Finish}/{Threat}/{Other}/{Crash}/{Unfinished} of {K}";
        return Valid
            ? FormattableString.Invariant($"{counts}; completed {Completed}; finish={(double)Finish / Completed:G4} threat={(double)Threat / Completed:G4}")
            : $"{counts}; completed {Completed}; void";
    }
}

/// <summary>
/// 往后模拟的标注器（第 6 步）：拿一个局面，在它的副本上打 K 局，按结局分格（<see cref="RolloutLabel"/>）。
/// 标注只在副本上跑：写进样本的输入仍是原局面编的、看不见暗牌的那一份。随机数由（这局的种子、这是第几个决定、
/// 第几局）派生（<see cref="DerivedSeed"/>），同一个样本文件重跑得到同样的标签（种子是每副牌表的一次洗牌）。
/// 标注策略只能是线策略（名字以 line- 开头，自带贪心兜底）：贪心和随机不参与往后模拟，网络和搜索也不进来。
/// </summary>
public sealed class RolloutLabeler
{
    private readonly Func<int, IPolicy> _factory;
    private readonly int _k, _stepCap;

    /// <summary>按名字建标注策略（<see cref="Policies.Create"/>，名字不在表里会抛）。</summary>
    public RolloutLabeler(string policyKind, int k = RolloutLabel.DefaultK, int stepCap = RolloutLabel.DefaultSteps, PolicySettings settings = null)
        : this(seed => Policies.Create(policyKind, seed, settings), k, stepCap) { }

    public RolloutLabeler(Func<int, IPolicy> factory, int k = RolloutLabel.DefaultK, int stepCap = RolloutLabel.DefaultSteps)
    {
        if (k <= 0) throw new ArgumentOutOfRangeException(nameof(k), k, "every labelled decision needs at least one rollout");
        if (stepCap <= 0) throw new ArgumentOutOfRangeException(nameof(stepCap), stepCap, "a rollout needs a positive step cap");
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _k = k;
        _stepCap = stepCap;
    }

    /// <summary>到今为止往后模拟过的局数，其中崩了的、没打完的各几局（汇总行用）。</summary>
    public long Rollouts { get; private set; }
    public long Crashed { get; private set; }
    public long Unfinished { get; private set; }

    /// <summary>第一次崩的那一局的原因（Runner 写的 Error：异常名、步号、调用栈），没崩是 null。</summary>
    public string FirstCrash { get; private set; }

    /// <summary>往后模拟的随机数：和搜索派生种子同一种乘法（Search.cs 的 _seedBase * 6364136223846793005L + simIndex * …）。</summary>
    public static long DerivedSeed(int seed, int decision, int rollout) =>
        unchecked((long)seed * 6364136223846793005L + (long)decision * 1442695040888963407L + (long)rollout * 2870177450012600261L);

    /// <summary>在当前局面的副本上往后打 K 局。decision 是这一局里这是第几个决定（任何确定的数都行），和种子一起定随机数。</summary>
    public RolloutLabel Label(Game game, Controller me, int decision)
    {
        int seat = me.PlayerId, seed = (int)game.Seed;
        var watch = Stopwatch.StartNew();
        var label = new RolloutLabel { K = _k };
        for (int k = 0; k < _k; k++)
        {
            try
            {
                // 被标注的那一步也由标签策略在副本里重新走：标签说的是「这个局面」，不是「这一步之后」。
                Game clone = game.CloneForSimulation(DerivedSeed(seed, decision, k));
                // 两边都是新建的标签策略：线策略带着上一局的状态，副本里不能用外面那个。
                IPolicy policy1 = _factory(unchecked(seed * 7919 + decision * 104729 + k * 2 + 1));
                IPolicy policy2 = _factory(unchecked(seed * 7919 + decision * 104729 + k * 2 + 2));
                GameResult result = Runner.Play(clone, policy1, policy2, maxActions: _stepCap);
                if (result.Crashed)
                {
                    label.Crash++;
                    FirstCrash ??= result.Error;
                }
                else if (!result.Finished) label.Unfinished++;
                else if (RolloutLabel.Classify(result.Winner, clone.CurrentPlayer.PlayerId, seat) == RolloutOutcome.Finish) label.Finish++;
                else if (RolloutLabel.Classify(result.Winner, clone.CurrentPlayer.PlayerId, seat) == RolloutOutcome.Threat) label.Threat++;
            }
            catch (Exception error)
            {
                // 克隆本身抛了也算崩：每一局都归到一格，五格加起来永远等于 K。
                label.Crash++;
                FirstCrash ??= $"{error.GetType().Name}: {error.Message}";
            }
        }
        watch.Stop();
        label.Ms = watch.ElapsedMilliseconds;
        Rollouts += _k;
        Crashed += label.Crash;
        Unfinished += label.Unfinished;
        return label;
    }
}
