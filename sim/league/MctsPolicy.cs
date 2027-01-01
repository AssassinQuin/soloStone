using System.Diagnostics;
using System.Text;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// mcts 策略：蒙特卡洛树搜索的驱动器和读数壳（value-network V2 第 3 步；抽世界见 V2 第 5 步）。搜索本体在
/// <see cref="Search"/>——策略头给叶子的先验、价值头在叶子上截断、终局用真实结果，没有 rollout，也不引用贪心或
/// 随机策略（设计表 docs/superpowers/specs 下的 value-network-v2-revision-design 的 §8）。
/// <para>每个可搜索的决定建一个 <see cref="Search"/>：评估器从构造进来（<c>--model</c> 的 ONNX 模型），
/// 模拟数 <see cref="Simulations"/>、探索常数 <see cref="Exploration"/> 照旧可调。严格模式由 <see cref="StrictPool"/> 开启公开采样。
/// 兼容模式在提供 <see cref="TheirTrueList"/> 时抽样，未提供时直接在副本中搜索。
/// 每个决定的搜索种子是 <see cref="DecisionSeed"/>（座位种子掺决定号）：Gumbel 噪声、根噪声和终选抽签每决定一份，
/// 同一局里形状相同的两个根不再吃同一份噪声。
/// 换牌走评估器的换牌头（合不成「留下哪几张」就全留，照 NeuralPolicy 的换牌路子），不搜索、不退回；唯一合法动作
/// 直答；其余决定先过回合内的重复护栏（<see cref="RepeatGuard"/>，自己的计数表，换了局或回合先清——和 NeuralPolicy
/// 同一条规则），过滤后的清单进搜索。终选温度的局数窗口（SOLOSTONE_PICK_TEMP_MOVES，缺省关）由这里数好
/// 每局的第几个可搜索决定传给搜索（<see cref="Search.PickTempMoveIndex"/>）。</para>
/// <para>兜底（§8）：一个模拟都没完成（全部拒答、全部作废、全部死路或截断）按原因分别报告；搜索没有产出记
/// <c>"the search produced nothing"</c>；默认取合法清单第一项，启用安全选择时按公开伤害挑选，均计一次回退（<see cref="Fallbacks"/>）。
/// 读数（LastVisitCounts 等）全部保留，对局日志（SeatPolicies.LoggedPolicy）和汇总行照旧读；访问数和价值摆在
/// 传入的合法清单上——护栏拿走过的动作是 0（按任务对回原清单的下标）。搜索自博弈的样本答案也从这三个读数出
/// （SeatPolicies 的搜索座位按 AnswerSource.Search 拿住这个实例）：普通决定是 <see cref="LastImprovedCounts"/>
/// （Gumbel 根目标的改进策略量化计数，样本写 -2；原始访问数在 <see cref="LastVisitCounts"/>，对局日志读），
/// 换牌是 <see cref="LastChosen"/> 指的那一个 ChooseTask（留下的那几张，样本写留位）——设计第 3、6、8 节。
/// 每个决定的质量块在 <see cref="LastQuality"/>（尝试数、回传数、拒答/死路/截断/非法的出口数、词表外行数），样本格式 5 写进决定头。</para>
/// <para>抽世界的读数：每个决定一份
/// LastWorld*（抽到的原型/版本取世界记录的最后一条，重抽/残差/发不满是这次搜索的累计），世界账 LastWorldAccount /
/// LastWorldDrops / LastWorldFailure 按来源记槽、公开扣减和候选淘汰；跨决定累计
/// WorldMs/WorldsSampled/ProvenanceRedrawn/ResidualKept/KeepShort/InstallFailures/WorldUnsolvable，Program 汇总打印。
/// 无解（公开牌池填不满，WorldUnsolvableException）的每次尝试作废；一个决定每次尝试都无解就回退，回退行带原因和账本，
/// 这局按 SearchFallback 隔离。</para>
/// </summary>
public sealed class MctsPolicy : IValuePolicy
{
    public string Name => "mcts";

    /// <summary>一个决定的搜索种子：座位种子加决定号乘一个奇素数（unchecked 回绕）；第 0 个决定就是座位种子，
    /// 只做一个决定的调用方（proof 钉住的抽样计数）不经这里变。以前每个决定都拿座位种子原样进搜索，同一局里
    /// 形状相同的根吃同一份 Gumbel 噪声和同一支终选签；直接构造 <see cref="Search"/> 的调用方不经这里，派生流不动。</summary>
    public static int DecisionSeed(int seedBase, int decisionIndex) => unchecked(seedBase + decisionIndex * 1000003);

    /// <summary>每次做决定时跑多少次模拟。</summary>
    public int Simulations { get; set; }

    /// <summary>PUCT 探索常数（进 Search）。</summary>
    public double Exploration { get; set; } = 1.4;

