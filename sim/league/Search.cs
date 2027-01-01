using System.Diagnostics;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>一次完成的模拟的只读世界记录（proof 和对局日志读）：第几个模拟、抽到的原型和版本、残差的实体号、
/// 这一次抽世界的账（槽数、公开扣减、淘汰原因；没抽世界是 null）；--world-audit 开着时 Slots 是三个区逐槽的卡牌 ID。</summary>
public sealed record WorldRecord(int SimIndex, int ArchetypeIndex, int VersionIndex, IReadOnlyList<int> ResidualEntityIds,
    WorldAccount Account = null, string Slots = null);

/// <summary>根子节点的只读视图（proof 重算 PUCT 选择公式读）：对传入合法清单的下标、访问数、价值累计、先验、行动方、
/// 这条边是否拒答。建子次序和根展开时的合法清单同序；根还没展开时列表为空。</summary>
public sealed record RootChildView(int ActionIndex, int Visits, double ValueSum, float Prior, int ActorId, bool Refused = false);

/// <summary>
/// 一次蒙特卡洛树搜索，是一个对象（value-network V2 第 3 步对象化；第 5 步抽世界；波次批评估，
/// 负责人的 GPU 路线：<see cref="RunBatch"/> 一次推进 k 个模拟——k 个副本各自下行到叶子（虚损失占住走过的边，
/// 后面的模拟岔开），k 个叶子攒成一批交 <see cref="IEvaluator.Evaluate"/>（GPU 批 32 起才有收益，见调研），
/// 一次拿全部先验和值，撤掉虚损失、真值回传。没有 rollout：叶子由价值截断，终局用真实结果。
/// <para>树的语义：</para>
/// <para>- 根不预挂子。第一次到达根的模拟在根上建子（抽世界路径用构造器评估给的先验，不再评根；不抽世界的
/// 路径评一次根拿先验）。建完接着往下选。每个完成的模拟恰好访问一个根子节点（候选访问和 = 根访问数）。</para>
/// <para>- 树内下行按动作身份选（抽世界路径按 <see cref="KeyParts"/> 的身份键，每份合法动作算一次键、同键取清单
/// 靠前的；第 3 步路径按实体号）。叶子交评估器（先验＋值），值从行动方视角折成根方视角回传。</para>
/// <para>- 虚损失：下行每走过一条边就给它记一次全损（Visits++、ValueSum−1），真值回传前撤掉。同一波里后面的
/// 模拟由此岔开；虚损失改变同一波内模拟的选择次序，这是波次版的语义（决定性的不变量不变：同一批模拟按固定
/// 槽位次序处理，同一个种子和模拟数走出同一棵树）。</para>
/// <para>- 不计有效票的出口（只有网络给的合法值和终局的真实结果才算一票）：评估器报「没见过的卡」而
/// <see cref="NeuralPolicy.RefuseUnseenCards"/> 开着是拒答叶——不回传、不建子，这条边标拒答剪出后续选择，一个节点
/// 可匹配的子全部拒答时本槽按拒答计；死路和截断同样不回传；网络给的值不在 [0,1] 是非法推理，作废并计数。
/// 评估抛异常、装世界失败、克隆失败、引擎拒绝动作：这一个槽作废并计数（走过的虚损失照撤）。</para>
/// <para>- 根目标（Gumbel AlphaZero，round-6；<see cref="Gumbel"/> 缺省开，SOLOSTONE_GUMBEL=0 回退纯访问数）：
/// 根展开时按 Gumbel-top-k 从根子里选候选集（k = max(2, min(16, 子数))，噪声从种子自带的独立 splitmix64 流出），
/// 候选内 sequential halving 按 considered_visit 序列表分配访问（mctx seq_halving 同一算法；非根一律维持 PUCT）；
/// 终选在候选集上取 σ(logit+g+c_visit·completedQ) 最大者，<see cref="VisitCounts"/> 给改进策略的量化计数（样本答案），
/// <see cref="RawVisitCounts"/> 给原始访问数（对局日志和「候选访问和 = 根访问数」的合同），<see cref="ImprovedPolicy"/>
/// 给未量化的混合分布。每个完成的模拟仍恰好访问一个根子（halving 只改选谁）。</para>
/// <para>- 自博弈探索开关（环境变量门控，缺省全关——两个都关时既有对局逐位不变，ε=0 也逐位等于关）：
/// SOLOSTONE_ROOT_NOISE=1 时根展开把先验掺成 p = (1−ε)·prior + ε·Dir(α)（<see cref="NoiseAlpha"/> 缺省 0.3、
/// <see cref="NoiseEps"/> 缺省 0.25），混合后的概率取 log 当作根 logit——Gumbel 的候选、halving、终选、改进策略
/// 和 PUCT 的先验吃同一份噪声（open_spiel alpha_zero 在先验上掺噪声的同形）；SOLOSTONE_PICK_TEMP &gt; 0 时终选
/// 从原始访问分布 p_i ∝ visits^(1/τ) 抽一个（<see cref="PickTempMoves"/> &gt; 0 时只对每局前 N 个决定生效）。
/// 噪声与采样各有一条从搜索种子派生的独立 splitmix64 流（常数另起两组，不碰克隆/抽世界/Gumbel 那三条——
/// 它们钉住的抽样计数不动）；终选的签在第一次读 <see cref="ChosenIndex"/> 时抽一次并缓存（读多次同一动作）。
/// 样本答案（改进策略量化计数/原始访问数）的写法不动：开关只换「终选选哪个动作」，不换「访问计数=样本答案」。</para>
/// <para>- 一次模拟至多走 <see cref="MaxDescentSteps"/> 步（防停不下来的截断线），到了这个槽按截断出口计，不回传。</para>
/// <para>- <see cref="Done"/> 有尝试上限（模拟数的 4 倍）：全部模拟都作废或拒答时循环有界，调用方的
/// `while (!Done)` 不会永转（全套 proof 空转事故的护栏，见 PITFALLS § Simulation）。</para>
/// <para>- 守恒：<see cref="Attempts"/> == Completed + RefusedSlots + DeadEnds + Truncated + Voided；
/// <see cref="RawVisitCounts"/> 的和 == Completed（只有回传过的模拟在树里留访问）。</para>
/// <para>派生种子按尝试次数编号（作废的也占号）：seed × 6364136223846793005 + simIndex × 1442695040888963407，
/// 同一个种子和模拟数走出同一棵树、选同一个动作——所有数值路径不读墙钟（墙钟只进分相计数）。</para>
/// </summary>
public sealed class Search
{
    /// <summary>一次模拟里至多走这么多步（旧 rollout 的截断线沿用）：只防停不下来，不改变正常路径。
    /// 进程级可写：proof 钉截断出口时临时调小再还原。</summary>
    public static int MaxDescentSteps { get; set; } = 400;

    /// <summary>克隆之后（以及装世界之后）的观察钩子（默认 null；proof 用，查区域不变量）。null 时调用不分配。</summary>
    public static Action<Game> AfterClone;

    /// <summary>抽世界随机流的派生常数（搜索种子, 模拟序号 → 独立一条流，和副本对局的克隆种子分开；取值只要稳定）。</summary>
    private const long WorldSeedC = 2862933555777941757L, WorldSeedD = 3037000493L;

    /// <summary>Gumbel 噪声流的派生常数（搜索种子 → 独立一条 splitmix64 流；另起一组，不碰克隆/抽世界那条流，
    /// 两条既有流上钉住的抽样计数才不变；取值只要稳定）。</summary>
    private const long GumbelSeedC = 5394551724818369573L, GumbelSeedD = 8273397635446321571L;

    /// <summary>根 Dirichlet 噪声流的派生常数（搜索种子 → 独立一条 splitmix64 流；另起一组，不碰克隆/抽世界/
    /// Gumbel 那三条既有流——关掉旗标时那些流上钉住的抽样计数逐位不变；取值只要稳定）。</summary>
    private const long NoiseSeedC = 6876146362674296757L, NoiseSeedD = 3765187290586136139L;

    /// <summary>终选温度抽签流的派生常数（搜索种子 → 独立一条 splitmix64 流；同上，与既有三条流互不挪用）。</summary>
    private const long PickSeedC = 4531755153125830851L, PickSeedD = 7514703104506161931L;

    /// <summary>根候选打分的下限（mctx score_considered 的 low_logit；logit 被掩成 −1e9 的候选压到这条线上）。</summary>
    private const double GumbelLowLogit = -1e9;

    private readonly Game _game;
    private readonly IReadOnlyList<PlayerTask> _legal;
    private readonly IEvaluator _evaluator;
    private readonly long _seedBase;
    private readonly int _simulations;
    private readonly int _rootPlayerId;
    private readonly Node _root = new() { ActionIndex = -1 };
    private int _attempts, _completed, _voided, _refusedSlots, _deadEnds, _truncated, _illegalValues, _uniformPriors, _draws;
    private bool _rootUnseen;                       // 根评估报了「没见过的卡」（决定级读数；根照旧建子，叶子照旧拒答）
    private int _rootUnindexed;                     // 根观察里词表外的行数（最大值；抽世界路径构造器记，第 3 步路径根展开记）
    // 五段计时按 Stopwatch 的原始 tick 累计，读数时才换算成毫秒——逐次换算会把每个不足 1 毫秒的叶子编码舍成 0。
    private long _cloneTicks, _treeTicks, _evalTicks, _worldTicks, _encodeTicks;

    // Task 1 的可选 CPU 热路径剖面（--profile-search 或直接置 Profile）：三处互不重叠的计时累计到进程级读数，
    // 默认关闭时只多一次布尔判断与一次字段读，不改搜索行为。
    public static bool Profile;
    public static long ProfileKeyTicks, ProfileStepTicks, ProfileLegalEncodeTicks;

    public static void ResetProfile()
    {
        ProfileKeyTicks = 0;
        ProfileStepTicks = 0;
        ProfileLegalEncodeTicks = 0;
    }

    /// <summary>--world-audit：每个抽世界的尝试多攒一行账（三个区逐槽的卡牌 ID 加账本，<see cref="AuditLines"/>），
    /// 对局日志的决定块里逐行列出。缺省关；开着只多攒字符串，不改搜索。</summary>
    public static bool WorldAudit { get; set; }
    private int _worldsSampled, _provenanceRedrawn, _residualKept, _keepShort, _installFailures;
    private int _cloneFailures, _evalFailures, _actRejects, _rootEvalFailedSlots, _internalFaults;
    // 抽世界这一步的细账：无解（WorldUnsolvableException）和别种异常分开计，账本和淘汰原因留给对局日志与 proof 读。
    private int _worldUnsolvable, _sampleFailures;
    private WorldAccount _worldAccount;                        // 本次搜索第一个尝试的账：分类和公开扣减只看公开证据，和种子无关
    private readonly Dictionary<string, (int Count, string First)> _worldDrops = new(StringComparer.Ordinal);   // 候选淘汰按「原型:版本:原因(明细)」计
    private readonly List<string> _auditLines = new();         // --world-audit 开着时每个尝试一行（三个区逐槽的卡牌 ID 加账本）
    private int _virtualLossLeft;
    private readonly List<string> _faultLog = new();
    private readonly Dictionary<string, (int Count, string First)> _faults = new(StringComparer.Ordinal);
    private int _pathMapHitsThisSearch;          // 见 PathMapHits。
    private bool _obsCheckPending = true;        // 本次搜索还没有装成功过一个世界（观察核对只在第一个槽上做）
    private readonly List<WorldRecord> _worldLog = new();
    private readonly float[] _rootBelief;        // 构造时那次根评估的 belief 输出（抽原型的分布；可空，采样器自己退占
                                                 // 比）。null 路径没有这一次评估，根评估照旧在第一次模拟里做（第 3 步行为）。
    private readonly float[] _rootLogits;        // 同一次评估的 logits（根建子的先验；null 路径没有）。
    private readonly IReadOnlyList<string> _theirTrueList;
    private readonly bool _strictPool;
    private bool SampleWorlds => _strictPool || _theirTrueList != null;
    private float[] _rootLogitsByLegal;          // 根评估的 logits 按传入合法清单对齐（Gumbel 候选打分用；没评估/没对上/被截断的是 −∞）。
    private List<Node> _candidates;              // Gumbel 候选集（根子的子集，按 logit+g 的 top-k；根展开时建一次）。
    private double[] _candidateGumbel;           // 候选的 Gumbel 噪声 g（候选序）。
    private double[] _candidateLogits;           // 候选的 logit（候选序；终选与改进策略复用）。
    private int[] _halvingSchedule;              // sequential halving 的 considered_visit 序列（下标 = 已发出的候选访问数）。
    private bool _pickDrawn;                     // 温度终选的签抽过了没有（ChosenIndex 第一次读时抽一次并缓存）
    private int _pickIndex = -1;                 // 温度终选抽中的合法清单下标（-1 = 没抽过/没得抽）

