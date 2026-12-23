using System.Diagnostics;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>一次完成的模拟的只读世界记录（proof 和对局日志读）：第几个模拟、抽到的原型和版本、残差的实体号。</summary>
public sealed record WorldRecord(int SimIndex, int ArchetypeIndex, int VersionIndex, IReadOnlyList<int> ResidualEntityIds);

/// <summary>根子节点的只读视图（proof 重算 PUCT 选择公式读）：对传入合法清单的下标、访问数、价值累计、先验、行动方。
/// 建子次序和根展开时的合法清单同序；根还没展开时列表为空。</summary>
public sealed record RootChildView(int ActionIndex, int Visits, double ValueSum, float Prior, int ActorId);

/// <summary>
/// 一次蒙特卡洛树搜索，是一个对象（value-network V2 第 3 步对象化；第 5 步抽世界；2026-12-18 改成波次批评估，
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
/// <para>- 评估器报「没见过的卡」而 <see cref="NeuralPolicy.RefuseUnseenCards"/> 开着：值按 0.5 回传并计数。
/// 评估抛异常、装世界失败、克隆失败、引擎拒绝动作：这一个槽作废并计数（走过的虚损失照撤）。</para>
/// <para>- 一次模拟至多走 <see cref="MaxDescentSteps"/> 步（防停不下来的截断线），到了按平局回传。</para>
/// <para>- <see cref="Done"/> 有尝试上限（模拟数的 4 倍）：全部模拟都作废时循环有界，调用方的
/// `while (!Done)` 不会永转（2026-12-18 全套 proof 空转事故的护栏）。</para>
/// <para>派生种子按尝试次数编号（作废的也占号）：seed × 6364136223846793005 + simIndex × 1442695040888963407，
/// 同一个种子和模拟数走出同一棵树、选同一个动作——所有数值路径不读墙钟（墙钟只进分相计数）。</para>
/// </summary>
public sealed class Search
{
    /// <summary>一次模拟里至多走这么多步（旧 rollout 的截断线沿用）：只防停不下来，不改变正常路径。</summary>
    public const int MaxDescentSteps = 400;

    /// <summary>克隆之后（以及装世界之后）的观察钩子（默认 null；proof 用，查区域不变量）。null 时调用不分配。</summary>
    public static Action<Game> AfterClone;

    /// <summary>抽世界随机流的派生常数（搜索种子, 模拟序号 → 独立一条流，和副本对局的克隆种子分开；取值只要稳定）。</summary>
    private const long WorldSeedC = 2862933555777941757L, WorldSeedD = 3037000493L;

    private readonly Game _game;
    private readonly IReadOnlyList<PlayerTask> _legal;
    private readonly IEvaluator _evaluator;
    private readonly long _seedBase;
    private readonly int _simulations;
    private readonly int _rootPlayerId;
    private readonly Node _root = new() { ActionIndex = -1 };
    private int _attempts, _completed, _voided, _refusedLeaves;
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
    private int _worldsSampled, _provenanceRedrawn, _residualKept, _keepShort, _installFailures;
    private int _cloneFailures, _evalFailures, _actRejects, _rootEvalFailedSlots, _internalFaults;
    private int _virtualLossLeft;
    private readonly List<string> _faultLog = new();
    private readonly Dictionary<string, (int Count, string First)> _faults = new(StringComparer.Ordinal);
    private int _pathMapHitsThisSearch;          // 见 PathMapHits。
    private bool _obsCheckPending = true;        // 本次搜索还没有装成功过一个世界（观察核对只在第一个槽上做）
    private readonly List<WorldRecord> _worldLog = new();
    private readonly float[] _rootBelief;        // 构造时那次根评估的 belief 输出（抽原型的分布；可空，采样器自己退占
                                                 // 比）。null 路径没有这一次评估，根评估照旧在第一次模拟里做（第 3 步行为）。
    private readonly float[] _rootLogits;        // 同一次评估的 logits（根建子的先验；null 路径没有）。
    private readonly IReadOnlyList<string> _theirTrueList;  // 对手真实主牌表；null = 不抽世界，行为和第 3 步一致。