    /// <summary>对手的真实主牌表（仅兼容模式使用，null 表示不抽世界）。构造器给，或 SeatPolicies 按座位给
    /// （Policies.Create 不知道牌表，Program 把每个座位的对手牌表经 Seat 递进来）。</summary>
    public IReadOnlyList<string> TheirTrueList { get; set; }

    /// <summary>使用公开牌池抽世界，即使没有传入对手牌表也开启采样。</summary>
    public bool StrictPool { get; set; }

    /// <summary>上一次选择时，根节点对各合法动作的原始访问数（与传入 legal 同序；树外/被护栏拿走的为 0）。
    /// 长度 = 合法动作数、和 = <see cref="LastRootVisits"/>（搜索过的决定，没有对不上根子的模拟时）；
    /// 唯一合法动作是 { 1 }；整个决定没有产出（回退）也是全 0——搜索没访问过就是没访问过，照实写，训练侧不从它学；
    /// 换牌不搜索，全 0（换牌的答案是留位，不走这个）。样本答案用 <see cref="LastImprovedCounts"/>（Gumbel 根目标
    /// 的改进策略量化计数；SOLOSTONE_GUMBEL=0 时两者同值）。</summary>
    public int[] LastVisitCounts { get; private set; } = Array.Empty<int>();

    /// <summary>上一次选择的改进策略量化计数（与传入 legal 同序；Gumbel 关时与 <see cref="LastVisitCounts"/> 同值）：
    /// σ(logit+g+c_visit·completedQ) 与访问分布按论文比例混合后 ×256 量化的计数（没有拒答时每动作 ≥ 1，拒答的候选 0）。
    /// 搜索自博弈普通决定的样本答案（-2）写它；回退的决定全 0（照实写，训练侧不给策略信号）；换牌全 0；
    /// 唯一合法动作是 { 1 }。</summary>
    public int[] LastImprovedCounts { get; private set; } = Array.Empty<int>();

    /// <summary>上一次根节点总访问次数（= 完成的模拟数；作废、拒答、死路、截断的不回传）。proof 拿它核样本里访问数之和。</summary>
    public int LastRootVisits { get; private set; }

    /// <summary>上一次估计的己方胜率（根的均值，当前行动方视角）。</summary>
    public float LastValue { get; private set; } = float.NaN;

    /// <summary>上一次搜索里各根候选的平均价值（与传入 legal 同序；0 次访问的位置是 NaN）。对局日志的决定块用它。</summary>
    public float[] LastMeanValues { get; private set; } = Array.Empty<float>();

    /// <summary>上一次搜索里各根候选的先验（与传入 legal 同序；树外、没建子、没搜索的决定是 0）。
    /// 访问并列时树按先验高者裁决（Search.ChosenIndex），对拍日志靠它复算那次裁决。</summary>
    public float[] LastPriors { get; private set; } = Array.Empty<float>();

    /// <summary>上一次选择选中的动作在 legal 里的下标；退回时是 -1。换牌和唯一合法动作也记（它们没有搜索）：
    /// 搜索座位的换牌样本答案就是 legal[<see cref="LastChosen"/>] 这一个 ChooseTask 留下的那几张。
    /// SOLOSTONE_PICK_TEMP 开且决定在温度窗口内时这是采样到的动作（缺省 0＝argmax 的那一个）。</summary>
    public int LastChosen { get; private set; } = -1;

    /// <summary>上一次选择退回的原因；没退回是 null。</summary>
    public string LastFallback { get; private set; }

    /// <summary>上一次决定的质量块（样本格式 5 的决定头：尝试数、回传数、各类出口数、词表外行数、旗标）。
    /// 换牌和唯一合法动作没有搜索，计数全 0（换牌拒答的全留、词表外行照置旗标）；退回的决定带 fallback 位。</summary>
    public DecisionQuality LastQuality { get; private set; } = DecisionQuality.None;

    /// <summary>上一次选择的耗时（毫秒，退回的那次也算）。</summary>
    public double LastMs { get; private set; }

