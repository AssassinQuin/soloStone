using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// 网络策略：把局面编成行（<see cref="Observation"/>），交给 <see cref="OnnxEvaluator"/> 一次推理，给每个合法动作打分，
/// 取最高的那个（带温度时按分数加权抽）。换牌看模型给手牌每一行的「留」。13 个输入张量的打包和输出的解读都在
/// 评估器里（<see cref="OnnxEvaluator"/>），这一层只管决定：挑动作、换牌、拒答、护栏。每个决定批为一；搜索要批时
/// 拿同一个 <see cref="IEvaluator"/> 自己攒批。
/// <para>模型的输入（格式 3）：状态张量 card、card2、deck、kind 是整数 [批, 171]，num、valid 是单精度 [批, 171]
/// 和 [批, 171, 16]；动作单独成张量 a_card、a_card2 [批, 512]、a_num [批, 512, 16]、a_valid 和 is_action [批, 512]；
/// 卡组画像 deck_num [批, 9, 52]、deck_valid [批, 9]。输出按模型元数据的 outputs：只有训了的头导出——v1 是
/// logits/value/keep，v2 是全部八个；route 的宽是元数据 route_classes（今天 4），keep 恒按 10（手牌行数）读。
/// 模型没有策略头（V 模型只装价值）时不挑动作，走下面的第四种拒答。</para>
/// <para>模型自带的词表在装载时核对（<see cref="OnnxEvaluator.Session"/>：元数据的 card_vocab、arch_vocab 和引擎的卡表、
/// 原型表一张一张对，deck_profile_len 对画像长度，对不上抛 <see cref="InvalidOperationException"/> 并说出第一处不同的
/// 位置；旧模型没有元数据，按空词表处理，同样报错——这是有意的）。</para>
/// <para>四种情况不硬答，退回合法清单的第一项并记一次（<see cref="Fallbacks"/>；退回不再是贪心——网络策略里不留第二种
/// 策略）：输入里有训练时没见过的卡而 <see cref="RefuseUnseenCards"/> 开着（默认开；关掉照常评估）；模型没有策略头
/// （V 模型；只在进程里第一次说一次为什么）；换牌合成不出「留」的决定、连「全留」都合成不出（换牌头没有或模型点的
/// 几张合成不出时先退「全留」——选项数最多的那个 ChooseTask）；没有可答的合法动作。动作多过 512 不在这一列：观察只编进
/// 前一段并记诊断位，决定照答。</para>
/// <para>一个回合里同一种动作至多挑 <see cref="RepeatLimit"/> 次（<see cref="Guarded"/> 记它起作用的次数；拿和记走
/// <see cref="RepeatGuard"/>，限的次数从这里的常量收进去）。学来的循环没有「该停了」这一步。</para>
/// </summary>
/// <summary>网络策略这一次没有按策略头挑动作的原因（advise 的 refusal 行按名字读：unseen / no-policy-head / keep-all / no-actions / padding）。</summary>
public enum FallbackKind
{
    /// <summary>按策略头挑了。</summary>
    None,
    /// <summary>输入里有训练时没见过的卡，拒答开关开着。</summary>
    Unseen,
    /// <summary>模型没有策略头。</summary>
    NoPolicyHead,
    /// <summary>换牌合不成「留」的决定，全留。</summary>
    KeepAll,
    /// <summary>没有可答的合法动作。</summary>
    NoActions,
    /// <summary>全部真行动作的分数都在掩码线上（≤ −1e9），落到下标 0。</summary>
    Padding,
}

public sealed class NeuralPolicy : IValuePolicy
{
    /// <summary>状态张量的行数（<see cref="Observation.MaxRows"/> 的别名，对拍的 dump 和 proof 用它点名这一段）。</summary>
    public const int Rows = Observation.MaxRows;
    /// <summary>动作张量的行数（合法动作更多时观察只编进这么多，多出的截断只记诊断位，不退回）。</summary>
    public const int ActionRows = Observation.MaxActions;