    /// <summary>搜索是一个对象。game/player/legal 是真实的决定点；evaluator 供叶子的先验和值；
    /// theirTrueList 传对手的真实主牌表（模拟器里两副牌都知道）就开抽世界，传 null 保持第 3 步的行为。</summary>
    public Search(Game game, Controller player, IReadOnlyList<PlayerTask> legal, IEvaluator evaluator,
        int seed, int simulations, IReadOnlyList<string> theirTrueList = null)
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
        _theirTrueList = theirTrueList;
        if (_theirTrueList != null)
        {
            // 构造时评一次根：先验和 belief 都从这次出（每次模拟不再评根；belief 是抽原型的分布）。
            try
            {
                Controller me = _game.Player1.PlayerId == _rootPlayerId ? _game.Player1 : _game.Player2;
                EvaluatorResult root = _evaluator.Evaluate(new Observation[] { Observation.Build(_game, me, _legal) })[0];
                _rootLogits = root.Logits;
                _rootBelief = root.Belief;
            }
            catch (Exception)
            {
                _rootEvalFailed = true;   // 每一次模拟都作废（占号照旧），整个决定退回合法清单第一项
            }
        }
    }

    /// <summary>PUCT 的探索常数（沿用 1.4；MctsPolicy 把自己的同名读数带进来）。</summary>
    public double Exploration { get; set; } = 1.4;

    /// <summary>一波攒多少个叶子交一次评估（GPU 批 32 起划算；1 = 逐叶，第 3 步的行为）。</summary>
    public int WaveSize { get; set; } = 32;

    private bool _rootEvalFailed;

    /// <summary>完成的模拟数达到 simulations，或尝试数到了模拟数的 4 倍（全部作废的有界出口）。</summary>
    public bool Done => _completed >= _simulations || _attempts >= _simulations * 4;

    /// <summary>实际完成的模拟数（作废的不算）。</summary>
    public int Completed => _completed;

    /// <summary>克隆失败、装世界失败或评估失败作废的模拟数。</summary>
    public int Voided => _voided;

    /// <summary>拒答的叶子数（评估器报了「没见过的卡」而拒答开关开着，值按 0.5 回传的那几个）。</summary>
    public int RefusedLeaves => _refusedLeaves;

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

    /// <summary>每次完成的模拟一条只读世界记录（第几个模拟、原型、版本、残差的实体号）。</summary>
    public IReadOnlyList<WorldRecord> WorldLog => _worldLog;

    /// <summary>根子节点对传入合法清单的访问数（与 legal 同序；树外动作 0）。</summary>
    public int[] VisitCounts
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

    /// <summary>根子节点的先验（与 legal 同序；树外/没建子的动作 0——没建子就没参与过并列裁决）。
    /// 对拍日志拿它复算访问并列时的先验裁决（ChosenIndex 的并列规则）。</summary>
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

    /// <summary>访问最多的根子节点（全 0 或没有产出是 -1）。访问数并列时取先验高的（再同取清单靠前的）：
    /// 2026-12-22 退化修复——动作多过模拟数时所有访问并列（每个子一次首访），按清单序恰好又把恒在 0 号的
    /// END_TURN 选出来；并列落在先验上，决定回到策略头最喜欢的动作。</summary>
    public int ChosenIndex
    {
        get
        {
            int best = -1, bestVisits = 0;
            float bestPrior = -1f;
            foreach (Node child in _root.Children)
            {
                if (child.ActionIndex < 0 || child.ActionIndex >= _legal.Count) continue;
                if (child.Visits > bestVisits || (child.Visits == bestVisits && child.Prior > bestPrior))
                {
                    bestVisits = child.Visits;
                    bestPrior = child.Prior;
                    best = child.ActionIndex;
                }
            }
            return bestVisits > 0 ? best : -1;
        }
    }

    /// <summary>根的子节点的只读视图（建子次序；根还没展开时为空）。</summary>
    public IReadOnlyList<RootChildView> RootChildren
    {
        get
        {
            var views = new List<RootChildView>(_root.Children.Count);
            foreach (Node child in _root.Children)
                views.Add(new RootChildView(child.ActionIndex, child.Visits, child.ValueSum, child.Prior, child.ActorId));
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
    /// 一次调用绝不多跑，2026-12-18 的空转事故里这条语义被破坏过）。</summary>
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
        public Game State;
        public Controller CopyPlayer;
        public readonly Dictionary<int, int> PathMap = new();
        public int PathMapHits;
        public byte[] ObsBeforeInstall;              // 装世界之前的根方观察编码（只给本次搜索第一个装成功的槽）
        public WorldSample Sample;
        public Node Node;
        public List<PlayerTask> Moves;               // 叶子上的合法清单（叶子评估/建子用）
        public readonly List<Node> VirtualLosses = new();
        public bool Voided;
        public int EndKind;                          // 0 叶子建子 1 叶子不建子 2 终局 3 死路 4 截断
        public double EndValue;                      // 终局/死路/截断的回传值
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
            if (_theirTrueList != null)
            {
                long worldStart = Stopwatch.GetTimestamp();
                Controller realThem = _game.Player1.PlayerId == _rootPlayerId ? _game.Player2 : _game.Player1;
                Controller cloneThem = slot.State.Player1.PlayerId == _rootPlayerId ? slot.State.Player2 : slot.State.Player1;
                try
                {
                    // 抽世界读的是真局面（根方三区不动），装的是副本；随机流从 simIndex 派生，和副本对局那条分开。
                    // 抽和装分两个 try：抽世界的故障（除零那族）不冒名 install，逐族计数才准。
                    slot.Sample = WorldSampler.Sample(_game, realThem, _rootBelief, _theirTrueList,
                        (ulong)unchecked(_seedBase * WorldSeedC + simIndex * WorldSeedD));
                }
                catch (Exception ex)
                {
                    _installFailures++;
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
        var evalSlots = new List<WaveSlot>();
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
                evalSlots.Add(slot);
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
        if (evalSlots.Count > 0)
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
                FinishSlot(slot, evalSlots, results);
            }
            catch (Exception ex)
            {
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

    /// <summary>收尾一个槽：撤虚损失、按终局/叶子回传真值；叶子建子按这个世界的动作建（身份键带槽的映射）。</summary>
    private void FinishSlot(WaveSlot slot, List<WaveSlot> evalSlots, EvaluatorResult[] results)
    {
        if (slot.Voided)
        {
            RemoveVirtualLoss(slot);
            _voided++;
            return;
        }
            float value;
            switch (slot.EndKind)
            {
                case 2: // 终局
                case 3: // 死路
                case 4: // 截断
                    value = (float)slot.EndValue;
                    break;
                default: // 叶子（建子/不建子）
                {
                    int at = evalSlots.IndexOf(slot);
                    if (results == null || at < 0)
                    {
                        RemoveVirtualLoss(slot);
                        _voided++;
                        return;
                    }
                    EvaluatorResult result = results[at];
                    value = result.Value;
                    if (result.Unseen != 0 && NeuralPolicy.RefuseUnseenCards)
                    {
                        value = 0.5f;   // 拒答叶子：按 0.5 回传并计数
                        _refusedLeaves++;
                    }
                    if (slot.Moves[0].Controller.PlayerId != _rootPlayerId)
                        value = 1f - value;   // 行动方不是根方：零和取反
                    if (slot.EndKind == 0)
                    {
                        float[] priors = Priors(result.Logits, slot.Moves.Count);
                        bool keyed = _theirTrueList != null;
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
                    break;
                }
            }
            RemoveVirtualLoss(slot);
            Backup(slot.Node, value);
            if (slot.Sample != null)
                _worldLog.Add(new WorldRecord(slot.SimIndex, slot.Sample.ArchetypeIndex, slot.Sample.VersionIndex, slot.Sample.ResidualEntityIds));
            _completed++;
    }

    /// <summary>一个槽下行到叶子/终局。走过的每条子边记一次全损（Visits++、ValueSum−1），真值回传前撤。</summary>
    private void Descend(WaveSlot slot)
    {
        slot.Node = _root;
        int steps = 0;
        while (true)
        {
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
                    bool expanded = _theirTrueList != null
                        ? ExpandRootOfWorld(slot, moves)
                        : ExpandRoot(slot, moves);
                    if (!expanded) { slot.Voided = true; _evalFailures++; return; }
                    continue;
                }
                slot.Moves = moves;
                slot.EndKind = 0;
                return;
            }
            Node child = SelectForSlot(slot, slot.Node, moves, out PlayerTask toPlay);
            if (child == null)
            {
                // 这一个世界对不上任何子：当叶子问网络（不建新子）。
                slot.Moves = moves;
                slot.EndKind = 1;
                return;
            }
            int maxBefore = _theirTrueList != null ? MaxEntityId(state) : 0;   // 动作之前的最大实体号（新造的实体靠它认）
            bool acted;
            long stepStart = Profile ? Stopwatch.GetTimestamp() : 0;
            try { acted = Runner.Act(state, toPlay); }
            catch (Exception) { acted = false; }
            if (Profile) ProfileStepTicks += Stopwatch.GetTimestamp() - stepStart;
            if (!acted) { slot.Voided = true; _actRejects++; return; }   // 引擎拒绝：这个槽作废
            // 映射登记在【被进入的子】上：子的 Task 是建子那个世界里的原型，toPlay 是这个世界里同一个动作——
            // 两个才是同一个动作的两份实体号（父节点的 Task 是进入父节点的另一个动作，比不上）。
            if (_theirTrueList != null) RegisterPath(slot, child, state, toPlay, maxBefore);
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
        try
        {
            result = _evaluator.Evaluate(new Observation[] { Observation.Build(slot.State, slot.CopyPlayer, matched) })[0];
        }
        catch (Exception)
        {
            return false;
        }
        _evalTicks += Stopwatch.GetTimestamp() - evalStart;
        float[] priors = Priors(result.Logits, matched.Count);
        for (int k = 0; k < matched.Count; k++)
            _root.Children.Add(new Node { Parent = _root, Task = matched[k], ActionIndex = indexes[k], ActorId = matched[k].Controller.PlayerId, Prior = priors[k] });
        _root.Expanded = true;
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
        float[] full = Priors(_rootLogits, _legal.Count);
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
        return true;
    }

    /// <summary>叶子（建子/不建子）的先验在批评估返回后由 RunWave 处理；这里没有单叶路径。</summary>

    /// <summary>已展开的节点：在「这个世界」的合法清单里能对上的子中按 PUCT 选。
    /// 先访问后利用（2026-12-22 自博弈退化修复，两条铁则）：
    /// ① 还有一次都没访问过的子时，先按先验挑它们（平票取清单靠前的）——第一波根访问数还是 0、探索项为 0，
    /// 旧写法在这里全平票按清单序通吃，而 END_TURN 恒在合法清单 0 号，整波访问全落它身上。
    /// ② q 只认真值：扣掉在飞的虚损失；还没有真值的子（从没访问过的，或这一波里只被虚损失占住边的）按 FPU
    /// 用父节点的真值均值起底（父节点也没有真值时 0.5），不再按 0（未访问）或 −1（只剩虚损失）计分——
    /// 旧写法里整波被占的候选全按 −1 平票，又落回清单顺序。同分的候选先验高的优先（再同取清单靠前的）。
    /// 波内岔开的语义不变：真值均值的子按均值竞争，探索项随波内访问衰减把后面的模拟推向别的线。
    /// Q = 真值均值（子行动方不是根方取 1 − Q），U = Exploration × Prior × √ln(父访问) / (1 + 子访问)。
    /// 一个都对不上返回 null。</summary>
    private Node SelectForSlot(WaveSlot slot, Node node, List<PlayerTask> moves, out PlayerTask toPlay)
    {
        double sqrtLog = Math.Sqrt(Math.Log(Math.Max(1, node.Visits)));
        // FPU 的父均值：父节点自己的真值均值（扣掉它身上在飞的虚损失），还没有真值按 0.5（根方视角）。
        double parentRealVisits = node.Visits - node.VirtualVisits;
        double parentMean = parentRealVisits > 0 ? (node.ValueSum + node.VirtualVisits) / parentRealVisits : 0.5;
        Node best = null, untried = null;
        PlayerTask bestTask = null, untriedTask = null;
        double bestScore = double.NegativeInfinity;
        float bestPrior = -1f, untriedPrior = -1f;

        void Consider(Node child, PlayerTask match)
        {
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

        if (_theirTrueList == null)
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
        if (untried != null) { best = untried; bestTask = untriedTask; }
        toPlay = bestTask;
        return best;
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
    /// 没有分数（null：模型没有策略头，V 模型只有价值头——先验均匀，截断值仍是价值头）或全被掩掉时均匀。
    /// 分数短于 count（动作被 512 的上限截断）时尾部的先验是 0。</summary>
    private static float[] Priors(float[] logits, int count)
    {
        var priors = new float[count];
        int n = Math.Min(count, logits?.Length ?? 0);
        if (n == 0)
        {
            for (int i = 0; i < count; i++) priors[i] = 1f / count;
            return priors;
        }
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
        if (!(total > 0) || double.IsNaN(total))
        {
            for (int i = 0; i < count; i++) priors[i] = 1f / count;
            return priors;
        }
        for (int i = 0; i < n; i++)
            priors[i] = (float)(weights[i] / total);
        return priors;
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
        // 分开计数——只按帧键会把 Install 全族折叠成首见原因（2026-12-24 采样诊断：104 个任务记成一种 kind）。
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
    }
}