    // 抽世界的读数（每个可搜索决定一份；换牌和唯一合法动作没有世界，是 -1/0）：
    /// <summary>上一次搜索最后一条世界记录抽到的原型（Archetypes 表的下标；没有世界是 -1）。</summary>
    public int LastWorldArch { get; private set; } = -1;
    /// <summary>上一次搜索最后一条世界记录抽到的版本牌表下标（没有世界是 -1）。</summary>
    public int LastWorldVersion { get; private set; } = -1;
    /// <summary>上一次搜索里按来路重抽的实体数（这次搜索的累计）。</summary>
    public int LastWorldRedraw { get; private set; }
    /// <summary>上一次搜索里残差留真牌的槽数（这次搜索的累计）。</summary>
    public int LastWorldResidual { get; private set; }
    /// <summary>上一次搜索里池发不满留下的槽数（这次搜索的累计）。</summary>
    public int LastWorldShort { get; private set; }
    /// <summary>上一次搜索的世界账：三个区按来源分的槽数、公开扣减、池大小（分类和扣减只看公开证据，每次尝试相同）；
    /// 没抽世界是 null。对局日志的 world 行和 proof 读它。</summary>
    public WorldAccount LastWorldAccount { get; private set; }
    /// <summary>上一次搜索里候选淘汰的汇总「原型:版本:原因(明细)×次数;…」（按次数降序）；没有淘汰是 null。</summary>
    public string LastWorldDrops { get; private set; }
    /// <summary>上一次搜索判无解的原因（每次尝试都是 <see cref="WorldUnsolvableException"/> 时有值）；没有是 null。</summary>
    public WorldUnsolvableReason? LastWorldFailure { get; private set; }
    /// <summary>--world-audit 开着时上一次搜索每个抽世界尝试的一行账；没开是空表。</summary>
    public IReadOnlyList<string> LastWorldAudit { get; private set; } = Array.Empty<string>();

    // 聚合计数（SeatPolicies 收集实例、Program 汇总打印）：回答「搜索是否真的在跑」。
    /// <summary>真正跑过搜索的决定数（换牌和唯一合法动作不计）。</summary>
    public int Decisions { get; private set; }
    /// <summary>观察的动作段被截断（合法动作多过 <see cref="Observation.MaxActions"/>）的决定数。</summary>
    public int OverflowDecisions { get; private set; }
    /// <summary>退回的决定数：一个模拟都没完成，或搜索没有产出。</summary>
    public int Fallbacks { get; private set; }
    /// <summary>树选出动作的决定数（有真实的访问分布，不是退化）。</summary>
    public int SearchBuilt { get; private set; }
    /// <summary>各决定的根访问数之和。</summary>
    public long SumRootVisits { get; private set; }
    /// <summary>各决定的尝试数之和（含作废、拒答、死路、截断）；和 <see cref="SumRootVisits"/> 之差就是不回传的出口总数。</summary>
    public long SumAttempts { get; private set; }

    /// <summary>完成的模拟从根到叶子共执行的动作数。</summary>
    public long DepthSteps { get; private set; }
    /// <summary>完成的模拟中最长的动作序列长度。</summary>
    public int MaxDepthSteps { get; private set; }
    /// <summary>从根起跨过至少一次回合边界的完成模拟数。</summary>
    public long OpponentTurnSamples { get; private set; }
    /// <summary>从根起跨过至少两次回合边界的完成模拟数。</summary>
    public long NextOwnTurnSamples { get; private set; }
    /// <summary>从根起跨过至少四次回合边界的完成模拟数。</summary>
    public long SecondOwnTurnSamples { get; private set; }
    /// <summary>搜索耗时总和（毫秒）。</summary>
    public long TotalMs { get; private set; }
    /// <summary>克隆的分相耗时累计（从各次 Search 累加）。</summary>
    public long CloneMs { get; private set; }
    /// <summary>树内下行的分相耗时累计。</summary>
    public long TreeMs { get; private set; }

    /// <summary>叶子编码的分相耗时累计（Search.EncodeMs）。</summary>
    public long EncodeMs { get; private set; }