    /// <summary>开着（默认）：模型报的「没见过的卡」不是 0 的决定照旧退回第一项并计数；关掉照常评估（给实验用）。</summary>
    public static bool RefuseUnseenCards { get; set; } = true;

    private readonly IEvaluator _evaluator;
    private readonly Random _random;
    private readonly double _temperature;
    /// <summary>最近一次推理实际打包的 deck_num/deck_valid（9 × 52、9）：--dump-model 把它们带进对拍 JSON——
    /// 模型的分数是喂了这两张算出来的，torch 那边重算要同一批输入；dump 里不带或带全 0 对拍必红。
    /// 打包用 <see cref="OnnxEvaluator.PackDecks"/>（评估器喂网络的同一份排法），两边不会漂。</summary>
    public float[] LastDeckNum { get; } = new float[(Observation.MaxCandidates + 1) * Observation.ProfileLen];
    public float[] LastDeckValid { get; } = new float[Observation.MaxCandidates + 1];

    /// <summary>这个策略的模型评估器（输出的清单、route 的宽、头集名字都在上面；--dump-model 按它决定 dump 哪些输出）。</summary>
    public OnnxEvaluator Evaluator => (OnnxEvaluator)_evaluator;

    public string Name => "neural";

    /// <summary>退回第一项的次数；<see cref="Decisions"/> 是做过的决定数。</summary>
    public int Fallbacks { get; private set; }
    public int Decisions { get; private set; }
    /// <summary>观察的动作段被截断（合法动作多过 <see cref="ActionRows"/>）的决定数。</summary>
    public int OverflowDecisions { get; private set; }
    /// <summary>上一个决定是不是退回了第一项。</summary>
    public bool LastWasFallback { get; private set; }
    /// <summary>上一次输入被截断时的具体原因；没有截断则为 None。截断是诊断，不改变决定（动作的截断不退回）。</summary>
    public ObservationOverflow LastOverflowReasons { get; private set; }
    public float LastValue { get; private set; } = float.NaN;
    /// <summary>上一次决定没有按策略头挑的原因（<see cref="FallbackKind"/>）；全留和填充不计 <see cref="Fallbacks"/>，但这里照记。</summary>
    public FallbackKind LastFallbackKind { get; private set; }
    /// <summary>全部真行动作的分数都在掩码线上、落到下标 0 的决定数（③类填充：动作空间的索引没给信息，引擎替它挑了第一个）。</summary>
    public int PaddingPicks { get; private set; }

    /// <summary>每答一个决定调用一次：编好的观察和评估器这次的完整输出。在拒答检查之前调——拒答的决定也喂过对拍
    /// （--dump-model）。</summary>
    public Action<Observation, EvaluatorResult> OnOutput { get; set; }

    /// <summary>一个回合里同一种动作（同一种类、同一张牌、同一个目标，是一个选择的话再加上选的是哪几张）至多给网络挑这么多次。
    /// <para>线策略的循环靠一个编码里没有的计数知道什么时候停（这一回合转了几轮），学它的网络不知道：自己打的时候实测过
    /// 几千局里每十局有约一局一个回合超过 300 个动作，最后一步都是激活恩佐斯或者在它的选择里挑。过了这个数，这一种动作这一回合不再给它挑；
    /// 剩下的一个不剩时照原样给。和贪心策略的「重复可打的牌」是同一条规则：策略要有防空转的护栏（拿和记在 <see cref="RepeatGuard"/>，
    /// 这里的常量只是把数字递给它）。</para></summary>
    public const int RepeatLimit = 24;
    private readonly Dictionary<string, int> _repeats = new(StringComparer.Ordinal);
    private Game _game;
    private int _turn = -1;

    /// <summary>护栏起作用的决定数（那一次有动作因为这一回合做得太多被拿走了）。</summary>
    public int Guarded { get; private set; }