    /// <summary>搜索是一个对象。game/player/legal 是真实的决定点；evaluator 供叶子的先验和值；
    /// strictPool 开启公开牌池采样。兼容模式仅在提供真实牌表时采样。</summary>
    public Search(Game game, Controller player, IReadOnlyList<PlayerTask> legal, IEvaluator evaluator,
        int seed, int simulations, IReadOnlyList<string> theirTrueList = null, bool strictPool = false)
    {
        _game = game ?? throw new ArgumentNullException(nameof(game));
        if (player == null) throw new ArgumentNullException(nameof(player));
        if (legal == null || legal.Count == 0)
            throw new InvalidOperationException("the search received an empty legal list");
        _legal = legal;
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
        _seedBase = seed;
        _simulations = Math.Max(1, simulations);
        _rootPlayerId = player.PlayerId;
        _root.ActorId = player.PlayerId;
        _strictPool = strictPool;
        _theirTrueList = strictPool ? null : theirTrueList;
        if (SampleWorlds)
        {
            // 构造时评一次根：先验和 belief 都从这次出（每次模拟不再评根；belief 是抽原型的分布）。
            try
            {
                Controller me = _game.Player1.PlayerId == _rootPlayerId ? _game.Player1 : _game.Player2;
                Observation rootObservation = Observation.Build(_game, me, _legal);
                EvaluatorResult root = _evaluator.Evaluate(new Observation[] { rootObservation })[0];
                _rootLogits = root.Logits;
                _rootLogitsByLegal = root.Logits;   // 抽世界路径的根评估本来就按传入合法清单出（Observation 用 _legal 建）
                _rootBelief = root.Belief;
                _rootUnseen = root.Unseen != 0;
                _rootUnindexed = rootObservation.UnindexedCards;
            }
            catch (Exception)
            {
                _rootEvalFailed = true;   // 每一次模拟都作废（占号照旧），整个决定退回合法清单第一项
            }
        }
    }

    /// <summary>PUCT 的探索常数（沿用 1.4；MctsPolicy 把自己的同名读数带进来）。Gumbel 开时只管非根节点。</summary>
    public double Exploration { get; set; } = 1.4;

    private static readonly bool _gumbelDefault =
        !string.Equals(Environment.GetEnvironmentVariable("SOLOSTONE_GUMBEL"), "0", StringComparison.Ordinal);

    /// <summary>Gumbel 根目标开关（缺省开；SOLOSTONE_GUMBEL=0 回退纯访问数路径——终选回访问最大、样本写原始访问数）。
    /// 实例可写：proof 钉住非根 PUCT 或回退路径时把它临时关掉再还原。</summary>
    public static bool Gumbel { get; set; } = _gumbelDefault;

    /// <summary>终选与改进策略里 completedQ 的权重（调研口径 σ(logit+g+c_visit·completedQ) 的 c_visit）。Q 本就在 0..1；
    /// mctx 的 (maxvisit_init 50 + 最大访问数)×value_scale 0.1 在本仓 ≤128 模拟的预算段落在 5.0–6.6，钉 5.0 可调。</summary>
    public double CVisit { get; set; } = 5.0;

    /// <summary>一波攒多少个叶子交一次评估（GPU 批 32 起划算；1 = 逐叶，第 3 步的行为）。</summary>
    public int WaveSize { get; set; } = 32;

    // —— 根 Dirichlet 噪声 + 终选温度采样（AlphaZero 自博弈探索；环境变量门控，缺省全关）——
    // 静态配置照 Gumbel 的先例：类型装载时读一次环境变量，proof 钉噪声/采样路径时临时改属性、finally 还原。
    // Search 是波次并发的对象，但一个搜索只在一个线程里推进（Gumbel 波内串行同一条语义）：噪声在根展开时
    // 抽一次，终选签在第一次读 ChosenIndex 时抽一次并缓存——没有跨波共享的可变态。

    private static readonly bool _rootNoiseDefault =
        string.Equals(Environment.GetEnvironmentVariable("SOLOSTONE_ROOT_NOISE"), "1", StringComparison.Ordinal);

    /// <summary>根噪声开关（缺省关；SOLOSTONE_ROOT_NOISE=1 开）。进程级可写：proof 钉噪声路径时临时开再还原。</summary>
    public static bool RootNoise { get; set; } = _rootNoiseDefault;

    /// <summary>根噪声的 Dirichlet α（SOLOSTONE_NOISE_ALPHA，缺省 0.3；≤ 0 视作不掺）。</summary>
    public static double NoiseAlpha { get; set; } = EnvDouble("SOLOSTONE_NOISE_ALPHA", 0.3);

    /// <summary>根噪声的混合比 ε（SOLOSTONE_NOISE_EPS，缺省 0.25；≤ 0 不掺＝逐位等于关）。</summary>
    public static double NoiseEps { get; set; } = EnvDouble("SOLOSTONE_NOISE_EPS", 0.25);

    /// <summary>终选温度 τ（SOLOSTONE_PICK_TEMP，缺省 0＝现状 argmax；&gt; 0 开访问分布采样）。</summary>
    public static double PickTemp { get; set; } = EnvDouble("SOLOSTONE_PICK_TEMP", 0.0);

    /// <summary>温度只对每局前 N 个该座位的决定生效（SOLOSTONE_PICK_TEMP_MOVES，缺省 0＝全程；
    /// AlphaZero 前 30 手用 τ=1 的等价机制）。</summary>
    public static int PickTempMoves { get; set; } = EnvInt("SOLOSTONE_PICK_TEMP_MOVES", 0);

    /// <summary>这是本座位在本局的第几个可搜索决定（0 起；MctsPolicy 按局数好传进来，直接构造 Search 的调用方
    /// 缺省 0——局数窗口把它算在窗口内）。只在 <see cref="PickTempMoves"/> &gt; 0 时参与温度是否生效的判断。</summary>
    public int PickTempMoveIndex { get; set; }

    /// <summary>环境变量读 double（InvariantCulture；缺/坏回到缺省——旗标参数坏了不把缺省关顶开）。</summary>
    private static double EnvDouble(string name, double fallback) =>
        double.TryParse(Environment.GetEnvironmentVariable(name), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out double value) ? value : fallback;