    /// <summary>树复用的候选（基准读数）：这个座位上一次搜索到这一次搜索之间，自己的回合号和对手看得见的信息（手牌的实体、
    /// 牌库张数、奥秘、双方打出的牌数、对手的墓地）都没变的可搜索决定数。世界采样器读的就是这些，没变子树就能接着用
    /// （设计文档第 1.2 节的 S3；占比不到 30% 不建）。分母是 <see cref="Decisions"/>。</summary>
    public int ReuseCandidates { get; private set; }
    private string _lastVisibleInfo;
    private int _lastTurn = -1;
    /// <summary>叶子评估的分相耗时累计。</summary>
    public long EvalMs { get; private set; }
    /// <summary>作废的模拟数累计（克隆失败、评估失败、值非法）。</summary>
    public int VoidSimulations { get; private set; }
    /// <summary>拒答的槽数累计（评估器报了「没见过的卡」，不回传的叶子；含全部可匹配的子都拒答的子树出口）。</summary>
    public int RefusedLeaves { get; private set; }
    /// <summary>死路出口的槽数累计（没有合法动作而局面没结束；不回传）。</summary>
    public int DeadEnds { get; private set; }
    /// <summary>截断出口的槽数累计（走满步数线；不回传）。</summary>
    public int Truncated { get; private set; }
    /// <summary>网络给的值不在 [0,1] 的槽数累计（作废，已含在 <see cref="VoidSimulations"/>）。</summary>
    public int IllegalValues { get; private set; }
    /// <summary>先验走均匀支的次数累计（没有策略头、全掩或 NaN）。</summary>
    public int UniformPriors { get; private set; }
    /// <summary>根观察里有词表外卡牌的决定数累计（①类：引擎卡表里有、词表里没有的行）。</summary>
    public int VocabMissingDecisions { get; private set; }
    // 抽世界的累计（Program 汇总打印；抽＋列池＋装的分相、装好的世界数、重抽/残差/发不满、装失败）。
    /// <summary>抽世界的分相耗时累计（毫秒）。</summary>
    public long WorldMs { get; private set; }
    /// <summary>成功装进副本的世界数累计。</summary>
    public int WorldsSampled { get; private set; }
    /// <summary>按来路重抽的实体数累计。</summary>
    public int ProvenanceRedrawn { get; private set; }
    /// <summary>残差留真牌的槽数累计。</summary>
    public int ResidualKept { get; private set; }
    /// <summary>池发不满留下的槽数累计。</summary>
    public int KeepShort { get; private set; }
    /// <summary>Install 抛了的次数累计（作废的原因之一）。</summary>
    public int InstallFailures { get; private set; }
    /// <summary>抽世界判无解的尝试数累计（公开牌池填不满对手暗区，<see cref="WorldUnsolvableException"/>）。</summary>
    public int WorldUnsolvable { get; private set; }
    /// <summary>每次尝试都无解、整个决定回退的次数累计——这些局按 SearchFallback 隔离。</summary>
    public int WorldUnsolvedDecisions { get; private set; }
    /// <summary>抽世界抛了别种异常的尝试数累计（不是无解，是要查的故障）。</summary>
    public int SampleFailures { get; private set; }
    // 槽按来源分的累计（每个可搜索决定记一次：同一次搜索的每次尝试分类相同）：对手已知的、生成牌、残差、从版本牌表发的。
    /// <summary>对手知道身份或位置的暗牌槽数累计（K）。</summary>
    public long WorldKnownSlots { get; private set; }
    /// <summary>生成牌槽数累计（T，含严格模式来路池不可用、按牌表有放回抽的）。</summary>
    public long WorldProvenanceSlots { get; private set; }
    /// <summary>残差槽数累计（R，只有兼容模式有）。</summary>
    public long WorldResidualSlots { get; private set; }
    /// <summary>从版本牌表发的槽数累计（U）。</summary>
    public long WorldDealSlots { get; private set; }

    /// <summary>一波攒多少个叶子交一次评估（进 Search；GPU 批 32 起划算，1 = 逐叶）。</summary>
    public int WaveSize { get; set; } = 32;
    internal bool TieByValue { get; init; }
    internal bool Safety { get; init; } = Environment.GetEnvironmentVariable("SOLOSTONE_SEARCH_SAFETY") == "1";
    internal Action<Search, IReadOnlyList<PlayerTask>> InspectRoot { get; init; }

    // 作废原因的分类计数（日志/汇总行用，训练跑起来一眼看出有没有正常产出）。
    /// <summary>克隆抛了的次数累计。</summary>
    public int CloneFailures { get; private set; }
    /// <summary>评估器抛了的次数累计。</summary>
    public int EvalFailures { get; private set; }
    /// <summary>引擎拒绝树里选中动作的次数累计。</summary>
    public int ActRejects { get; private set; }
    /// <summary>构造时根评估抛了之后逐模拟作废的槽累计。</summary>
    public int RootEvalFailedSlots { get; private set; }
    /// <summary>搜索内部抛了异常的槽数累计（下行或编码）——不是搜索语义的作废，是要查的故障。</summary>
    public int InternalFaults { get; private set; }
    /// <summary>虚拟损失守恒的反例累计（从各次 Search 累加；正常恒为 0）。</summary>
    public int VirtualLossLeft { get; private set; }

    private readonly Dictionary<string, int> _faultKinds = new(StringComparer.Ordinal);

    /// <summary>这个座位的搜索里内部故障按种类的次数（键见 <see cref="Search.Faults"/>）。</summary>
    public IReadOnlyDictionary<string, int> FaultKinds => _faultKinds;

    /// <summary>第一次见到一种故障时调一次，参数是「种类 — 第一次的整行」；SeatPolicies 接它在容器输出里打一行。</summary>
    public Action<string> OnNewFaultKind { get; set; }

    /// <summary>--world-audit 开着的每个决定之后调一次，参数是这次搜索每个抽世界尝试的一行账；SeatPolicies 没配日志时接它打到控制台。</summary>
    public Action<IReadOnlyList<string>> OnWorldAudit { get; set; }

    private readonly IEvaluator _evaluator;