    /// <summary>整个进程里的合计（矩阵的一份是一个进程，策略一局一局地建，只能记在这儿；--parallel 的 worker 并发加，用 Interlocked）：决定数、退回第一项的次数、护栏起作用的决定数、动作段被截断的决定数。</summary>
    public static int AllDecisions, AllFallbacks, AllGuarded, AllOverflowDecisions;

    private static int _noLogitsSaid;   // 「模型没有策略头」只说一次（V 模型的每个决定都退回，不能每个决定吵一行）；0/1，Interlocked 换它

    /// <summary>一轮跑完以后的一行：网络策略决定了多少次、多少次退回了第一项、多少次护栏拿走了动作、多少次动作被截断。没用网络策略时是空串。</summary>
    public static string Summary() => AllDecisions == 0 ? ""
        : $"neural policy: {AllDecisions} decisions, {AllFallbacks} fell back to the first legal action, {AllGuarded} lost an action to the repeat guard ({RepeatLimit} of one action a turn), {AllOverflowDecisions} had more than {ActionRows} legal actions (truncated, not refused)";

    public NeuralPolicy(string model, int seed, double temperature = 0)
    {
        if (model == null) throw new ArgumentException("the neural policy needs a model file (--model)", nameof(model));
        _evaluator = new OnnxEvaluator(model);
        _random = new Random(seed);
        _temperature = temperature;
    }

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        Decisions++;
        Interlocked.Increment(ref AllDecisions);
        LastValue = float.NaN;
        LastWasFallback = false;
        LastFallbackKind = FallbackKind.None;
        LastOverflowReasons = ObservationOverflow.None;
        IReadOnlyList<PlayerTask> allowed = player.Choice?.ChoiceType == ChoiceType.MULLIGAN ? legal : Allowed(game, legal);
        Observation observation = Observation.Build(game, player, allowed);
        LastOverflowReasons = observation.OverflowReasons;
        if (observation.Overflow) { OverflowDecisions++; Interlocked.Increment(ref AllOverflowDecisions); }
        OnnxEvaluator.PackDecks(observation, LastDeckNum, 0, LastDeckValid, 0);
        EvaluatorResult result = _evaluator.Evaluate(new[] { observation })[0];
        OnOutput?.Invoke(observation, result);
        if (RefuseUnseenCards && result.Unseen != 0) return Fallback(game, player, allowed, FallbackKind.Unseen);
        LastValue = result.Value;
        if (observation.Mulligan)
        {
            // 模型没有换牌头（V 模型）时不合成「留」，直接退「全留」；连「全留」都合成不出才记退回。
            PlayerTask kept = result.HasKeep ? Keep(observation, result.Keep, legal) : null;
            if (kept != null) return kept;
            PlayerTask all = KeepAll(legal);
            if (all != null) { LastFallbackKind = FallbackKind.KeepAll; return all; }
            return Fallback(game, player, legal, FallbackKind.KeepAll);
        }
        if (!result.HasLogits)
        {
            // 模型没有策略头（V 模型只装价值）：不挑动作，退回合法清单第一项——四种拒答的第四种，为什么只说一次。
            if (Interlocked.CompareExchange(ref _noLogitsSaid, 1, 0) == 0)
                Console.WriteLine("neural policy: the model has no logits head (a value-only model);"
                    + " every action decision falls back to the first legal action");
            return Fallback(game, player, allowed, FallbackKind.NoPolicyHead);
        }
        int count = Math.Min(observation.ActionCount, result.Logits.Length);
        if (count == 0) return Fallback(game, player, allowed, FallbackKind.NoActions);
        int best = Pick(result.Logits, count);
        if (AllMasked(result.Logits, count))
        {
            // 全部分数都在掩码线上：下标 0 是引擎落下去的，不是网络的判断（③类填充，只计数不退回）。
            PaddingPicks++;
            LastFallbackKind = FallbackKind.Padding;
        }
        PlayerTask chosen = allowed[best];
        RepeatGuard.Count(game, chosen, _repeats);
        return chosen;
    }

    /// <summary>真行动作的分数全在掩码线上（≤ −1e9）：策略头没给任何信息。军师（Advise）按同一条判据报「填充」。</summary>
    internal static bool AllMasked(float[] logits, int count)
    {
        for (int i = 0; i < count; i++)
            if (!(logits[i] <= -1e9f) && !float.IsNaN(logits[i])) return false;
        return true;
    }

    // 分数最高的一条（带温度时按分数加权抽，温度是相对第一行的指数）。
    private int Pick(float[] logits, int count)
    {
        int best = 0;
        if (_temperature <= 0)
        {
            for (int i = 1; i < count; i++)
                if (logits[i] > logits[best]) best = i;
        }
        else
        {
            double total = 0;
            var weights = new double[count];
            for (int i = 0; i < count; i++)
            {
                weights[i] = Math.Exp((logits[i] - logits[0]) / _temperature);
                total += weights[i];
            }
            double pick = _random.NextDouble() * total;
            for (int i = 0; i < count; i++)
            {
                best = i;
                pick -= weights[i];
                if (pick <= 0) break;
            }
        }
        return best;
    }

    // 护栏：这一回合做得太多的那几种动作先拿走（RepeatGuard.Filter；表按回合清，游戏或回合变了先清）。
    // 留下的一个不剩（挂着的选择只剩这几个选项）就照原样给，也不算护栏起作用。
    private IReadOnlyList<PlayerTask> Allowed(Game game, IReadOnlyList<PlayerTask> legal)
    {
        if (!ReferenceEquals(game, _game) || game.Turn != _turn)
        {
            _game = game;
            _turn = game.Turn;
            _repeats.Clear();
        }
        IReadOnlyList<PlayerTask> kept = RepeatGuard.Filter(game, legal, _repeats, RepeatLimit, out bool dropped);
        if (dropped) { Guarded++; Interlocked.Increment(ref AllGuarded); }
        return kept;
    }

    // 不硬答的退回：取合法清单的第一项（不再退回贪心），照旧计数；换牌之外的决定照旧给护栏记一笔。kind 记在
    // LastFallbackKind 上（日志和 advise 按它报原因）。
    private PlayerTask Fallback(Game game, Controller player, IReadOnlyList<PlayerTask> legal, FallbackKind kind)
    {
        Fallbacks++;
        Interlocked.Increment(ref AllFallbacks);
        LastWasFallback = true;
        LastFallbackKind = kind;
        if (legal.Count == 0) return null;
        PlayerTask task = legal[0];
        if (player.Choice?.ChoiceType != ChoiceType.MULLIGAN) RepeatGuard.Count(game, task, _repeats);
        return task;
    }

    // 换牌：模型说留的手牌各行，合成「留下哪几张」的一个合法决定（模型没有换牌头时到不了这里，直接退「全留」）。
    private static PlayerTask Keep(Observation observation, float[] keep, IReadOnlyList<PlayerTask> legal)
    {
        var held = new List<int>();
        for (int row = 0; row < observation.HandIds.Length && row < keep.Length; row++)
            if (keep[row] > 0) held.Add(observation.HandIds[row]);
        held.Sort();
        foreach (PlayerTask task in legal)
            if (task is ChooseTask pick && pick.Choices.OrderBy(id => id).SequenceEqual(held)) return task;
        return null;
    }

    // 换牌合成不出模型点的「留」时退「全留」：选项数最多的那个 ChooseTask（MctsPolicy 的换牌兜底同一条）。
    private static PlayerTask KeepAll(IReadOnlyList<PlayerTask> legal) =>
        legal.OfType<ChooseTask>().OrderByDescending(task => task.Choices.Count).FirstOrDefault();
}