    /// <summary>环境变量读 int（同上）。</summary>
    private static int EnvInt(string name, int fallback) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), out int value) ? value : fallback;

    private bool _rootEvalFailed;

    /// <summary>完成配额、根已剪枝或尝试达到四倍上限时，不再开新波。</summary>
    public bool Done => _completed >= _simulations || RootPruned || _attempts >= _simulations * 4;

    // Descend 只有在所有根子都已拒答时才向根传播，不能根据单个抽样世界的 AllRefused 停止。
    internal bool RootPruned => _root.Refused;

    /// <summary>实际完成的模拟数（作废的不算）。</summary>
    public int Completed => _completed;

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

    /// <summary>克隆失败、装世界失败、评估失败作废的模拟数，含网络给的值不在 [0,1] 的槽。</summary>
    public int Voided => _voided;

    /// <summary>拒答的槽数（评估器报了「没见过的卡」而拒答开关开着，不回传的那几个；含可匹配的子全部拒答的子树出口）。
    /// 沿用旧名给 MctsPolicy 聚合和汇总行读，与 <see cref="RefusedSlots"/> 同一个数。</summary>
    public int RefusedLeaves => _refusedSlots;

    /// <summary>占号过的尝试数（含作废、拒答、死路、截断）：
    /// Attempts == Completed + RefusedSlots + DeadEnds + Truncated + Voided。</summary>
    public int Attempts => _attempts;

    /// <summary>拒答槽数（同 <see cref="RefusedLeaves"/>）。</summary>
    public int RefusedSlots => _refusedSlots;

    /// <summary>死路出口数（没有合法动作而局面没结束；不回传，节点标拒答）。</summary>
    public int DeadEnds => _deadEnds;

    /// <summary>截断出口数（走满 <see cref="MaxDescentSteps"/>；不回传，节点标拒答）。</summary>
    public int Truncated => _truncated;

    /// <summary>网络给的值不在 [0,1] 的槽数（作废，已计入 <see cref="Voided"/>）。</summary>
    public int IllegalValues => _illegalValues;

    /// <summary>先验走了均匀支的次数（没有策略头、全掩或 NaN；照建子，只计数）。</summary>
    public int UniformPriors => _uniformPriors;

    /// <summary>终局是真平局（0.5）的完成模拟数（真平局是合法票，只做报告）。</summary>
    public int Draws => _draws;

    /// <summary>根评估报了「没见过的卡」（决定级读数，换牌与叶子的拒答各走各的）。</summary>
    public bool RootUnseen => _rootUnseen;
    // 区分真正抵达新叶的拒答和整棵树已被剪掉后仍按尝试上限计数的槽。
    internal int AlreadyRefusedAtRoot { get; private set; }

    /// <summary>根观察里 id 非空但词表外的行数（状态行加动作行；0 = 词表全覆盖）。</summary>
    public int RootUnindexed => _rootUnindexed;

    /// <summary>克隆本身的分相耗时（毫秒，墙钟累计；这一波里抽世界、装世界的毫秒记在 world 段——五段互不重叠）。</summary>
    public long CloneMs => _cloneTicks * 1000L / Stopwatch.Frequency;

    /// <summary>树内下行的分相耗时（毫秒，墙钟累计；不含叶子的评估和编码——五段互不重叠）。</summary>
    public long TreeMs => _treeTicks * 1000L / Stopwatch.Frequency;

    /// <summary>叶子评估的分相耗时（毫秒，墙钟累计）。</summary>
    public long EvalMs => _evalTicks * 1000L / Stopwatch.Frequency;

    /// <summary>抽世界的分相耗时（毫秒，墙钟累计：抽＋列池＋装）。</summary>
    public long WorldMs => _worldTicks * 1000L / Stopwatch.Frequency;

    /// <summary>叶子编码的毫秒（波里的 Observation.Build）。五段互不重叠：clone 只算克隆本身，world 是抽世界加装世界，
    /// tree 是下行加收尾，encode 是叶子的编码，eval 是批评估。</summary>
    public long EncodeMs => _encodeTicks * 1000L / Stopwatch.Frequency;

    /// <summary>成功装进副本的世界数（累计；作废的不算）。</summary>
    public int WorldsSampled => _worldsSampled;

    /// <summary>按来路重抽的实体数（累计）。</summary>
    public int ProvenanceRedrawn => _provenanceRedrawn;

    /// <summary>残差留真牌的槽数（累计）。</summary>
    public int ResidualKept => _residualKept;

    /// <summary>池发不满留下的槽数（累计）。</summary>
    public int KeepShort => _keepShort;

    /// <summary>Install 抛了或根方编码核对不过的次数（原因记「world install」；占号照旧，可复现）。</summary>
    public int InstallFailures => _installFailures;

    /// <summary>作废原因的分类计数（日志用）：克隆抛了。</summary>
    public int CloneFailures => _cloneFailures;

    /// <summary>作废原因的分类计数：评估器抛了（根建子或一批叶子）。</summary>
    public int EvalFailures => _evalFailures;

    /// <summary>作废原因的分类计数：引擎拒绝了树里选中的动作。</summary>
    public int ActRejects => _actRejects;

    /// <summary>作废原因的分类计数：构造时的根评估抛了，之后每个模拟都作废。</summary>
    public int RootEvalFailedSlots => _rootEvalFailedSlots;

    /// <summary>作废原因的一行摘要（汇总行和对局日志用），如 "clone 2 / eval 1 / install 8 / act 3 / root 0"。</summary>
    public string VoidBreakdown =>
        $"clone {_cloneFailures} / eval {_evalFailures} / install {_installFailures} / act {_actRejects} / root {_rootEvalFailedSlots}";

    /// <summary>引擎在波内部抛了异常（下行或编码）的槽数——不是搜索语义的作废，是要查的故障。</summary>
    public int InternalFaults => _internalFaults;

    /// <summary>虚拟损失守恒的反例累计：每波收尾后还占着边的槽留下的虚拟损失数（正常恒为 0）。</summary>
    public int VirtualLossLeft => _virtualLossLeft;

    /// <summary>未展开叶被二次整批建子的次数：展开守卫（!Expanded 才建子）被绕开时大于 0——同 Key 子节点
    /// 共存本身是设计内行为（同一手牌两张同名牌映射同一身份键），禁的是整份子集重复挂与真值按份数重复回传
    /// （proof：league-search-invariants 的 ChildKeysStayUnique）。</summary>
    public int DuplicateExpansions => _duplicateExpansions;
    private int _duplicateExpansions;

    /// <summary>最近几条内部故障（诊断日志：异常类型＋消息＋哪个模拟；封顶 8 条，训练跑起来直接看原因）。</summary>
    public IReadOnlyList<string> FaultLog => _faultLog;

    /// <summary>内部故障按种类计：键 = 哪一步 + 异常类型 + 最顶一帧（消息里带实体号，逐次不同，不当种类），
    /// 值 = 次数和第一次的整行。策略拿它去重打印、汇总行列每种次数——系统性的故障不会每个决定刷一遍。</summary>
    public IReadOnlyDictionary<string, (int Count, string First)> Faults => _faults;

    /// <summary>这一波攒了多少个叶子交一次评估（对局日志的诊断读数）。</summary>
    public int LastWaveLeaves { get; private set; }

    /// <summary>最近一波的实际模拟数（≤ WaveSize；接近完成时变小）。</summary>
    public int LastWaveSize { get; private set; }

    /// <summary>动作键里的实体号经路径映射换算过且换掉了的次数（跨世界靠路径映射对上的证据，proof 读它）。</summary>
    public int PathMapHits => _pathMapHitsThisSearch;

    /// <summary>每次完成的模拟一条只读世界记录（第几个模拟、原型、版本、残差的实体号、那一次的账）。</summary>
    public IReadOnlyList<WorldRecord> WorldLog => _worldLog;

    /// <summary>本次搜索第一个尝试的世界账：槽按来源分、公开扣减、池大小。分类和扣减只看公开证据，和种子无关，
    /// 每次尝试相同；没抽世界是 null。</summary>
    public WorldAccount WorldAccount => _worldAccount;

    /// <summary>候选淘汰按「原型:版本:原因(明细)」计的次数（这次搜索每次尝试的累计；无解的尝试也记在这里）。</summary>
    public IReadOnlyDictionary<string, (int Count, string First)> WorldDrops => _worldDrops;

    /// <summary>抽世界判无解（<see cref="WorldUnsolvableException"/>：公开牌池填不满对手暗区）的尝试数。
    /// 每次尝试都无解时整个决定回退，原因里带账本。</summary>
    public int WorldUnsolvable => _worldUnsolvable;

    /// <summary>抽世界抛了别种异常的尝试数（不是无解，是要查的故障；原因记「world sample」）。</summary>
    public int SampleFailures => _sampleFailures;

    /// <summary>--world-audit 开着时每个尝试的一行账（没开是空表）：模拟号加 <see cref="WorldAccount.Summary"/> 加三个区逐槽的卡牌 ID。</summary>
    public IReadOnlyList<string> AuditLines => _auditLines;

    /// <summary>根子节点对传入合法清单的访问数（与 legal 同序；树外动作 0）。Gumbel 开时这是<b>改进策略的量化计数</b>
    /// （×256 取整、没有拒答时每个合法动作 ≥ 1——样本答案的形状；没有真值的拒答候选留 0，「和 = 根访问数」不成立）；原始访问数在
    /// <see cref="RawVisitCounts"/>。量化没有缓存的树状态：每次读都按当前树现算（决定读一次，成本低）。</summary>
    public int[] VisitCounts
    {
        get
        {
            if (!Gumbel) return RawVisitCounts;
            var counts = new int[_legal.Count];
            ComputeImproved(counts, new float[_legal.Count]);
            return counts;
        }
    }

    /// <summary>根子节点的原始访问数（与 legal 同序；树外动作 0）。对局日志与「候选访问数和 = 根访问数」的合同读它；
    /// Gumbel 关时与 <see cref="VisitCounts"/> 同一个数组。</summary>
    public int[] RawVisitCounts
    {
        get
        {
            var counts = new int[_legal.Count];
            foreach (Node child in _root.Children)
                if (child.ActionIndex >= 0 && child.ActionIndex < counts.Length)
                    counts[child.ActionIndex] = child.Visits;
            return counts;
        }
    }

    /// <summary>改进策略的混合分布（与 legal 同序；候选之外 0，和为 1）：σ(logit+g+c_visit·completedQ) 与访问分布按
    /// ratio = n/(n+exp(logits_mean)) 加权（logits_mean 是候选 logit 的 log-mean-exp；n = 候选访问数和，n 为 0 或没有
    /// logit 时纯 σ）。Gumbel 关时是空数组（那时没有改进策略，访问分布就是 <see cref="RawVisitCounts"/>）。</summary>
    public float[] ImprovedPolicy
    {
        get
        {
            if (!Gumbel) return Array.Empty<float>();
            var policy = new float[_legal.Count];
            ComputeImproved(new int[_legal.Count], policy);
            return policy;
        }
    }

    /// <summary>根子节点的先验（与 legal 同序；树外/没建子的动作 0——没建子就没参与过并列裁决）。
    /// 对拍日志拿它复算访问并列时的先验裁决（ChosenIndex 的并列规则）。根噪声开着时这里是混合后的
    /// p = (1−ε)·prior + ε·Dir(α)（和为 1、每动作 &gt; 0——不抽世界的路径上）。</summary>
    public float[] RootPriors
    {
        get
        {
            var priors = new float[_legal.Count];
            foreach (Node child in _root.Children)
                if (child.ActionIndex >= 0 && child.ActionIndex < priors.Length)
                    priors[child.ActionIndex] = child.Prior;
            return priors;
        }
    }

    /// <summary>这次搜索选中的动作。Gumbel 开时：候选集上 argmax σ(logit+g+c_visit·completedQ)（σ 单调，argmax 用
    /// 原始分；completedQ 用真值均值、无真值的子按根均值起底，对手行动的子取 1 − Q）；平票取候选序。没有候选
    /// （根没展开/空根边缘）或一次模拟都没完成时 -1——与纯访问数路径一样，调用方按「the search produced nothing」
    /// 退回。Gumbel 关时回退纯访问数路径：访问最多的根子节点（全 0 或没有产出是 -1），访问数并列时取先验高的
    /// （再同取清单靠前的）——退化修复：动作多过模拟数时所有访问并列（每个子一次首访），按清单序恰好
    /// 又把恒在 0 号的 END_TURN 选出来；并列落在先验上，决定回到策略头最喜欢的动作。
    /// <see cref="PickTemp"/> &gt; 0 且这一次决定在温度窗口内时，终选换成从原始访问分布 p_i ∝ visits^(1/τ) 抽签
    /// （τ=1 纯按访问比例；τ→0 逼近访问最大者），零访问的动作永不被抽中，没有产出仍是 -1；签在第一次读时抽一次
    /// 并缓存——这个属性被读多次（MctsPolicy 一条语句读两回）返回的是同一个动作。</summary>
    public int ChosenIndex
    {
        get
        {
            if (Gumbel)
            {
                int gumbel = GumbelChosenIndex();
                return gumbel >= 0 && PickTempActive() ? PickTempDraw() : gumbel;
            }
            int best = -1, bestVisits = 0;
            float bestPrior = -1f;
            double bestSum = 0;
            foreach (Node child in _root.Children)
            {
                if (child.ActionIndex < 0 || child.ActionIndex >= _legal.Count) continue;
                if (child.Refused && child.Visits == 0) continue;   // 没有真值的拒答边不进终选（拒答前完成的访问照算）
                if (PreferRoot(child.Visits, child.ValueSum, child.Prior, bestVisits, bestSum, bestPrior, TieByValue))
                {
                    bestVisits = child.Visits;
                    bestSum = child.ValueSum;
                    bestPrior = child.Prior;
                    best = child.ActionIndex;
                }
            }
            if (bestVisits == 0) return -1;
            return PickTempActive() ? PickTempDraw() : best;
        }
    }

    internal bool TieByValue { get; init; }

    // 仅题库对照组启用。访问数相等时直接比较累计根方价值，等价于比较均值，无需除法。
    internal static bool PreferRoot(int visits, double sum, float prior, int bestVisits, double bestSum, float bestPrior, bool byValue) =>
        visits > bestVisits || (visits == bestVisits && visits > 0 &&
            (byValue && sum != bestSum ? sum > bestSum : prior > bestPrior));

    /// <summary>根的子节点的只读视图（建子次序；根还没展开时为空）。</summary>
    public IReadOnlyList<RootChildView> RootChildren
    {
        get
        {
            var views = new List<RootChildView>(_root.Children.Count);
            foreach (Node child in _root.Children)
                views.Add(new RootChildView(child.ActionIndex, child.Visits, child.ValueSum, child.Prior, child.ActorId, child.Refused));
            return views;
        }
    }

    /// <summary>根上已建好的子的先验和。不抽世界时每个合法动作都建子，先验和是 1；抽世界时对不上的根动作
    /// 没有子、也不重归一，和可能小于 1（已知偏差）。根还没展开时是 0。</summary>
    public double RootPriorSum
    {
        get
        {
            double sum = 0;
            foreach (Node child in _root.Children) sum += child.Prior;
            return sum;
        }
    }

    /// <summary>根的均值（根方视角）；没有产出是 NaN。</summary>
    public float RootValue => _root.Visits > 0 ? (float)(_root.ValueSum / _root.Visits) : float.NaN;

    /// <summary>各根候选的平均价值（与 legal 同序，0 次访问 NaN）。</summary>
    public float[] MeanValues
    {
        get
        {
            var means = new float[_legal.Count];
            Array.Fill(means, float.NaN);
            foreach (Node child in _root.Children)
                if (child.ActionIndex >= 0 && child.ActionIndex < means.Length && child.Visits > 0)
                    means[child.ActionIndex] = (float)(child.ValueSum / child.Visits);
            return means;
        }
    }

    /// <summary>推进一波（兼容入口；一次调用 = 一波 ≤ WaveSize 个模拟——旧调用方的 for 循环就是护栏，
    /// 一次调用绝不多跑——空转事故里这条语义被破坏过，见 PITFALLS § Simulation）。</summary>
    public void Step() => RunWave(WaveSize);

    /// <summary>推进到完成：一波最多 <paramref name="waveSize"/> 个模拟——克隆＋抽世界＋下行（虚损失）攒一批叶子，
    /// 一次评估调用，撤虚损失、真值回传。作废的槽不产叶子；全部作废时 Done 的尝试上限兜底。</summary>
    public void RunBatch(int waveSize)
    {
        if (waveSize < 1) waveSize = 1;
        while (!Done) RunWave(waveSize);
    }

    /// <summary>一个在飞的模拟槽：自己的副本、下行落点、路径映射和走过的虚损失边。</summary>
    private sealed class WaveSlot
    {
        public int SimIndex;
        public int EvaluationIndex = -1;
        public Game State;
        public Controller CopyPlayer;
        public readonly Dictionary<int, int> PathMap = new();
        public int PathMapHits;
        public byte[] ObsBeforeInstall;              // 装世界之前的根方观察编码（只给本次搜索第一个装成功的槽）
        public WorldSample Sample;
        public WorldAccount Account;                  // 这一次抽世界的账（无解时是随异常来的那一份）
        public Node Node;
        public List<PlayerTask> Moves;               // 叶子上的合法清单（叶子评估/建子用）
        public readonly List<Node> VirtualLosses = new();
        public bool Voided;
        public int EndKind;                          // 0 叶子建子 1 叶子不建子 2 终局 3 死路 4 截断 5 拒答子树
        public double EndValue;                      // 终局的回传值
        public bool AllRefused;                      // 选择时这个节点可匹配的子全部拒答（Descend 据此走 EndKind 5）
    }

    /// <summary>推进一波（内部：size 收敛到剩余模拟数；至少 1）。</summary>
    private void RunWave(int requested)
    {
        int size = Math.Min(requested, _simulations - _completed);
        if (size < 1) size = 1;
        var slots = new List<WaveSlot>(size);
        long cloneStartAll = Stopwatch.GetTimestamp();
        long worldBefore = _worldTicks;

        // 1 每个槽：占号 → 克隆 → 抽世界装进副本（失败作废这个槽，虚损失为空、无东西要撤）。
        for (int i = 0; i < size && !Done; i++)
        {
            int simIndex = _attempts++;
            var slot = new WaveSlot { SimIndex = simIndex };
            if (_rootEvalFailed)
            {
                slot.Voided = true;   // 构造时的根评估抛了：每一次模拟都作废（占号照旧）
                _rootEvalFailedSlots++;
                slots.Add(slot);
                continue;
            }
            try
            {
                slot.State = _game.CloneForSimulation(unchecked(_seedBase * 6364136223846793005L + simIndex * 1442695040888963407L));
                AfterClone?.Invoke(slot.State);   // 克隆刚完成、还没装世界：不变量在这里就该成立
            }
            catch (Exception)
            {
                slot.Voided = true;
                _cloneFailures++;
                slots.Add(slot);
                continue;
            }
            slot.CopyPlayer = slot.State.Player1.PlayerId == _rootPlayerId ? slot.State.Player1 : slot.State.Player2;
            Archetypes.CopyOriginalDeck(_rootPlayerId == _game.Player1.PlayerId ? _game.Player1 : _game.Player2, slot.CopyPlayer);
            if (SampleWorlds)
            {
                long worldStart = Stopwatch.GetTimestamp();
                Controller realThem = _game.Player1.PlayerId == _rootPlayerId ? _game.Player2 : _game.Player1;
                Controller cloneThem = slot.State.Player1.PlayerId == _rootPlayerId ? slot.State.Player2 : slot.State.Player1;
                try
                {
                    // 抽世界读的是真局面（根方三区不动），装的是副本；随机流从 simIndex 派生，和副本对局那条分开。
                    // 抽和装分两个 try：抽世界的故障（除零那族）不冒名 install，逐族计数才准。
                    slot.Sample = WorldSampler.Sample(_game, realThem, _rootBelief, _theirTrueList,
                        (ulong)unchecked(_seedBase * WorldSeedC + simIndex * WorldSeedD), _strictPool, out slot.Account);
                    NoteWorldAccount(slot, null);
                }
                catch (WorldUnsolvableException ex)
                {
                    // 无解不是故障：公开证据和版本牌表对不上（或池太小），账本随异常来，按原因计；每次尝试都无解时决定回退。
                    _installFailures++;
                    _worldUnsolvable++;
                    NoteWorldAccount(slot, ex.Account);
                    Fault(slot, "world sample", ex);
                    slot.Voided = true;
                    slots.Add(slot);
                    _worldTicks += Stopwatch.GetTimestamp() - worldStart;
                    continue;
                }
                catch (Exception ex)
                {
                    _installFailures++;
                    _sampleFailures++;
                    Fault(slot, "world sample", ex);
                    slot.Voided = true;
                    slots.Add(slot);
                    _worldTicks += Stopwatch.GetTimestamp() - worldStart;
                    continue;
                }
                try
                {
                    // 装世界前后的观察核对只在本次搜索第一个装成功的槽上做：根只在第一次下行时展开一次，
                    // null 检查也只在那里被调用；其余 63/64 个槽省掉这份整局编码（Task 4 Step 2）。
                    if (_obsCheckPending)
                        slot.ObsBeforeInstall = Observation.Build(slot.State, slot.CopyPlayer, Runner.Legal(slot.State)).Bytes();
                    HiddenZoneRules.Install(slot.State, cloneThem, slot.Sample);
                    _obsCheckPending = false;
                    AfterClone?.Invoke(slot.State);   // 世界装进副本之后：区域还要自洽
                }
                catch (Exception ex)
                {
                    _installFailures++;   // 原因记「world install」：这个槽作废，占号照旧（可复现）
                    Fault(slot, "world install", ex);   // 校验的哪一条不过，故障日志当场给原因
                    slot.Voided = true;
                    slots.Add(slot);
                    _worldTicks += Stopwatch.GetTimestamp() - worldStart;
                    continue;
                }
                _worldTicks += Stopwatch.GetTimestamp() - worldStart;
                _worldsSampled++;
                _provenanceRedrawn += slot.Sample.ProvenanceRedrawn;
                _residualKept += slot.Sample.Residual;
                _keepShort += slot.Sample.KeepShort;
            }
            slots.Add(slot);
        }
        _cloneTicks += Math.Max(0, Stopwatch.GetTimestamp() - cloneStartAll - (_worldTicks - worldBefore));   // 只算克隆本身：这一波里抽世界、装世界的计时记在 world 段

        // 2 各槽依次下行到叶子（虚损失占边）。槽内处理是串行的、槽间次序固定——决定性不变量。
        long treeStart = Stopwatch.GetTimestamp();
        long evalBefore = _evalTicks;
        long encodeBefore = _encodeTicks;
        foreach (WaveSlot slot in slots)
        {
            if (slot.Voided) continue;
            try
            {
                Descend(slot);
            }
            catch (Exception ex)
            {
                slot.Voided = true;
                _internalFaults++;
                Fault(slot, "descent", ex);
            }
        }
        LastWaveSize = slots.Count;
        LastWaveLeaves = slots.Count(s => !s.Voided && (s.EndKind == 0 || s.EndKind == 1));

        // 3 攒一批叶子，一次评估调用。
        var observations = new List<Observation>();
        foreach (WaveSlot slot in slots)
        {
            if (slot.Voided || (slot.EndKind != 0 && slot.EndKind != 1)) continue;
            try
            {
                Controller actor = slot.Moves[0].Controller;
                long encodeStart = Stopwatch.GetTimestamp();
                observations.Add(Observation.Build(slot.State, actor, slot.Moves));
                long encodeTicks = Stopwatch.GetTimestamp() - encodeStart;
                _encodeTicks += encodeTicks;
                if (Profile) ProfileLegalEncodeTicks += encodeTicks;
                slot.EvaluationIndex = observations.Count - 1;
            }
            catch (Exception ex)
            {
                slot.Voided = true;
                _internalFaults++;
                Fault(slot, "leaf encoding", ex);
            }
        }
        EvaluatorResult[] results = null;
        long evalStart = Stopwatch.GetTimestamp();
        if (observations.Count > 0)
        {
            try
            {
                results = _evaluator.Evaluate(observations.ToArray());
            }
            catch (Exception)
            {
                results = null;
                _evalFailures++;
            }
        }
        long evalTicks = results != null ? Stopwatch.GetTimestamp() - evalStart : 0;
        if (results != null) _evalTicks += evalTicks;
        _treeTicks += Math.Max(0, Stopwatch.GetTimestamp() - treeStart - (_evalTicks - evalBefore) - (_encodeTicks - encodeBefore));   // 下行与收尾：波墙钟减掉这一波里全部评估（批评估＋下行里根建子的单次评估，两者都记在 eval 段）和叶子编码

        // 4 收尾各槽：撤虚损失、建子、真值回传；作废的槽只撤虚损失。
        foreach (WaveSlot slot in slots)
        {
            try
            {
                FinishSlot(slot, results);
            }
            catch (Exception ex)
            {
                // 收尾抛了：这个槽作废（之前没作废过才计数——FinishSlot 自己作废的槽再抛不重复计）。
                if (!slot.Voided) _voided++;
                slot.Voided = true;
                _internalFaults++;
                RemoveVirtualLoss(slot);
                Fault(slot, "finish", ex);
            }
        }
        // ③ 虚拟损失守恒：这一波的每个槽到收尾时都不该还占着边（占一次撤一次，作废和故障的槽也走撤销）。
        foreach (WaveSlot slot in slots)
            if (slot.VirtualLosses.Count != 0)
            {
                _virtualLossLeft += slot.VirtualLosses.Count;
                // 残留在哪条边上：RemoveVirtualLoss 要还原的就是这两个量（Visits、ValueSum），累加进故障行。
                int visits = 0;
                double valueSum = 0;
                foreach (Node edge in slot.VirtualLosses) { visits += edge.Visits; valueSum += edge.ValueSum; }
                Fault(slot, $"virtual loss edges={slot.VirtualLosses.Count} visits={visits} valueSum={valueSum.ToString(System.Globalization.CultureInfo.InvariantCulture)}",
                    new InvalidOperationException(slot.VirtualLosses.Count + " virtual losses were never removed"));
            }
        _pathMapHitsThisSearch += slots.Sum(s => s.PathMapHits);
    }

    /// <summary>收尾一个槽：撤虚损失、按出口种类回传真值；叶子建子按这个世界的动作建（身份键带槽的映射）。
    /// 只有终局的真实结果和网络的合法值回传成一票：拒答叶、死路、截断不回传（节点标拒答，各计各的出口数），
    /// 值不在 [0,1] 作废。</summary>
    private void FinishSlot(WaveSlot slot, EvaluatorResult[] results)
    {
        if (slot.Voided)
        {
            RemoveVirtualLoss(slot);
            _voided++;
            return;
        }
        if (slot.EndKind == 5)
        {
            RemoveVirtualLoss(slot);   // 拒答子树：按拒答计，不回传
            _refusedSlots++;
            return;
        }
            float value;
            switch (slot.EndKind)
            {
                case 2: // 终局：真实结果（真平局的 0.5 是合法票）
                    value = (float)slot.EndValue;
                    if (value == 0.5f) _draws++;
                    break;
                case 3: // 死路：引擎没有可走的动作，不是网络的判断——不回传
                    RemoveVirtualLoss(slot);
                    slot.Node.Refused = true;
                    _deadEnds++;
                    return;
                case 4: // 截断：走满了步数线——不回传
                    RemoveVirtualLoss(slot);
                    slot.Node.Refused = true;
                    _truncated++;
                    return;
                default: // 叶子（建子/不建子）
                {
                    int at = slot.EvaluationIndex;
                    if (results == null || at < 0)
                    {
                        RemoveVirtualLoss(slot);
                        _voided++;
                        return;
                    }
                    EvaluatorResult result = results[at];
                    value = result.Value;
                    if (!(value >= 0f && value <= 1f))
                    {
                        // 网络给的值不在 [0,1]（NaN 两边比较都不过）：不是推理，这个槽作废，这条边剪掉。
                        RemoveVirtualLoss(slot);
                        slot.Node.Refused = true;
                        _illegalValues++;
                        _voided++;
                        return;
                    }
                    if (result.Unseen != 0 && NeuralPolicy.RefuseUnseenCards)
                    {
                        // 拒答叶：不回传、不建子；这条边标拒答剪出后续选择（否则「先访问后利用」会反复挑它）。
                        RemoveVirtualLoss(slot);
                        slot.Node.Refused = true;
                        _refusedSlots++;
                        return;
                    }
                    if (slot.Moves[0].Controller.PlayerId != _rootPlayerId)
                        value = 1f - value;   // 行动方不是根方：零和取反
                    if (slot.EndKind == 0)
                    {
                        // 同一波的多个槽可以前后停在同一个未展开叶上（展开都在波末收尾才发生）：
                        // 未展开才建子；keyed 抽世界已展开的按 Key 取并集（不同世界动作不同，同键跳过），
                        // 非 keyed 已展开直接跳过——否则子集整份重复、真值按重复份数回传。
                        // 先验算一次两个分支共用：均匀支按次计数，同一次评估不能记两回。
                        float[] priors = Priors(result.Logits, slot.Moves.Count);
                        if (!slot.Node.Expanded)
                        {
                            if (slot.Node.Children.Count != 0) _duplicateExpansions++;
                            bool keyed = SampleWorlds;
                            for (int i = 0; i < slot.Moves.Count; i++)
                            {
                                PlayerTask move = slot.Moves[i];
                                string[] parts = keyed ? KeyParts(slot, move) : null;
                                slot.Node.Children.Add(new Node
                                {
                                    Parent = slot.Node, Task = move, ActionIndex = -1,
                                    ActorId = move.Controller.PlayerId, Prior = priors[i],
                                    KeyParts = parts, Key = parts != null ? string.Join(":", parts) : null,
                                });
                            }
                            slot.Node.Expanded = true;
                        }
                        else if (SampleWorlds)
                        {
                            var seen = new HashSet<string>(StringComparer.Ordinal);
                            foreach (Node c in slot.Node.Children)
                                if (c.Key != null) seen.Add(c.Key);
                            for (int i = 0; i < slot.Moves.Count; i++)
                            {
                                string key = string.Join(":", KeyParts(slot, slot.Moves[i]));
                                if (!seen.Add(key)) continue;
                                PlayerTask move = slot.Moves[i];
                                string[] parts = KeyParts(slot, move);
                                slot.Node.Children.Add(new Node
                                {
                                    Parent = slot.Node, Task = move, ActionIndex = -1,
                                    ActorId = move.Controller.PlayerId, Prior = priors[i],
                                    KeyParts = parts, Key = key,
                                });
                            }
                        }
                    }
                    break;
                }
            }
            // 虚损失逐边登记，撤销后路径就清空。只统计确实回传了价值的模拟。
            int depth = slot.VirtualLosses.Count;
            RemoveVirtualLoss(slot);
            Backup(slot.Node, value);
            DepthSteps += depth;
            MaxDepthSteps = Math.Max(MaxDepthSteps, depth);
            int elapsedTurns = slot.State.Turn - _game.Turn;
            if (elapsedTurns >= 1) OpponentTurnSamples++;
            if (elapsedTurns >= 2) NextOwnTurnSamples++;
            if (elapsedTurns >= 4) SecondOwnTurnSamples++;
            if (slot.Sample != null)
                _worldLog.Add(new WorldRecord(slot.SimIndex, slot.Sample.ArchetypeIndex, slot.Sample.VersionIndex, slot.Sample.ResidualEntityIds,
                    slot.Account, WorldAudit ? SlotIds(slot.Sample) : null));
            _completed++;
    }

    /// <summary>一个槽下行到叶子/终局。走过的每条子边记一次全损（Visits++、ValueSum−1），真值回传前撤。</summary>
    private void Descend(WaveSlot slot)
    {
        slot.Node = _root;
        int steps = 0;
        while (true)
        {
            if (slot.Node.Refused)
            {
                if (ReferenceEquals(slot.Node, _root)) AlreadyRefusedAtRoot++;
                slot.EndKind = 5;   // 拒答子树（上一次尝试把这个节点剪掉了）：这个槽按拒答计，不回传
                return;
            }
            Game state = slot.State;
            if (state.State == State.COMPLETE)
            {
                slot.EndKind = 2;
                slot.EndValue = Terminal(state);
                return;
            }
            long legalStart = Profile ? Stopwatch.GetTimestamp() : 0;
            List<PlayerTask> moves = Runner.Legal(state);
            if (Profile) ProfileLegalEncodeTicks += Stopwatch.GetTimestamp() - legalStart;
            if (moves.Count == 0)
            {
                slot.EndKind = 3;
                slot.EndValue = 0.5;   // 死路当平局
                return;
            }
            if (!slot.Node.Expanded)
            {
                if (ReferenceEquals(slot.Node, _root))
                {
                    // 根不预挂子：第一次到达根的模拟建子（建完接着往下选——每个完成的模拟恰好访问一个根子）。
                    bool expanded = SampleWorlds
                        ? ExpandRootOfWorld(slot, moves)
                        : ExpandRoot(slot, moves);
                    if (!expanded) { slot.Voided = true; _evalFailures++; return; }
                    continue;
                }
                slot.Moves = moves;
                slot.EndKind = 0;
                return;
            }
            // 根上 Gumbel 开着且有候选集时走 halving 选择（每个完成的模拟仍恰好访问一个根子）；其余一律 PUCT。
            Node child;
            PlayerTask toPlay;
            if (Gumbel && ReferenceEquals(slot.Node, _root) && _candidates != null)
                child = SelectRootForSlot(slot, moves, out toPlay);
            else
                child = SelectForSlot(slot, slot.Node, moves, out toPlay);
            if (child == null)
            {
                if (slot.AllRefused)
                {
                    // 可匹配的子全部拒答：这个槽按拒答子树计；这个节点的子全都拒答时它自己也剪掉，拒答向上传播。
                    slot.EndKind = 5;
                    bool every = slot.Node.Children.Count > 0;
                    foreach (Node c in slot.Node.Children) if (!c.Refused) { every = false; break; }
                    if (every) slot.Node.Refused = true;
                    return;
                }
                // 这一个世界对不上任何子：当叶子问网络（不建新子）。
                slot.Moves = moves;
                slot.EndKind = 1;
                return;
            }
            int maxBefore = SampleWorlds ? MaxEntityId(state) : 0;   // 动作之前的最大实体号（新造的实体靠它认）
            bool acted;
            long stepStart = Profile ? Stopwatch.GetTimestamp() : 0;
            try { acted = Runner.Act(state, toPlay); }
            catch (Exception) { acted = false; }
            if (Profile) ProfileStepTicks += Stopwatch.GetTimestamp() - stepStart;
            if (!acted) { slot.Voided = true; _actRejects++; return; }   // 引擎拒绝：这个槽作废
            // 映射登记在【被进入的子】上：子的 Task 是建子那个世界里的原型，toPlay 是这个世界里同一个动作——
            // 两个才是同一个动作的两份实体号（父节点的 Task 是进入父节点的另一个动作，比不上）。
            if (SampleWorlds) RegisterPath(slot, child, state, toPlay, maxBefore);
            // 虚损失：占住这条边，同一波后面的模拟由此岔开。
            child.Visits++;
            child.ValueSum -= 1.0;
            child.VirtualVisits++;
            slot.VirtualLosses.Add(child);
            slot.Node = child;
            if (++steps >= MaxDescentSteps)
            {
                slot.EndKind = 4;
                slot.EndValue = 0.5;   // 截断防线：按平局回传
                return;
            }
        }
    }

    /// <summary>撤掉一个槽走过的全部虚损失。</summary>
    private static void RemoveVirtualLoss(WaveSlot slot)
    {
        foreach (Node edge in slot.VirtualLosses)
        {
            edge.Visits--;
            edge.ValueSum += 1.0;
            edge.VirtualVisits--;
        }
        slot.VirtualLosses.Clear();
    }

    /// <summary>根上建子（不抽世界的第 3 步路径）：传入的合法清单对进这个世界的合法清单，评一次拿先验建子。
    /// 对不上的动作是「树外动作」，没有子。评估抛异常返回 false（这个槽作废）。</summary>
    private bool ExpandRoot(WaveSlot slot, List<PlayerTask> moves)
    {
        var matched = new List<PlayerTask>(_legal.Count);
        var indexes = new List<int>(_legal.Count);
        for (int i = 0; i < _legal.Count; i++)
        {
            PlayerTask match = MatchTask(moves, _legal[i]);
            if (match == null) continue;
            matched.Add(match);
            indexes.Add(i);
        }
        if (matched.Count == 0)
        {
            // 边缘情况（注释钉住，不改行为）：只有真实决定的合法清单和这个世界的合法清单连一个「同身份」
            // 动作都不共享时才到得了这里（正常流程两份清单来自同一个局面）。这一次模拟照样完成——RunWave 里
            // Completed++，但没有任何根子被访问，钉住的「候选访问数的和 = 根的访问数」在这条边上开口子。
            // 之后每次模拟都在根上当叶子问网络（根已 Expanded、无子，值回传到根），ChosenIndex 读出来是 -1，
            // MctsPolicy 于是按 "the search produced nothing" 退回合法清单第一项。
            _root.Expanded = true;
            return true;
        }
        long evalStart = Stopwatch.GetTimestamp();
        EvaluatorResult result;
        Observation rootObservation = null;
        try
        {
            rootObservation = Observation.Build(slot.State, slot.CopyPlayer, matched);
            result = _evaluator.Evaluate(new Observation[] { rootObservation })[0];
        }
        catch (Exception)
        {
            return false;
        }
        _evalTicks += Stopwatch.GetTimestamp() - evalStart;
        _rootUnseen |= result.Unseen != 0;
        _rootUnindexed = Math.Max(_rootUnindexed, rootObservation.UnindexedCards);
        float[] priors = Priors(result.Logits, matched.Count);
        // 根噪声（SOLOSTONE_ROOT_NOISE=1）：p = (1−ε)·prior + ε·Dir(α) 掺进先验；ε=0（或 α≤0）时 MixRootNoise
        // 返回 null，这里走原路径——逐位等于关。
        // out 变量先声明再传：三元真分支里的内联 out 声明在假分支不算已赋值（CS0165）。
        float[] noisedPriors = null;
        double[] noisedLogits = RootNoise ? MixRootNoise(priors, matched.Count, out noisedPriors) : null;
        if (noisedPriors != null) priors = noisedPriors;
        if (Gumbel)
        {
            // 根这次评估的 logits 是按 matched 对的（先验也按它铺）：对回传入合法清单的下标，Gumbel 候选按它打分。
            // 噪声开着时换成混合后的 logit（softmax 回概率即混合先验）——候选、halving、终选和改进策略都吃噪声。
            _rootLogitsByLegal = new float[_legal.Count];
            Array.Fill(_rootLogitsByLegal, float.NegativeInfinity);
            for (int k = 0; k < matched.Count; k++)
                _rootLogitsByLegal[indexes[k]] = noisedLogits != null ? (float)noisedLogits[k]
                    : result.Logits != null && k < result.Logits.Length ? result.Logits[k] : float.NegativeInfinity;
        }
        for (int k = 0; k < matched.Count; k++)
            _root.Children.Add(new Node { Parent = _root, Task = matched[k], ActionIndex = indexes[k], ActorId = matched[k].Controller.PlayerId, Prior = priors[k] });
        _root.Expanded = true;
        InitGumbelCandidates();
        return true;
    }

    /// <summary>根上建子（抽世界的路径）：构造器那次评估已经给了先验和 belief，这里不再评根——把这个世界的
    /// 合法清单按身份键对进来，核对根方观察编码装世界前后一字不差，然后按 legal 的下标建子。
    /// 对不上的动作没有子（这一次模拟里不选）。观察编码对不上时按空根的边缘情况收尾并计 InstallFailures
    /// （不走作废——那会让下一次模拟从头建根、再失败，`while (!Done)` 的调用方没有护栏会永转）。</summary>
    private bool ExpandRootOfWorld(WaveSlot slot, List<PlayerTask> moves)
    {
        var matched = new List<PlayerTask>(_legal.Count);
        var indexes = new List<int>(_legal.Count);
        for (int i = 0; i < _legal.Count; i++)
        {
            PlayerTask match = MatchTaskOfWorld(slot, moves, _legal[i]);
            if (match == null) continue;
            matched.Add(match);
            indexes.Add(i);
        }
        if (matched.Count == 0)
        {
            // 和不抽世界的路径同一条边缘情况：这一次模拟照样完成（见 ExpandRoot 的注释）。
            _root.Expanded = true;
            return true;
        }
        // 装世界前后的编码核对只在本次搜索第一个装成功的槽上做（其余槽 ObsBeforeInstall 为 null，不核对也不算失败）。
        if (slot.ObsBeforeInstall != null
            && !slot.ObsBeforeInstall.SequenceEqual(Observation.Build(slot.State, slot.CopyPlayer, matched).Bytes()))
        {
            _installFailures++;   // 原因记「world install」：编码核对不过，世界和根方看得见的对不上
            _root.Expanded = true;
            return true;
        }
        // 先验从构造器那一次根评估出：softmax 铺满整份 legal，再按匹配上的下标取（对不上的动作没有子）。
        // 根噪声开着时在整份 legal 上掺（对不上的动作拿不到候选位，噪声份量随子缺席，和先验和 < 1 的已知偏差同族），
        // 根 logit 一并换成混合后的——Gumbel 候选打分吃同一份噪声。ε=0/α≤0 时 MixRootNoise 返回 null，走原路径。
        float[] full = Priors(_rootLogits, _legal.Count);
        float[] noisedFull = null;
        double[] worldNoised = RootNoise ? MixRootNoise(full, _legal.Count, out noisedFull) : null;
        if (noisedFull != null)
        {
            full = noisedFull;
            _rootLogitsByLegal = new float[_legal.Count];
            for (int i = 0; i < _legal.Count; i++) _rootLogitsByLegal[i] = (float)worldNoised[i];
        }
        for (int k = 0; k < matched.Count; k++)
        {
            string[] parts = KeyParts(slot, matched[k]);
            _root.Children.Add(new Node
            {
                Parent = _root, Task = matched[k], ActionIndex = indexes[k],
                ActorId = matched[k].Controller.PlayerId, Prior = full[indexes[k]],
                KeyParts = parts, Key = string.Join(":", parts),
            });
        }
        _root.Expanded = true;
        InitGumbelCandidates();
        return true;
    }

    /// <summary>叶子（建子/不建子）的先验在批评估返回后由 RunWave 处理；这里没有单叶路径。</summary>

    /// <summary>已展开的节点：在「这个世界」的合法清单里能对上的子中按 PUCT 选。
    /// 先访问后利用（自博弈退化修复的两条铁则）：
    /// ① 还有一次都没访问过的子时，先按先验挑它们（平票取清单靠前的）——第一波根访问数还是 0、探索项为 0，
    /// 旧写法在这里全平票按清单序通吃，而 END_TURN 恒在合法清单 0 号，整波访问全落它身上。
    /// ② q 只认真值：扣掉在飞的虚损失；还没有真值的子（从没访问过的，或这一波里只被虚损失占住边的）按 FPU
    /// 用父节点的真值均值起底（父节点也没有真值时 0.5），不再按 0（未访问）或 −1（只剩虚损失）计分——
    /// 旧写法里整波被占的候选全按 −1 平票，又落回清单顺序。同分的候选先验高的优先（再同取清单靠前的）。
    /// 波内岔开的语义不变：真值均值的子按均值竞争，探索项随波内访问衰减把后面的模拟推向别的线。
    /// Q = 真值均值（子行动方不是根方取 1 − Q），U = Exploration × Prior × √ln(父访问) / (1 + 子访问)。
    /// 拒答的子跳过（可匹配的子全部拒答时 slot.AllRefused，Descend 按 EndKind 5 收尾）。一个都对不上返回 null。</summary>
    private Node SelectForSlot(WaveSlot slot, Node node, List<PlayerTask> moves, out PlayerTask toPlay)
    {
        // 根自己的 Visits 到波末回传才涨（根没有入边收虚损失），波内恒 0 会把探索项压成 0、全按先验决胜；
        // 波内用子的访问数和当分母（回传完成后它本来就等于根的 Visits）。非根节点的 Visits 在下行时就吃虚损失，直接用。
        int parentN = node.Visits;
        if (ReferenceEquals(node, _root))
            foreach (Node child in node.Children) parentN += child.Visits;
        double sqrtLog = Math.Sqrt(Math.Log(Math.Max(1, parentN)));
        // FPU 的父均值：父节点自己的真值均值（扣掉它身上在飞的虚损失），还没有真值按 0.5（根方视角）。
        double parentRealVisits = node.Visits - node.VirtualVisits;
        double parentMean = parentRealVisits > 0 ? (node.ValueSum + node.VirtualVisits) / parentRealVisits : 0.5;
        Node best = null, untried = null;
        PlayerTask bestTask = null, untriedTask = null;
        double bestScore = double.NegativeInfinity;
        float bestPrior = -1f, untriedPrior = -1f;
        int matchable = 0, refused = 0;

        void Consider(Node child, PlayerTask match)
        {
            matchable++;
            if (child.Refused) { refused++; return; }   // 拒答边剪出后续选择：它的 Visits 停在 0，不跳过会被「先访问后利用」反复挑中
            // ① 先访问后利用：一次都没访问过的子按先验挑（平票取清单靠前的——建子次序即清单序）。
            if (child.Visits == 0)
            {
                if (child.Prior > untriedPrior) { untriedPrior = child.Prior; untried = child; untriedTask = match; }
                return;
            }
            // ② q 只认真值（扣在飞虚损失）；还没有真值的子按 FPU 用父均值起底。
            double realVisits = child.Visits - child.VirtualVisits;
            double q = realVisits > 0 ? (child.ValueSum + child.VirtualVisits) / realVisits : parentMean;
            if (child.ActorId != _rootPlayerId) q = 1.0 - q;
            double u = Exploration * child.Prior * sqrtLog / (1 + child.Visits);
            double score = q + u;
            if (score > bestScore || (score == bestScore && child.Prior > bestPrior))
            {
                bestScore = score;
                bestPrior = child.Prior;
                best = child;
                bestTask = match;
            }
        }

        if (!SampleWorlds)
        {
            foreach (Node child in node.Children)
            {
                PlayerTask match = MatchTask(moves, child.Task);
                if (match != null) Consider(child, match);   // 新世界里对不上的动作这一次不选
            }
        }
        else
        {
            // 抽世界的路径：这个世界的每份合法动作算一次身份键（原型空间），清单里靠前的同键动作先占位。
            var byKey = new Dictionary<string, PlayerTask>(moves.Count, StringComparer.Ordinal);
            long keyStart = Profile ? Stopwatch.GetTimestamp() : 0;
            foreach (PlayerTask t in moves)
            {
                string key = string.Join(":", KeyParts(slot, t));
                if (!byKey.ContainsKey(key)) byKey[key] = t;
            }
            if (Profile) ProfileKeyTicks += Stopwatch.GetTimestamp() - keyStart;
            foreach (Node child in node.Children)
            {
                if (byKey.TryGetValue(child.Key, out PlayerTask match))
                    Consider(child, match);   // 这一个世界里对不上的动作这一次不选
            }
        }
        slot.AllRefused = matchable > 0 && matchable == refused;   // 可匹配的子全部拒答：Descend 按 EndKind 5 收尾
        if (untried != null) { best = untried; bestTask = untriedTask; }
        toPlay = bestTask;
        return best;
    }

    // —— Gumbel 根目标（round-6；非根一律维持上面的 PUCT）——

    /// <summary>根上建候选集（根展开收尾时调一次；Gumbel 关或根上没有子就不建）：k = max(2, min(16, 子数))，按
    /// 「logit + g」从子序里取 top-k（平票取子序）。g 从种子自带的独立 splitmix64 流出（派生常数另起一组，
    /// 克隆/抽世界那条流的抽样计数不受影响）。同时按 (k, 模拟数) 建好 halving 的 considered_visit 序列表。
    /// 候选集整个搜索一份：Gumbel 噪声和 logit 都不随后续模拟变，变的只有候选的访问数和 completedQ。</summary>
    private void InitGumbelCandidates()
    {
        if (!Gumbel || _root.Children.Count == 0) return;
        var rng = new SplitMix64(unchecked((ulong)(_seedBase * GumbelSeedC) + (ulong)GumbelSeedD));
        int count = _root.Children.Count;
        int k = Math.Min(count, Math.Max(2, Math.Min(16, count)));
        var gumbel = new double[count];
        for (int i = 0; i < count; i++) gumbel[i] = GumbelDraw(rng);
        _candidates = new List<Node>(k);
        _candidateGumbel = new double[k];
        _candidateLogits = new double[k];
        var used = new bool[count];
        for (int c = 0; c < k; c++)
        {
            int best = -1;
            double bestScore = double.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                if (used[i]) continue;
                double score = LogitAt(_root.Children[i].ActionIndex) + gumbel[i];
                if (score > bestScore) { bestScore = score; best = i; }
            }
            if (best < 0)
                for (int i = 0; i < count; i++)
                    if (!used[i]) { best = i; break; }   // 分数全是 −∞（没有 logit 的 V 模型）：按子序补位
            used[best] = true;
            _candidates.Add(_root.Children[best]);
            _candidateLogits[c] = LogitAt(_root.Children[best].ActionIndex);
            _candidateGumbel[c] = gumbel[best];
        }
        _halvingSchedule = BuildHalvingSchedule(k, _simulations);
    }

    /// <summary>根上的 Gumbel 选择（非根仍走 SelectForSlot 的 PUCT）：按 halving 序列取这一步的 considered_visit，
    /// 在「访问数恰等」的可匹配候选里取 max(logit+g+c_visit·completedQ)（mctx score_considered 的口径，压
    /// low_logit）；这个世界对不上的候选和拒答的候选跳过。没有恰等的可匹配者时在可匹配者里降级取访问最少的
    /// （同访问数取分高的）——按分取会让同一个候选被反复挑中、其余的直到尝试上限都拿不到访问；保住「每个完成的
    /// 模拟恰好访问一个根子」。可匹配者全部拒答时 slot.AllRefused（Descend 按 EndKind 5 收尾）；一个都对不上返回 null
    /// （当叶子问网络，同 SelectForSlot 的合同）。这一步已发出的候选访问数当序列下标（含在飞虚损失占住的，
    /// 波内串行处理，同一个种子和模拟数走出同一棵树）。</summary>
    private Node SelectRootForSlot(WaveSlot slot, List<PlayerTask> moves, out PlayerTask toPlay)
    {
        toPlay = null;
        int k = _candidates.Count;
        int simIndex = 0;
        for (int i = 0; i < k; i++) simIndex += _candidates[i].Visits;
        int consideredVisit = _halvingSchedule[Math.Min(simIndex, _halvingSchedule.Length - 1)];
        double parentMean = RootParentMean();
        // 抽世界路径的身份键一张表（同 SelectForSlot：每份合法动作算一次键，同键取靠前的），候选拿键查。
        Dictionary<string, PlayerTask> byKey = null;
        if (SampleWorlds)
        {
            byKey = new Dictionary<string, PlayerTask>(moves.Count, StringComparer.Ordinal);
            long keyStart = Profile ? Stopwatch.GetTimestamp() : 0;
            foreach (PlayerTask t in moves)
            {
                string key = string.Join(":", KeyParts(slot, t));
                if (!byKey.ContainsKey(key)) byKey[key] = t;
            }
            if (Profile) ProfileKeyTicks += Stopwatch.GetTimestamp() - keyStart;
        }
        Node eligible = null, nextBest = null;
        PlayerTask eligibleTask = null, nextBestTask = null;
        double eligibleScore = double.NegativeInfinity, nextBestScore = double.NegativeInfinity;
        int nextBestVisits = 0, matchable = 0;
        for (int i = 0; i < k; i++)
        {
            Node child = _candidates[i];
            PlayerTask match = byKey != null
                ? byKey.TryGetValue(child.Key, out PlayerTask found) ? found : null
                : MatchTask(moves, child.Task);
            if (match == null) continue;   // 这个世界打不出这个候选：跳过
            matchable++;
            if (child.Refused) continue;   // 拒答边剪出后续选择
            double score = Math.Max(GumbelLowLogit, _candidateLogits[i] + _candidateGumbel[i] + CVisit * CompletedQ(child, parentMean));
            if (child.Visits == consideredVisit && score > eligibleScore)
            {
                eligibleScore = score; eligible = child; eligibleTask = match;
            }
            if (nextBest == null || child.Visits < nextBestVisits || (child.Visits == nextBestVisits && score > nextBestScore))
            {
                nextBestScore = score; nextBestVisits = child.Visits; nextBest = child; nextBestTask = match;
            }
        }
        slot.AllRefused = matchable > 0 && nextBest == null;
        if (eligible != null) { toPlay = eligibleTask; return eligible; }
        if (nextBest != null) { toPlay = nextBestTask; return nextBest; }   // halving 降级：没有恰等的可匹配者，访问最少的先
        return null;
    }

    /// <summary>Gumbel 的终选：候选集上 argmax logit+g+c_visit·completedQ（σ 单调，argmax 用原始分；平票取候选序）。
    /// 没有候选（根没展开/空根边缘）或一次模拟都没完成（根访问数 0）时 -1。</summary>
    private int GumbelChosenIndex()
    {
        if (_candidates == null || _root.Visits == 0) return -1;
        double parentMean = RootParentMean();
        int best = -1;
        double bestScore = double.NegativeInfinity;
        for (int i = 0; i < _candidates.Count; i++)
        {
            Node child = _candidates[i];
            if (child.ActionIndex < 0 || child.ActionIndex >= _legal.Count) continue;
            if (child.Refused && child.Visits == 0) continue;   // 没有真值的拒答候选不进终选（拒答前完成的访问照算）
            double score = Math.Max(GumbelLowLogit, _candidateLogits[i] + _candidateGumbel[i] + CVisit * CompletedQ(child, parentMean));
            if (score > bestScore) { bestScore = score; best = child.ActionIndex; }
        }
        return best;
    }

    /// <summary>候选的 completedQ（做选择的根方视角）：真值均值（扣在飞虚损失，同 SelectForSlot 的铁则②），
    /// 还没有真值的子按根均值 FPU 起底（根也没有真值按 0.5）；行动方不是根方的子取 1 − Q——对手选自己最大的
    /// 等于根方最小的（SelectForSlot 同一条翻转）。</summary>
    private double CompletedQ(Node child, double parentMean)
    {
        double realVisits = child.Visits - child.VirtualVisits;
        double q = realVisits > 0 ? (child.ValueSum + child.VirtualVisits) / realVisits : parentMean;
        if (child.ActorId != _rootPlayerId) q = 1.0 - q;
        return q;
    }

    /// <summary>根的真值均值（completedQ 的 FPU 起底值；扣在飞虚损失，还没有真值按 0.5）。</summary>
    private double RootParentMean()
    {
        double realVisits = _root.Visits - _root.VirtualVisits;
        return realVisits > 0 ? (_root.ValueSum + _root.VirtualVisits) / realVisits : 0.5;
    }

    /// <summary>传入合法清单下标的根 logit（Gumbel 打分用）：没有根评估、动作没对上、logits 被上限截断、NaN 都是
    /// −∞——负无穷永远进不了候选 top-k，改进策略里权重为 0（非候选的动作最后按 1 质量抬底）。</summary>
    private double LogitAt(int legalIndex)
    {
        if (_rootLogitsByLegal == null || legalIndex < 0 || legalIndex >= _rootLogitsByLegal.Length) return double.NegativeInfinity;
        float logit = _rootLogitsByLegal[legalIndex];
        return float.IsNaN(logit) ? double.NegativeInfinity : logit;
    }

    /// <summary>sequential halving 的 considered_visit 序列（mctx seq_halving.get_sequence_of_considered_visits 同一
    /// 算法）：第 t 个模拟访问「访问数恰为 sequence[t]」的候选。候选一个时没有 halving，每个模拟顺次抬高门槛；
    /// 多个时按轮生成——每轮每个在选候选先拿 extra = max(1, n/(log2(k)·在选数)) 次、再把在选集合减半（减到 2 个
    /// 后在它们之间轮流分），直到预算排满。访问数恰等的候选可能一个都对不上（抽世界的世界缺那步棋）：降级路
    /// 在 <see cref="SelectRootForSlot"/>。</summary>
    private static int[] BuildHalvingSchedule(int considered, int simulations)
    {
        var sequence = new int[simulations];
        if (considered <= 1)
        {
            for (int t = 0; t < simulations; t++) sequence[t] = t;
            return sequence;
        }
        int log2max = (int)Math.Ceiling(Math.Log2(considered));
        var visits = new int[considered];
        int num = considered;
        int at = 0;
        while (at < simulations)
        {
            int extra = Math.Max(1, simulations / (log2max * num));
            for (int e = 0; e < extra && at < simulations; e++)
            {
                for (int i = 0; i < num && at < simulations; i++)
                    sequence[at++] = visits[i];
                for (int i = 0; i < num; i++) visits[i]++;
            }
            num = Math.Max(2, num / 2);
        }
        return sequence;
    }

    /// <summary>改进策略的混合分布与它的量化计数（Gumbel 路径的样本答案和读数，<see cref="VisitCounts"/> /
    /// <see cref="ImprovedPolicy"/> 的共同计算）：候选上先算 σ(logit+g+c_visit·completedQ)，再与访问分布按
    /// ratio = n/(n+exp(logits_mean)) 加权（论文口径的混合比；logits_mean 是候选 logit 的 log-mean-exp，
    /// n = 候选访问数和；n 为 0 或没有 logit 时纯 σ）。量化 ×256：floor 加最大余数法（和恰 256，余数按小数
    /// 部分降序、平票取候选序），最后把 0 质量的合法动作抬到 1（「无一合法动作为 0 质量」）；没有真值的拒答候选例外——
    /// 拒答且一次访问都没完成的候选不进混合、访问数和 logit 均值，量化计数留 0（没有真值的边分不到质量，也不抬底）；
    /// 拒答前已经有完成访问的候选照算（它的 completedQ 是真值）。候选集本身不改（根展开时建的，先于任何拒答），
    /// 只在打分处掩。counts 和 policy 按传入合法清单对齐；没有这样的候选时不写（调用方初始化的数组本来就是 0——
    /// 退回的决定照实写）。</summary>
    private void ComputeImproved(int[] counts, float[] policy)
    {
        int k = _candidates?.Count ?? 0;
        if (k == 0) return;
        var live = new List<int>(k);
        for (int i = 0; i < k; i++) if (!_candidates[i].Refused || _candidates[i].Visits > 0) live.Add(i);
        int m = live.Count;
        if (m == 0) return;
        double parentMean = RootParentMean();
        var scores = new double[m];
        double maxScore = double.NegativeInfinity;
        for (int j = 0; j < m; j++)
        {
            int i = live[j];
            scores[j] = _candidateLogits[i] + _candidateGumbel[i] + CVisit * CompletedQ(_candidates[i], parentMean);
            if (scores[j] > maxScore) maxScore = scores[j];
        }
        var weights = new double[m];
        double weightSum = 0;
        for (int j = 0; j < m; j++)
        {
            weights[j] = double.IsNegativeInfinity(maxScore) ? 1.0 : Math.Exp(scores[j] - maxScore);
            weightSum += weights[j];
        }
        // 混合比：n 越大越信 σ（搜索的答案），logits_mean 越大越信访问数（先验本就强时少改）。论文（Danihelka 2022）
        // 的改进策略就是「σ 分量随预算增长、访问分量退场」这个结构；mctx 的 action_weights 只用 softmax(logit+completedQ)
        // 不掺 g 和访问数，这里的常数按计划定的论文形钉，round-6 若要逐字对齐伪代码再校。
        double n = 0, maxLogit = double.NegativeInfinity, logitSum = 0;
        for (int j = 0; j < m; j++)
        {
            n += _candidates[live[j]].Visits;
            double logit = _candidateLogits[live[j]];
            if (logit > maxLogit) maxLogit = logit;
        }
        if (double.IsNegativeInfinity(maxLogit)) maxLogit = 0;   // 没有 logit（V 模型）：exp 项全按 1 算
        for (int j = 0; j < m; j++)
            if (!double.IsNegativeInfinity(_candidateLogits[live[j]]))
                logitSum += Math.Exp(_candidateLogits[live[j]] - maxLogit);
        double ratio = 1.0;
        if (n > 0 && logitSum > 0)
        {
            double logitsMean = maxLogit + Math.Log(logitSum / m);
            ratio = n / (n + Math.Exp(logitsMean));
        }
        var mixed = new double[m];
        for (int j = 0; j < m; j++)
            mixed[j] = ratio * (weights[j] / weightSum) + (1 - ratio) * (n > 0 ? _candidates[live[j]].Visits / n : 0.0);
        // 量化 ×256：floor + 最大余数法（Σ floor ≤ 256 ≤ Σ floor + m，余数分得完）。
        var order = new int[m];
        var baseCounts = new int[m];
        int assigned = 0;
        for (int j = 0; j < m; j++)
        {
            order[j] = j;
            baseCounts[j] = Math.Max(0, (int)Math.Floor(mixed[j] * 256.0));
            assigned += baseCounts[j];
        }
        Array.Sort(order, (a, b) =>
        {
            int byFraction = (mixed[b] * 256.0 - baseCounts[b]).CompareTo(mixed[a] * 256.0 - baseCounts[a]);
            return byFraction != 0 ? byFraction : a.CompareTo(b);
        });
        for (int r = 0; r < 256 - assigned && r < m; r++) baseCounts[order[r]]++;
        for (int j = 0; j < m; j++)
        {
            int legalIndex = _candidates[live[j]].ActionIndex;
            if (legalIndex >= 0 && legalIndex < counts.Length)
            {
                counts[legalIndex] = Math.Max(1, baseCounts[j]);
                policy[legalIndex] = (float)mixed[j];
            }
        }
        for (int j = 0; j < counts.Length; j++)
            if (counts[j] == 0 && !(m < k && CandidateRefusedAt(j))) counts[j] = 1;   // 非候选（和 0 质量的候选）抬到 1：训练侧归一前没有 0 质量；没有真值的拒答候选留 0
    }

    /// <summary>这个合法下标上是不是一个没有真值的拒答候选（只在候选集里有这样的候选时才查——没有时抬底路径和原来一样）。</summary>
    private bool CandidateRefusedAt(int legalIndex)
    {
        foreach (Node child in _candidates)
            if (child.Refused && child.Visits == 0 && child.ActionIndex == legalIndex) return true;
        return false;
    }

    /// <summary>一条 Gumbel(0,1) 噪声：g = −ln(−ln u)，u 从 splitmix64 流出（压到开区间，0 的概率 2⁻⁵³ 也不落 −∞）。</summary>
    private static double GumbelDraw(SplitMix64 rng)
    {
        double u = rng.NextDouble();
        if (u <= 0) u = 1.0 / 9007199254740992.0;
        return -Math.Log(-Math.Log(u));
    }

    // —— 根 Dirichlet 噪声 + 终选温度采样（见类摘要的探索开关段；两条独立 splitmix64 流，缺省全关）——

    /// <summary>根噪声的混合（RootNoise 开且 ε &gt; 0、α &gt; 0 时在根展开处调）：p = (1−ε)·prior + ε·Dir(α)，
    /// 作用在概率上；noised 带回混合后的先验（建子的 Prior），返回 log p 作为混合后的根 logit——Gumbel 的候选、
    /// halving、终选和改进策略都在 logit 域走，softmax 回概率即混合先验，PUCT 也吃同一份（open_spiel alpha_zero
    /// 在先验上掺噪声再取 log 的同形）。不掺（ε ≤ 0 / α ≤ 0）返回 null，调用点照原路径走——ε=0 逐位等于关。
    /// Dir(α) 从种子的独立 splitmix64 流出（<see cref="NoiseSeedC"/>/<see cref="NoiseSeedD"/>）：同种子同参数
    /// 两次一致；期望值 E[Dir(α)] = 1/n 与 α 无关，掺噪声不改先验的期望。p 为 0 的分量（先验被掩成 0 且噪声
    /// 分量下溢）log 成 −∞，Gumbel 打分那里本来就有 low_logit 的夹底，不出 NaN。</summary>
    private double[] MixRootNoise(float[] priors, int count, out float[] noised)
    {
        noised = null;
        double eps = NoiseEps, alpha = NoiseAlpha;
        if (!(eps > 0) || !(alpha > 0)) return null;
        double[] dir = DirichletDraw(count, alpha);
        if (dir == null) return null;
        noised = new float[count];
        var logits = new double[count];
        for (int i = 0; i < count; i++)
        {
            double p = (1.0 - eps) * priors[i] + eps * dir[i];
            noised[i] = (float)p;
            logits[i] = Math.Log(p);
        }
        return logits;
    }

    /// <summary>一条 Dir(α)（n 个分量）：n 个独立 Γ(α,1) 的 log 抽出、减最大分量再 exp 归一（log-sum-exp）——
    /// α→0 时非最大分量按本意下溢成 0（退化到随机顶点），α 大时分量趋同（接近均匀），两条路都不出 NaN。
    /// 全部分量 −∞（理论到不了：U 不落 0）或和为 0 时返回 null，调用方按「不掺」收尾。</summary>
    private double[] DirichletDraw(int count, double alpha)
    {
        var rng = new SplitMix64(unchecked((ulong)(_seedBase * NoiseSeedC) + (ulong)NoiseSeedD));
        var logs = new double[count];
        double max = double.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            logs[i] = GammaLog(rng, alpha);
            if (logs[i] > max) max = logs[i];
        }
        if (double.IsNegativeInfinity(max)) return null;
        var dir = new double[count];
        double sum = 0;
        for (int i = 0; i < count; i++)
        {
            dir[i] = Math.Exp(logs[i] - max);
            sum += dir[i];
        }
        if (!(sum > 0) || double.IsNaN(sum)) return null;
        for (int i = 0; i < count; i++) dir[i] /= sum;
        return dir;
    }

    /// <summary>ln Γ(α,1) 的一次抽样（Marsaglia-Tsang 2000）：α ≥ 1 直接取 ln(d·vᵈ) 的接受值；α &lt; 1 走 boost
    /// Γ(α+1)·U^(1/α)，log 域就是 lnΓ(α+1) 那条递归加 ln(U)/α。正态用 Box-Muller（splitmix64 的两个均匀数）。
    /// 拒绝步在流上多抽——同种子重放同一次数，逐位一致。</summary>
    private static double GammaLog(SplitMix64 rng, double alpha)
    {
        if (alpha < 1.0)
        {
            double boosted = GammaLog(rng, alpha + 1.0);
            double u = rng.NextDouble();
            if (u <= 0) u = 1.0 / 9007199254740992.0;
            return boosted + Math.Log(u) / alpha;
        }
        double d = alpha - 1.0 / 3.0;
        double c = 1.0 / Math.Sqrt(9.0 * d);
        while (true)
        {
            double x = NormalDraw(rng);
            double v = 1.0 + c * x;
            if (v <= 0) continue;
            double u = rng.NextDouble();
            if (u <= 0) u = 1.0 / 9007199254740992.0;
            double vCube = v * v * v;
            if (Math.Log(u) < 0.5 * x * x + d - d * vCube + d * Math.Log(vCube))
                return Math.Log(d * vCube);
        }
    }

    /// <summary>一条标准正态（Box-Muller：两个均匀数，u1 压到开区间防 ln(0)；只取 cos 分量，sin 分量丢弃换简单）。</summary>
    private static double NormalDraw(SplitMix64 rng)
    {
        double u1 = rng.NextDouble();
        if (u1 <= 0) u1 = 1.0 / 9007199254740992.0;
        double u2 = rng.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
    }

    /// <summary>温度终选对这一次决定生效吗：τ &gt; 0，且（MOVES = 0 全程，或这是每局前 MOVES 个决定之一——
    /// 局号见 <see cref="PickTempMoveIndex"/>，MctsPolicy 按局数好传入）。</summary>
    private bool PickTempActive() =>
        PickTemp > 0 && (PickTempMoves <= 0 || PickTempMoveIndex < PickTempMoves);

    /// <summary>温度终选的抽签：从根子的原始访问分布 p_i ∝ visits^(1/τ) 抽一个（访问分布＝原始访问数那份——
    /// Gumbel 开时只有候选有访问，抽签自然只在候选里）。权重在 log 域算（ln visits / τ 再减最大）小 τ 不溢出；
    /// 抽签流的派生常数另起一组（<see cref="PickSeedC"/>/<see cref="PickSeedD"/>），同种子同访问态重放同一签。
    /// 签只在第一次读时抽一次并缓存：ChosenIndex 会被读多次（MctsPolicy 一条语句读两回），返回的是同一个动作。
    /// 没有访问过的子权重为 0 永不被抽中；一次模拟都没完成（没有带访问的子）返回 -1，调用方照旧退回。</summary>
    private int PickTempDraw()
    {
        if (_pickDrawn) return _pickIndex;
        _pickDrawn = true;
        _pickIndex = -1;
        var picks = new List<int>();
        var weights = new List<double>();
        double maxLog = double.NegativeInfinity;
        foreach (Node child in _root.Children)
        {
            if (child.ActionIndex < 0 || child.ActionIndex >= _legal.Count || child.Visits <= 0) continue;
            double logWeight = Math.Log(child.Visits) / PickTemp;
            if (logWeight > maxLog) maxLog = logWeight;
            picks.Add(child.ActionIndex);
            weights.Add(logWeight);
        }
        if (picks.Count == 0) return -1;
        double total = 0;
        for (int i = 0; i < weights.Count; i++)
        {
            weights[i] = Math.Exp(weights[i] - maxLog);
            total += weights[i];
        }
        var rng = new SplitMix64(unchecked((ulong)(_seedBase * PickSeedC) + (ulong)PickSeedD));
        double draw = rng.NextDouble() * total;
        int at = 0;
        for (; at < picks.Count - 1; at++)
        {
            draw -= weights[at];
            if (draw < 0) break;
        }
        _pickIndex = picks[at];
        return _pickIndex;
    }


    /// <summary>splitmix64（和 WorldSampler 里那条同族的流；这里喂 Gumbel、根 Dirichlet 噪声和终选温度三条
    /// 派生流，各用各的种子常数，不碰克隆/抽世界的派生流，两边钉住的抽样计数互不影响）。</summary>
    private sealed class SplitMix64
    {
        private ulong _state;

        public SplitMix64(ulong seed) => _state = seed;

        public ulong Next()
        {
            _state += 0x9E3779B97F4A7C15UL;
            ulong z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>[0, 1) 的小数（53 位）。</summary>
        public double NextDouble() => (Next() >> 11) * (1.0 / (1UL << 53));
    }

    /// <summary>在一份合法列表里找到与树节点记录的任务「同身份」的动作（同一个世界换个实体清单；第 3 步路径）。</summary>
    private static PlayerTask MatchTask(IReadOnlyList<PlayerTask> legal, PlayerTask prototype)
    {
        if (prototype == null) return null;
        string key = TaskKey(prototype);
        foreach (var t in legal)
            if (TaskKey(t) == key) return t;
        // 回退：同类型且同源同目标。
        foreach (var t in legal)
        {
            if (t.PlayerTaskType != prototype.PlayerTaskType) continue;
            if (t.Source?.Id != prototype.Source?.Id) continue;
            if (t.Target?.Id != prototype.Target?.Id) continue;
            return t;
        }
        return null;
    }

    private static string TaskKey(PlayerTask task)
    {
        if (task is ChooseTask choose)
            return $"C:{task.Controller.PlayerId}:{task.PlayerTaskType}:{string.Join(',', choose.Choices.OrderBy(x => x))}";
        return $"{task.Controller.PlayerId}:{task.PlayerTaskType}:{task.Source?.Id}:{task.Target?.Id}:{task.Source?.Card?.Id}";
    }

    /// <summary>抽世界的动作身份（spec §9）：控制者 : 任务类型 : 来源的身份 : 目标的身份（选择的编号）。
    /// 每个引用实体的身份取法——根方自己的实体、公开区（场上、墓地）的实体、对手暗区里身份标记在的牌：实体号；
    /// 对手暗区里的未知实体：卡牌 ID（不带位置——同一个手牌位在另一个世界里是别的牌）；
    /// 树里才出现的实体：实体号经路径映射换算成原型的实体号（键统一落在原型空间，跨世界直接比）。</summary>
    private string[] KeyParts(WaveSlot slot, PlayerTask task)
    {
        string controller = task.Controller.PlayerId.ToString();
        if (task is ChooseTask choose)
        {
            var parts = new string[2 + choose.Choices.Count];
            parts[0] = controller;
            parts[1] = "C";
            int i = 2;
            foreach (string token in choose.Choices
                         .Select(id => PartOf(slot, choose.Controller.Game.IdEntityDic.TryGetValue(id, out IPlayable chosen) ? chosen : null))
                         .OrderBy(x => x, StringComparer.Ordinal))
                parts[i++] = token;
            return parts;
        }
        return new[] { controller, task.PlayerTaskType.ToString(), PartOf(slot, task.Source), PartOf(slot, task.Target) };
    }

    /// <summary>一个被引用实体的身份记号（E 实体号 / K 卡牌 ID / - 没有）。</summary>
    private string PartOf(WaveSlot slot, IPlayable entity)
    {
        if (entity == null) return "-";
        int id = entity.Id;
        if (entity.Controller.PlayerId == _rootPlayerId) return "E" + Canonical(slot, id);
        switch (entity.Zone?.Type)
        {
            case Zone.HAND:
            case Zone.DECK:
            case Zone.SECRET:
                return HiddenZoneRules.KnownToOpponent(entity) ? "E" + Canonical(slot, id) : "K" + entity.Card.Id;
            default:
                // 公开区（场上、墓地）和侧基/其余区域按实体号；树里才出现的实体由 Canonical 落到原型空间。
                return "E" + Canonical(slot, id);
        }
    }

    /// <summary>把本世界的实体号换算成原型的实体号（路径映射反过来查：值 → 键）。换算掉了的计一次
    /// PathMapHits（跨世界靠映射对上的证据）；映射里没有就按原号。</summary>
    private int Canonical(WaveSlot slot, int id)
    {
        foreach (KeyValuePair<int, int> pair in slot.PathMap)
        {
            if (pair.Value != id) continue;
            if (pair.Key != id) slot.PathMapHits++;
            return pair.Key;
        }
        return id;
    }

    /// <summary>下行经过一个节点（动作执行成功）时登记路径映射（spec §9）：原型任务里的实体号 → 这个世界的
    /// 实体号（来源、目标、选择各一对）；动作新造出来的公开实体按第一次执行的次序配对（它召出来的随从）。
    /// 这张表一个槽一张，波走完就丢。</summary>
    private void RegisterPath(WaveSlot slot, Node node, Game state, PlayerTask played, int maxBefore)
    {
        PlayerTask prototype = node.Task;
        if (prototype != null)
        {
            if (prototype.Source != null && played.Source != null && prototype.Source.Id != played.Source.Id)
                slot.PathMap[prototype.Source.Id] = played.Source.Id;
            if (prototype.Target != null && played.Target != null && prototype.Target.Id != played.Target.Id)
                slot.PathMap[prototype.Target.Id] = played.Target.Id;
            if (prototype is ChooseTask a && played is ChooseTask b)
            {
                List<int> ka = a.Choices.OrderBy(x => x).ToList();
                List<int> kb = b.Choices.OrderBy(x => x).ToList();
                for (int i = 0; i < ka.Count && i < kb.Count; i++)
                    if (ka[i] != kb[i]) slot.PathMap[ka[i]] = kb[i];
            }
        }
        int[] created = CreatedSince(state, maxBefore);
        if (node.CreatedIds == null)
        {
            node.CreatedIds = created;   // 第一次执行：记下这次动作造出来的公开实体，给后面的世界配对
            return;
        }
        for (int i = 0; i < node.CreatedIds.Length && i < created.Length; i++)
            slot.PathMap[node.CreatedIds[i]] = created[i];
    }

    private static int MaxEntityId(Game state)
    {
        int max = 0;
        foreach (KeyValuePair<int, IPlayable> pair in state.IdEntityDic)
            if (pair.Key > max) max = pair.Key;
        return max;
    }

    /// <summary>动作执行之后新造出来、进了公开区（场上、墓地）的实体号（实体号在一个对局里单调递增）。</summary>
    private static int[] CreatedSince(Game state, int maxBefore)
    {
        var created = new List<int>();
        foreach (KeyValuePair<int, IPlayable> pair in state.IdEntityDic)
            if (pair.Key > maxBefore && pair.Value.Zone?.Type is Zone.PLAY or Zone.GRAVEYARD)
                created.Add(pair.Key);
        return created.ToArray();
    }

    /// <summary>抽世界的路径的匹配：按身份键在合法清单里找（靠前的先占位，同身份取清单靠前的）。
    /// 和第 3 步不同，这里没有「同类型同源同目标」的实体号回退——对手暗区的未知实体按卡牌 ID 认，
    /// 实体号回退会把不同世界里的不同牌错配上（spec §9 的身份规则）。</summary>
    private PlayerTask MatchTaskOfWorld(WaveSlot slot, IReadOnlyList<PlayerTask> legal, PlayerTask prototype)
    {
        if (prototype == null) return null;
        string key = string.Join(":", KeyParts(slot, prototype));
        foreach (var t in legal)
            if (string.Join(":", KeyParts(slot, t)) == key) return t;
        return null;
    }

    /// <summary>终局的真实结果，根方视角（1 / 0.5 / 0）。</summary>
    private double Terminal(Game state)
    {
        bool rootIsP1 = state.Player1.PlayerId == _rootPlayerId;
        if (state.Player1.PlayState == PlayState.WON) return rootIsP1 ? 1.0 : 0.0;
        if (state.Player2.PlayState == PlayState.WON) return rootIsP1 ? 0.0 : 1.0;
        return 0.5;
    }

    /// <summary>回传：沿 Parent 链把根方视角的值累进 ValueSum、Visits++。</summary>
    private static void Backup(Node node, double value)
    {
        for (Node at = node; at != null; at = at.Parent)
        {
            at.Visits++;
            at.ValueSum += value;
        }
    }

    /// <summary>动作分数的 softmax（只对前 count 个；logits 已带 −1e9 掩码，溢出下溢为 0）。
    /// 没有分数（null：模型没有策略头，V 模型只有价值头——先验均匀，截断值仍是价值头）或全被掩掉时均匀，
    /// 均匀支计一次 <see cref="UniformPriors"/>（引擎替网络填的先验；无策略头模型的合法路径，V 模型 proof 钉着）。
    /// 分数短于 count（动作被 512 的上限截断）时尾部的先验是 0。</summary>
    private float[] Priors(float[] logits, int count)
    {
        var priors = new float[count];
        int n = Math.Min(count, logits?.Length ?? 0);
        if (n == 0) return Uniform(priors);
        double max = double.NegativeInfinity;
        for (int i = 0; i < n; i++)
            if (logits[i] > max) max = logits[i];
        var weights = new double[n];
        double total = 0;
        for (int i = 0; i < n; i++)
        {
            weights[i] = Math.Exp(logits[i] - max);
            total += weights[i];
        }
        if (!(total > 0) || double.IsNaN(total)) return Uniform(priors);
        for (int i = 0; i < n; i++)
            priors[i] = (float)(weights[i] / total);
        return priors;
    }

    /// <summary>均匀先验，每次计一次 <see cref="UniformPriors"/>。</summary>
    private float[] Uniform(float[] priors)
    {
        for (int i = 0; i < priors.Length; i++) priors[i] = 1f / priors.Length;
        _uniformPriors++;
        return priors;
    }


    /// <summary>记一次尝试的账：第一个尝试的账本留作决定级的读数（分类和扣减与种子无关）；候选淘汰按「原型:版本:原因」累计；
    /// --world-audit 开着时攒一行（模拟号、账本、三个区逐槽的卡牌 ID——无解的尝试没有世界，只有账）。</summary>
    private void NoteWorldAccount(WaveSlot slot, WorldAccount unsolvable)
    {
        WorldAccount account = unsolvable ?? slot.Account;
        if (account == null) return;
        _worldAccount ??= account;
        foreach (WorldDropRecord drop in account.Drops)
        {
            string key = drop.ToString();
            _worldDrops[key] = _worldDrops.TryGetValue(key, out var seen) ? (seen.Count + 1, seen.First) : (1, $"sim {slot.SimIndex}");
        }
        if (!WorldAudit) return;
        string text = $"sim {slot.SimIndex} {account.Summary()}";
        if (slot.Sample != null) text += " slots " + SlotIds(slot.Sample);
        _auditLines.Add(text);
    }

    /// <summary>一个世界三个区逐槽的卡牌 ID（null 槽是「-」）：手牌 / 牌库 / 奥秘按实体次序。</summary>
    private static string SlotIds(WorldSample sample)
    {
        static string Row(Card[] cards) => cards == null ? "-" : string.Join("/", cards.Select(card => card?.Id ?? "-"));
        return $"H:{Row(sample.HandSlots)} D:{Row(sample.DeckSlots)} S:{Row(sample.SecretSlots)}";
    }

    /// <summary>记一条内部故障（类型＋消息＋哪个模拟；明细封顶 8 条，种类计数不封顶）。打一行到控制台的事交给
    /// 策略（<see cref="MctsPolicy"/> 按种类去重后经 SeatPolicies 打印）——搜索对象自己不写控制台。
    /// 带堆栈前三帧：Release 的行号归因会被内联挪走，靠它定位。</summary>
    private void Fault(WaveSlot slot, string where, Exception ex)
    {
        string[] frames = (ex.StackTrace ?? "").Split('\n');
        string top = string.Join(" | ", frames.Take(3).Select(f => f.Trim()));
        string line = $"sim {slot.SimIndex} {where}: {ex.GetType().Name}: {ex.Message} @ {top}";
        // kind 里带消息签名（数字参数之前的那截，如 "Install: secret slot holds"）：同型不同参数的故障按型
        // 分开计数——只按帧键会把同族故障折叠成首见原因，逐族计数失真。
        string kind = $"{where}: {ex.GetType().Name} @ {Signature(ex.Message)} @ {(frames.Length == 0 ? "-" : frames[0].Trim())}";
        _faults[kind] = _faults.TryGetValue(kind, out var seen) ? (seen.Count + 1, seen.First) : (1, line);
        if (_faultLog.Count < 8) _faultLog.Add(line);
    }

    /// <summary>异常消息的稳定头部：截到第一个数字前（槽号、张数、卡 ID 都会变，头部不会）。</summary>
    private static string Signature(string message)
    {
        if (string.IsNullOrEmpty(message)) return "-";
        int cut = message.IndexOfAny(Digits);
        string head = (cut < 0 ? message : message.Substring(0, cut)).TrimEnd();
        return head.Length > 60 ? head.Substring(0, 60) : head;
    }

    private static readonly char[] Digits = { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' };

    /// <summary>搜索树节点。只存统计与动作描述，不存 Game 引用（Game 在模拟时临时克隆）。
    /// Task 是创建它那个世界的原型动作；ActorId 是做这个动作的玩家（这步做完轮到它再想下一步）；
    /// 根的子节点的 ActionIndex 是传入合法清单的下标（树外动作没有子），别的节点的子都是 -1。
    /// KeyParts 是建子那个世界的动作身份键（抽世界路径才有；跨世界比身份用）。CreatedIds 是这个节点第一次
    /// 被执行时新造出来的公开实体号（后面世界的同节点执行按次序配对进路径映射）。</summary>
    private sealed class Node
    {
        public Node Parent;
        public PlayerTask Task;
        public int ActionIndex;
        public int ActorId;
        public readonly List<Node> Children = new();
        public float Prior;
        public int Visits;
        public double ValueSum;
        /// <summary>这条边上还占着的在飞虚损失数（Visits/ValueSum 里它的份额；收尾撤掉，正常一波结束恒 0）。
        /// SelectForSlot 拿它认「这个子还没有真值」——只有虚损失占着的边不按 −1 计分，按 FPU 用父均值起底。</summary>
        public int VirtualVisits;
        public bool Expanded;
        public string[] KeyParts;
        /// <summary>KeyParts 用冒号拼好的身份键（建子时算一次；SelectForSlot 不再每次下行重拼）。</summary>
        public string Key;
        public int[] CreatedIds;
        /// <summary>这条边拒答（到达它的叶子报没见过的卡、死路、截断、值非法，或它的子全部拒答）：后续选择跳过它，
        /// 终选和改进策略不进；没有真值的边不能当一票。</summary>
        public bool Refused;
    }
}