    /// <summary>本座 ONNX 请求数和实际推理数，供模拟器汇总批内去重效果。</summary>
    internal (long Requested, long Inferred) InferenceRows =>
        _evaluator is OnnxEvaluator net ? (net.RequestedRows, net.InferredRows) : (0, 0);
    private readonly int _seedBase;
    private readonly IReadOnlyList<string> _theirTrueList;

    /// <summary>回合内的重复护栏计数（这一回合同一种动作做过几次；换了局或回合先清）。</summary>
    private readonly Dictionary<string, int> _repeats = new(StringComparer.Ordinal);
    // 整轮汇总保留策略实例，换局判定只需对象身份，不能让统计表持有整局。
    private WeakReference<Game> _game;
    private int _turn = -1;
    private int _gameDecisionIndex;              // 本局第几个可搜索决定（0 起；换牌/唯一合法动作不占号；进 DecisionSeed 和温度窗口）

    public MctsPolicy(IEvaluator evaluator, int seed, int simulations = 64, IReadOnlyList<string> theirTrueList = null)
    {
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator), "the mcts policy needs an evaluator (a model file, --model)");
        _seedBase = seed;
        Simulations = Math.Max(1, simulations);
        _theirTrueList = theirTrueList;
        TheirTrueList = theirTrueList;
    }

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        if (legal == null || legal.Count == 0)
            throw new InvalidOperationException("MCTS received an empty legal list");

        if (_game == null || !_game.TryGetTarget(out Game previous) || !ReferenceEquals(previous, game))
        {
            _game = new WeakReference<Game>(game);
            _gameDecisionIndex = 0;
            _turn = -1;
            _lastVisibleInfo = null;
        }

        // 换牌：不搜索。评估器的换牌头说留哪几张，合成「留下哪几张」的合法决定；合不成全留。
        if (player.Choice?.ChoiceType == ChoiceType.MULLIGAN)
            return KeepForMulligan(game, player, legal);

        if (legal.Count == 1)
        {
            LastVisitCounts = new[] { 1 };
            LastImprovedCounts = new[] { 1 };
            LastMeanValues = new[] { float.NaN };
            LastPriors = new[] { 0f };
            LastRootVisits = 1;
            LastValue = float.NaN;
            LastChosen = 0;
            LastFallback = null;
            LastQuality = DecisionQuality.None;
            LastMs = 0;
            ResetWorldReadouts();
            PlayerTask single = legal[0];
            if (game.Turn == _turn) RepeatGuard.Count(game, single, _repeats);
            return single;
        }

        Decisions++;
        string visible = VisibleInfo(game, player);   // 树复用的候选：同一个回合、对手看得见的信息自上一次搜索以来没变
        if (game.Turn == _lastTurn && visible == _lastVisibleInfo) ReuseCandidates++;
        _lastTurn = game.Turn;
        _lastVisibleInfo = visible;
        LastFallback = null;
        long started = Stopwatch.GetTimestamp();
        double ElapsedMs() => (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;

        // 回合内护栏：这一回合做得太多的那几种动作先拿走，过滤后的清单进搜索（和 NeuralPolicy 同一条规则）。
        IReadOnlyList<PlayerTask> allowed = Allowed(game, legal);
        // ⑭：搜索的根观察用 allowed 建（Search 构造器），Observation.Overflow 只看动作数是否超过 MaxActions，
        // 这里按同一个条件计数；换牌和唯一合法动作不会超过上限。
        bool overflow = allowed.Count > Observation.MaxActions;
        if (overflow) OverflowDecisions++;
        var search = new Search(game, player, allowed, _evaluator, DecisionSeed(_seedBase, _gameDecisionIndex), Simulations, StrictPool ? null : _theirTrueList ?? TheirTrueList, StrictPool)
        {
            Exploration = Exploration,
            WaveSize = WaveSize,
            PickTempMoveIndex = _gameDecisionIndex,
            TieByValue = TieByValue,
        };
        search.RunBatch(WaveSize);   // 波次批评估：k 个模拟一批叶子一次评估调用（GPU 批 32 起划算）

        CloneMs += search.CloneMs;
        TreeMs += search.TreeMs;
        EncodeMs += search.EncodeMs;
        EvalMs += search.EvalMs;
        VoidSimulations += search.Voided;
        RefusedLeaves += search.RefusedLeaves;
        DeadEnds += search.DeadEnds;
        Truncated += search.Truncated;
        IllegalValues += search.IllegalValues;
        UniformPriors += search.UniformPriors;
        if (search.RootUnindexed > 0) VocabMissingDecisions++;
        WorldMs += search.WorldMs;
        WorldsSampled += search.WorldsSampled;
        ProvenanceRedrawn += search.ProvenanceRedrawn;
        ResidualKept += search.ResidualKept;
        KeepShort += search.KeepShort;
        InstallFailures += search.InstallFailures;
        WorldUnsolvable += search.WorldUnsolvable;
        SampleFailures += search.SampleFailures;
        CloneFailures += search.CloneFailures;
        EvalFailures += search.EvalFailures;
        ActRejects += search.ActRejects;
        RootEvalFailedSlots += search.RootEvalFailedSlots;
        InternalFaults += search.InternalFaults;
        VirtualLossLeft += search.VirtualLossLeft;
        foreach (KeyValuePair<string, (int Count, string First)> fault in search.Faults)
        {
            if (_faultKinds.TryGetValue(fault.Key, out int seen)) _faultKinds[fault.Key] = seen + fault.Value.Count;
            else
            {
                _faultKinds[fault.Key] = fault.Value.Count;
                OnNewFaultKind?.Invoke($"{fault.Key} — {fault.Value.First}");
            }
        }

        // 读数摆在传入的合法清单上：护栏拿走的动作是 0（按任务对回原清单的下标），树外动作也是 0。
        // 两条访问数读数并存（Gumbel 根目标，round-6）：LastVisitCounts 是原始访问数（对局日志和「和 = 根访问数」
        // 的合同照旧）；LastImprovedCounts 是改进策略的量化计数（×256，没有拒答时每动作 ≥ 1）——搜索自博弈的样本答案写它。
        var visits = new int[legal.Count];
        var improved = new int[legal.Count];
        var means = new float[legal.Count];
        var priors = new float[legal.Count];
        Array.Fill(means, float.NaN);
        float[] searchPriors = search.RootPriors;
        int[] rawCounts = search.RawVisitCounts;
        float[] searchMeans = search.MeanValues;
        int[] improvedCounts = search.VisitCounts;
        for (int j = 0; j < allowed.Count && j < rawCounts.Length; j++)
        {
            int at = IndexOf(legal, allowed[j]);
            if (at < 0) continue;
            visits[at] = rawCounts[j];
            improved[at] = improvedCounts[j];
            means[at] = searchMeans[j];
            priors[at] = j < searchPriors.Length ? searchPriors[j] : 0f;
        }
        LastVisitCounts = visits;
        // 回退的决定（一个模拟都没做成）改进计数也照实写全 0：量化公式在只有候选没有真访问时会给非零的 σ，
        // 但「搜索没访问过就是没访问过」的合同优先（其余退回路：没候选/根访问 0 时 improved 本来就是全 0）。
        LastImprovedCounts = search.Completed == 0 ? new int[legal.Count] : improved;
        LastMeanValues = means;
        LastPriors = priors;
        LastRootVisits = search.Completed;
        SumRootVisits += search.Completed;
        SumAttempts += search.Attempts;
        DepthSteps += search.DepthSteps;
        MaxDepthSteps = Math.Max(MaxDepthSteps, search.MaxDepthSteps);
        OpponentTurnSamples += search.OpponentTurnSamples;
        NextOwnTurnSamples += search.NextOwnTurnSamples;
        SecondOwnTurnSamples += search.SecondOwnTurnSamples;
        LastValue = search.RootValue;
        LastQuality = new DecisionQuality(
            (search.RootUnindexed > 0 ? DecisionQualityFlags.VocabMissing : 0)
            | (search.RootUnseen ? DecisionQualityFlags.UnseenRoot : 0)
            | (search.RefusedSlots > 0 ? DecisionQualityFlags.RefusedLeaf : 0)
            | (search.DeadEnds > 0 ? DecisionQualityFlags.DeadEnd : 0)
            | (search.Truncated > 0 ? DecisionQualityFlags.Truncated : 0)
            | (search.IllegalValues > 0 ? DecisionQualityFlags.Illegal : 0)
            | (allowed.Count < legal.Count ? DecisionQualityFlags.Guarded : 0)
            | (overflow ? DecisionQualityFlags.Overflow : 0)
            | (search.UniformPriors > 0 ? DecisionQualityFlags.UniformPrior : 0),
            search.Attempts, search.Completed, search.RefusedSlots, search.Voided, search.InternalFaults,
            search.DeadEnds + search.Truncated, search.Truncated, search.UniformPriors, search.RootUnseen, search.RootUnindexed);

        // 每个决定一份的世界读数：原型/版本取这次搜索最后一条世界记录（没有世界是 -1），
        // 重抽/残差/发不满是这次搜索自己的累计（一次决定建一个 Search，累计就是这个决定的）。
        IReadOnlyList<WorldRecord> worldLog = search.WorldLog;
        WorldRecord last = worldLog.Count > 0 ? worldLog[^1] : null;
        LastWorldArch = last?.ArchetypeIndex ?? -1;
        LastWorldVersion = last?.VersionIndex ?? -1;
        LastWorldRedraw = search.ProvenanceRedrawn;
        LastWorldResidual = search.ResidualKept;
        LastWorldShort = search.KeepShort;
        // 世界账：分类、公开扣减和池大小每次尝试相同（只看公开证据），淘汰原因按次数汇总；--world-audit 的逐模拟行原样带出。
        LastWorldAccount = search.WorldAccount;
        LastWorldFailure = search.WorldAccount?.Failure;
        LastWorldDrops = search.WorldDrops.Count == 0 ? null : string.Join(";", search.WorldDrops
            .OrderByDescending(pair => pair.Value.Count).ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => $"{pair.Key}×{pair.Value.Count}"));
        LastWorldAudit = search.AuditLines;
        if (search.AuditLines.Count != 0) OnWorldAudit?.Invoke(search.AuditLines);
        if (LastWorldAccount != null)
        {
            // 槽按来源分只记一次：同一次搜索的每次尝试分类相同。
            WorldKnownSlots += LastWorldAccount.Secret.Known + LastWorldAccount.Hand.Known + LastWorldAccount.Deck.Known;
            WorldProvenanceSlots += LastWorldAccount.Secret.Provenance + LastWorldAccount.Hand.Provenance + LastWorldAccount.Deck.Provenance;
            WorldResidualSlots += LastWorldAccount.Secret.Residual + LastWorldAccount.Hand.Residual + LastWorldAccount.Deck.Residual;
            WorldDealSlots += LastWorldAccount.Secret.Deal + LastWorldAccount.Hand.Deal + LastWorldAccount.Deck.Deal;
        }

        int chosen = search.ChosenIndex >= 0 && search.ChosenIndex < allowed.Count ? IndexOf(legal, allowed[search.ChosenIndex]) : -1;
        PlayerTask picked = search.Completed > 0 && chosen >= 0 ? legal[chosen] : null;
        PlayerTask safe = Safety ? SearchSafety.Select(player, allowed, picked, search.RefusedSlots > 0) : null;

        TotalMs += (long)ElapsedMs();
        LastMs = ElapsedMs();
        InspectRoot?.Invoke(search, allowed);

        PlayerTask task;
        if (search.Completed == 0)
        {
            // 无解优先报：每次尝试都是公开牌池填不满（WorldUnsolvableException），原因和账本一起写进回退行，整局按 SearchFallback 隔离。
            bool unsolvable = search.WorldUnsolvable > 0 && search.WorldUnsolvable == search.Voided;
            if (unsolvable) WorldUnsolvedDecisions++;
            task = Fallback(safe ?? legal[0], FallbackReason(search, unsolvable));
        }
        else if (chosen < 0)
            task = Fallback(safe ?? legal[0], "the search produced nothing");
        else if (safe != null && !ReferenceEquals(safe, picked))
            task = Fallback(safe, "safety override");
        else
        {
            SearchBuilt++;
            LastChosen = chosen;
            task = legal[chosen];
        }
        if (game.Turn == _turn) RepeatGuard.Count(game, task, _repeats);
        _gameDecisionIndex++;   // 下一个决定（含退回的决定）在局数窗口里后移一位
        return task;
    }

    /// <summary>一个模拟都没完成时的回退原因：按「这一种原因 &gt; 0 且其余原因全 0」判，不拿原因计数和作废数比——
    /// 评估失败按波计一次、作废按槽计，一波作废 k 个槽时 <c>EvalFailures == Voided</c> 不成立，旧写法会把纯评估失败
    /// 报成笼统的「全部作废」。多种原因并存落笼统串，串里带全部计数。</summary>
    private static string FallbackReason(Search search, bool unsolvable)
    {
        if (unsolvable)
            return "public pool cannot fill the hidden slots (" + search.WorldAccount?.Failure + ")";
        int root = search.RootEvalFailedSlots, clone = search.CloneFailures, install = search.InstallFailures;
        int eval = search.EvalFailures, act = search.ActRejects, fault = search.InternalFaults;
        int refused = search.RefusedSlots, dead = search.DeadEnds + search.Truncated, illegal = search.IllegalValues;
        int others = root + clone + install + eval + act + fault + refused + dead + illegal;
        if (refused > 0 && others - refused == 0) return "all leaves refused";
        if (dead > 0 && others - dead == 0) return "all simulations ended in dead ends or truncation";
        if (root > 0 && others - root == 0) return "root evaluation failed";
        if (clone > 0 && others - clone == 0) return "game clone failed";
        if (install > 0 && others - install == 0) return "world sampling or installation failed";
        if (eval > 0 && others - eval == 0) return "leaf evaluation failed";
        return $"all simulations voided (root={root}, clone={clone}, world={install}, leaf={eval}, act={act}, fault={fault}, refused={refused}, dead={dead}, illegal={illegal})";
    }

    // 对手看得见的信息的指纹：世界采样器读的那几样（WorldSampler.Sample 读对手的手牌、牌库、奥秘、打出过的牌和墓地）。
    private static string VisibleInfo(Game game, Controller player)
    {
        Controller them = player.Opponent;
        var text = new StringBuilder();
        foreach (IPlayable card in them.HandZone) text.Append(card.Id).Append('h');
        text.Append('|').Append(them.DeckZone.Count).Append('|');
        foreach (IPlayable secret in them.SecretZone) text.Append(secret.Id).Append('s');
        text.Append('|').Append(them.PlayHistory.Count).Append('|').Append(player.PlayHistory.Count).Append('|');
        foreach (IPlayable dead in them.GraveyardZone) text.Append(dead.Id).Append('g');
        return text.ToString();
    }

    /// <summary>换牌和唯一合法动作没有世界：读数归零（决定块的 world 行不写，策略读数也不误导）。</summary>
    private void ResetWorldReadouts()
    {
        LastWorldArch = -1;
        LastWorldVersion = -1;
        LastWorldRedraw = 0;
        LastWorldResidual = 0;
        LastWorldShort = 0;
        LastWorldAccount = null;
        LastWorldDrops = null;
        LastWorldFailure = null;
        LastWorldAudit = Array.Empty<string>();
    }

    // 回合内护栏：这一回合做得太多的那几种动作先拿走（RepeatGuard.Filter）；留下的一个不剩时 Filter 照原样给。
    // 计数表是自己的：换了局或回合先清。
    private IReadOnlyList<PlayerTask> Allowed(Game game, IReadOnlyList<PlayerTask> legal)
    {
        if (game.Turn != _turn)
        {
            _turn = game.Turn;
            _repeats.Clear();
        }
        return RepeatGuard.Filter(game, legal, _repeats, NeuralPolicy.RepeatLimit, out _);
    }

    private PlayerTask Fallback(PlayerTask task, string reason)
    {
        Fallbacks++;
        LastFallback = reason;
        LastChosen = -1;
        LastQuality = LastQuality with { Flags = LastQuality.Flags | DecisionQualityFlags.Fallback };
        // 保留真实访问、根值及质量计数供审计。安全覆盖不产生自博弈训练答案。
        if (Safety) Array.Clear(LastImprovedCounts);
        return task;
    }

    // 换牌：观察 + 评估器的 Keep（合成「留下的哪几张」，照 NeuralPolicy.Keep 的路子）；合不成、评估不答或
    // 拒答「没见过的卡」都全留（选项数最多的 ChooseTask）。换牌不搜索、不退回、不计数；拒答造成的全留在质量块里置 keep_all。
    private PlayerTask KeepForMulligan(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        LastVisitCounts = new int[legal.Count];
        LastImprovedCounts = new int[legal.Count];
        LastMeanValues = new float[legal.Count];
        LastPriors = new float[legal.Count];
        Array.Fill(LastMeanValues, float.NaN);
        LastRootVisits = 0;
        LastValue = float.NaN;
        LastChosen = -1;
        LastFallback = null;
        LastQuality = DecisionQuality.None;
        LastMs = 0;
        ResetWorldReadouts();

        PlayerTask keep = legal.OfType<ChooseTask>().OrderByDescending(t => t.Choices.Count).First();
        try
        {
            Observation observation = Observation.Build(game, player, legal);
            EvaluatorResult result = _evaluator.Evaluate(new Observation[] { observation })[0];
            bool unseen = NeuralPolicy.RefuseUnseenCards && result.Unseen != 0;
            int flags = observation.UnindexedCards > 0 ? (int)DecisionQualityFlags.VocabMissing : 0;
            if (unseen) flags |= (int)DecisionQualityFlags.KeepAll;
            LastQuality = LastQuality with { Flags = (DecisionQualityFlags)flags, RootUnindexed = observation.UnindexedCards, RootUnseen = unseen };
            if (!unseen && result.Keep != null)
            {
                var held = new List<int>();
                for (int row = 0; row < observation.HandIds.Length && row < result.Keep.Length; row++)
                    if (result.Keep[row] > 0) held.Add(observation.HandIds[row]);
                held.Sort();
                foreach (PlayerTask option in legal)
                    if (option is ChooseTask pick && pick.Choices.OrderBy(id => id).SequenceEqual(held))
                    {
                        keep = option;
                        break;
                    }
            }
        }
        catch (Exception)
        {
            // 评估器不答：照旧全留。
        }
        LastChosen = IndexOf(legal, keep);
        return keep;
    }

    /// <summary>动作在合法清单里的下标（IReadOnlyList 没有 IndexOf；护栏拿走过动作时，读数按它对回原清单）。</summary>
    private static int IndexOf(IReadOnlyList<PlayerTask> legal, PlayerTask task)
    {
        for (int i = 0; i < legal.Count; i++)
            if (ReferenceEquals(legal[i], task)) return i;
        return -1;
    }
}
