using System.Globalization;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>一个座位的答案从哪里来（录音策略写样本时问谁）。按配置定——策略名和有没有 --labeler，
/// 见 <see cref="SeatPolicies.SourceOf"/>——不从策略实现了哪个接口推：包在策略外面的壳（对局日志的 LoggedPolicy）
/// 只转发估值，按类型推出来的角色会随包装变。</summary>
public enum AnswerSource
{
    /// <summary>没有答案（-1）：贪心、随机、没配老师的网络——只记局面、价值和输赢。</summary>
    None,
    /// <summary>会判的策略自己就是答案（线策略）：它刚才那一步就是答案，阶段也是它的；配了 --labeler 也不用老师。</summary>
    Self,
    /// <summary>老师在旁边标答案（--labeler）：老师对同一局面判的那一步是答案（老师不会判就取它挑的，阶段 0）。</summary>
    Teacher,
    /// <summary>搜索自博弈（mcts，没配老师）：普通决定的答案是这次搜索在根上各动作的访问分布（样本写 -2）；
    /// 换牌不搜索（设计第 8 节：走评估器的换牌头），答案是它留下的那几张（留位）。</summary>
    Search,
}

/// <summary>里面那一个策略可以换掉：录音策略包着它，每一局换上这一局的策略（策略带着这一局的种子）。
/// 里面那一个报胜率的话，这里也报同一个数：录音策略问的是包在外面的这一个。</summary>
public sealed class Switchable : IValuePolicy
{
    public IPolicy Inner { get; set; }
    public string Name => Inner?.Name ?? "none";
    public float LastValue => Inner is IValuePolicy valued ? valued.LastValue : float.NaN;

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) => Inner.Choose(game, player, legal);
}

/// <summary>
/// 一轮模拟里两个座位的策略从哪里来，以及要不要记样本、要不要请老师标答案。
/// <para>拿着 <c>--as-deck</c> 那副牌表的座位用 <c>--as-policy</c>，另一个座位照 <c>--policy</c> / <c>--opponent-policy</c>：
/// 矩阵里野猪术两个座位都会坐到，这样它用哪一种策略和座位无关。</para>
/// <para><c>--samples-dir</c>：每个要记的座位一个样本文件（文件名是这一轮的说明加座位）。答案的来源按座位定
/// （<see cref="AnswerSource"/>）：点了 <c>--labeler</c> 是老师判的那一步（下标）；自己会判的策略（线策略）是它刚才那一步；
/// 没配老师的 mcts 是搜索自博弈——普通决定写根访问分布（-2）、换牌写它留下的那几张；其余没有答案（-1）。</para>
/// <para>对局日志（<see cref="GameLog"/>，--log-dir / --trace-dir）：每局由 Program 把 <see cref="Log"/> 指到这一局的日志上，
/// <see cref="Seat"/> 建策略时包一层 <see cref="LoggedPolicy"/>，每个决定就都进了那一局的文件。</para>
/// </summary>
public sealed class SeatPolicies : IDisposable
{
    private readonly CommandLine _options;
    private readonly RecordingPolicy[] _recorders = new RecordingPolicy[2];
    private readonly Switchable[] _acting = { new Switchable(), new Switchable() };
    private readonly Switchable[] _teacher = { new Switchable(), new Switchable() };
    private readonly AnswerSource[] _source = new AnswerSource[2];   // 这个座位的答案从哪里来（Seat 按配置定一次）
    private readonly IJudging[] _self = new IJudging[2];              // Self 座位会判的策略本身（日志壳包上之前拿住的）
    private readonly MctsPolicy[] _actingSearch = new MctsPolicy[2];
    private readonly MctsPolicy[] _search = new MctsPolicy[2];        // Search 座位的搜索策略本身
    private readonly DeckList[] _decks = new DeckList[2];
    private readonly List<MctsPolicy> _mctsSeats = new();
    private readonly HashSet<string> _faultKindsSeen = new(StringComparer.Ordinal);
    private long _judged, _agree;
    // 往后模拟的标签（--rollouts）：每个座位一个 labeler；_eligible/_labelGame 记一个座位这一局的合格决定序号（换一局清零）。
    private readonly RolloutLabeler[] _labelers = new RolloutLabeler[2];
    private readonly int[] _eligible = new int[2];
    private readonly Game[] _labelGame = new Game[2];
    private long _labelMs;
    private bool _finished;

    /// <summary>这一轮见过的搜索内部故障种类数（去重后；明细在各座位的 <see cref="MctsPolicy.Faults"/> 上）。</summary>
    public int FaultKinds => _faultKindsSeen.Count;

    /// <summary>这一局的日志（--log-dir / --trace-dir 给了才有）。每局由 Program 在建策略之前换一次；
    /// <see cref="Seat"/> 包出来的 <see cref="LoggedPolicy"/> 把每个决定写进去。</summary>
    public GameLog Log { get; set; }

    /// <summary>这一轮里各局建过的 mcts 策略：聚合计数（Decisions/Fallbacks/…）在策略实例上，Program 汇总打印。</summary>
    public IReadOnlyList<MctsPolicy> MctsSeats => _mctsSeats;

    /// <summary>一个座位的录音策略（--parallel 的收尾合并从它拿分片 writer 的块跨度、局数、决定数和标签毫秒；
    /// 没配 --samples-dir 是 null）。</summary>
    internal RecordingPolicy Recorder(int seat) => _recorders[seat - 1];

    /// <summary>0.6 探针：老师判票的（判过的，同票的）可搜索决定数；不记样本而配了 --labeler 的 mcts 座位才累计。</summary>
    public (long Judged, long Agree) Agreement => (_judged, _agree);

    /// <summary>两个座位的录音策略合计：往后模拟标签花的毫秒。</summary>
    public long LabelMs => _recorders.Sum(recorder => recorder?.LabelMs ?? 0L);

    /// <summary>两个座位的录音策略合计：标过标签的决定数。</summary>
    public int Labelled => _recorders.Sum(recorder => recorder?.Labelled ?? 0);

    /// <summary>两个座位的录音策略合计：作废的标签数（决定没打完、局面没法往后模拟之类的）。</summary>
    public int LabelsVoid => _recorders.Sum(recorder => recorder?.LabelsVoid ?? 0);

    /// <summary>两份样本合计的前推局数、崩溃数和未完成数，附第一条前推崩溃摘要。</summary>
    public (long Rollouts, long Crashed, long Unfinished, string FirstCrash) Summary()
    {
        long rollouts = 0, crashed = 0, unfinished = 0;
        string firstCrash = null;
        for (int seat = 0; seat < _recorders.Length; seat++)
        {
            SampleWriter writer = _recorders[seat]?.Writer;
            rollouts += writer?.Rollouts ?? 0;
            crashed += writer?.RolloutCrashed ?? 0;
            unfinished += writer?.RolloutUnfinished ?? 0;
            firstCrash ??= _labelers[seat]?.FirstCrash;
        }
        return (rollouts, crashed, unfinished, firstCrash);
    }

    /// <summary>把实际对局结果交给两个样本记录器。</summary>
    public void CompleteGame(GameResult result)
    {
        // 只取本局两座，历史策略留在汇总表里。即使只录对手，异常也会改变共同终局。
        SampleQuality quality = SampleQuality.Unknown;
        foreach (MctsPolicy search in _actingSearch)
        {
            if (search == null) continue;
            quality |= SampleQuality.SearchAudited;
            if (search.Fallbacks > 0) quality |= SampleQuality.SearchFallback;
            if (search.RefusedLeaves > 0) quality |= SampleQuality.SearchRefused;
            if (search.VoidSimulations > 0 || search.InternalFaults > 0) quality |= SampleQuality.SearchFault;
            if (search.OverflowDecisions > 0) quality |= SampleQuality.SearchOverflow;
            // 四类拒答的局级位：词表外行（①）、死路或截断出口（③）、值不在 [0,1]（④）；②沿用的 SearchRefused。
            if (search.VocabMissingDecisions > 0) quality |= SampleQuality.SearchVocabMissing;
            if (search.DeadEnds + search.Truncated > 0) quality |= SampleQuality.SearchPadding;
            if (search.IllegalValues > 0) quality |= SampleQuality.SearchIllegal;
        }
        foreach (RecordingPolicy recorder in _recorders) recorder?.CompleteGame(result, quality);
    }

    /// <summary>收尾：把采集时抛了的局数和整轮墙钟毫秒交给两个 writer 写文件尾（往后模拟花的毫秒扣掉，进尾的是打对局本身的耗时）。
    /// Program 在汇总打完之后调；Dispose 时没调过就按 0 调一次。</summary>
    public void Finish(int gamesCrashed, long totalMs)
    {
        if (_finished) return;
        _finished = true;
        foreach (RecordingPolicy recorder in _recorders) recorder?.Finish(gamesCrashed, totalMs - _labelMs);
    }

    public string Description { get; }

    /// <summary>样本文件头里的说明（<see cref="Open"/> 拼的：轮次 tag 加配置说明）。--parallel 的收尾合并照它写
    /// 合并文件的头，才和串行的文件逐字节一致。</summary>
    internal string SampleTag { get; private set; }

    /// <summary>逐动作搜索均值的样本写入开关（SOLOSTONE_RECORD_Q=1 开，缺省关）：开了，搜索自博弈每个 -2 决定的
    /// 访问段后面多写哨兵 -1 加每个动作一个单精度均值（MctsPolicy.LastMeanValues，和合法清单同序、没访问过是 NaN），
    /// 文件头说明带「; record-q=1」；关着样本字节与旧文件逐位相同。proof 在进程里翻转它（所以不是 readonly）。</summary>
    internal static bool RecordQ = string.Equals(Environment.GetEnvironmentVariable("SOLOSTONE_RECORD_Q"), "1", StringComparison.Ordinal);

    /// <summary>往后模拟标签这一段说明（进样本文件头，汇总行也用）；没配 --rollouts 是空串。</summary>
    public string RolloutDescription => _options.Rollouts > 0
        ? $"; roll-forward labels by {_options.RolloutPolicy}, K {_options.Rollouts}, one decision in {_options.RolloutEvery}, step cap {_options.RolloutSteps}"
        : "";

    private SeatPolicies(CommandLine options)
    {
        _options = options;
        Description = $"{(options.AsDeck == null ? options.Policy : options.OpponentPolicy ?? options.Policy)} vs {options.OpponentPolicy ?? options.Policy}"
            + (options.AsDeck == null ? "" : $"; the seat with deck {options.AsDeck} plays {options.AsPolicy}")
            + (options.Labeler == null ? "" : $"; answers labelled by {options.Labeler}")
            + (options.SamplesDir == null ? "" : $"; samples in {options.SamplesDir} ({options.SampleSeats})");
    }

    public static SeatPolicies Open(CommandLine options, string tag, string fileTag = null)
    {
        var seats = new SeatPolicies(options);
        if (options.SamplesDir == null)
        {
            if (options.Rollouts > 0) throw new ArgumentException("--rollouts needs --samples-dir: without it the labeler is never built and every rollout label would be silently dropped");
            return seats;
        }
        Directory.CreateDirectory(options.SamplesDir);
        // 样本文件头里的说明：轮次的 tag 加配置说明（并行合并出的文件头照它写，才逐字节同串行）；
        // Gumbel 根目标开着时追加 gumbel=1——训练侧按它分桶、中途回退的混合语义样本目录靠它甄别（round-6）。
        // 格式 5 起再带模拟器版本、模型摘要和搜索配置三个令牌：冻结清单从这里取，不加新字段。
        string model = options.Model != null ? ModelDigest(options.Model) : null;
        seats.SampleTag = tag + "; " + seats.Description + seats.RolloutDescription + (Search.Gumbel ? "; gumbel=1" : "")
            + (RecordQ ? "; record-q=1" : "")
            + "; sim=" + GitShort()
            + (model == null ? "" : "; model=" + model)
            + $"; sims={options.MctsSimulations}; wave={(options.MctsWave > 0 ? options.MctsWave : 32)}; strict-pool={(options.StrictPool ? 1 : 0)}";
        for (int seat = 1; seat <= 2; seat++)
        {
            int number = seat;
            if (options.Rollouts > 0)
                seats._labelers[number - 1] = new RolloutLabeler(options.RolloutPolicy, options.Rollouts, options.RolloutSteps, options.Settings);
            // 文件名可以和头里的 tag 分开（--parallel 的分片文件带 worker 号，头里的 tag 照串行写，合并出的文件头才逐字节同串行）。
            var stream = new FileStream(Path.Combine(options.SamplesDir, $"{fileTag ?? tag}-seat{number}.ls5"), FileMode.Create, FileAccess.Write);
            seats._recorders[number - 1] = new RecordingPolicy(number, seats._acting[number - 1], new SampleWriter(stream, seats.SampleTag),
                (game, player, legal) => seats.Label(number, game, player, legal),
                (game, player, task, stats) => seats.Watch(number, game, player, task, stats),
                // 座位号就是 Controller.PlayerId（1、2）；Controller.Id 是实体的号（2、3），别拿它当座位。
                (game, player) => (Archetypes.IndexOf(seats.DeckArchetype(player.PlayerId)),
                    Archetypes.IndexOf(seats.DeckArchetype(LeagueInvariants.Other(player.PlayerId)))),
                // 文件尾带两个座位的牌表号；抽中的合格决定往后模拟出标签（五格，sim/league/RolloutLabels.cs）。
                // _decks 按座位存（下标是座位号 - 1）：对手座位的下标是 Other(number) - 1（先换座位，再减 1 变成下标）。
                decks: (game, player) => (DeckId(seats._decks[number - 1]), DeckId(seats._decks[LeagueInvariants.Other(number) - 1])),
                rollout: options.Rollouts > 0 ? (game, player, decision) => seats.Rollout(number, game, player, decision) : null,
                visits: (game, player, legal) => seats.Visits(number, game, player, legal),
                // 逐动作均值（门开才接线；关着回调是 null，访问段照旧，字节不变）。
                means: RecordQ ? (Func<Game, Controller, IReadOnlyList<PlayerTask>, float[]>)((game, player, legal) => seats.Means(number, game, player, legal)) : null,
                // 决定的质量块：搜索座位每个决定一份（换牌也带：拒答的全留在里面），不是搜索座位是 null（写全 0）。
                quality: (game, player, legal) => seats._search[number - 1]?.LastQuality);
        }
        return seats;
    }

    /// <summary>模拟器的版本（git 短号 7 位；读不到是 unknown）：文件头 tag 的 sim= 令牌，冻结清单从这里取模拟器摘要。
    /// 直接读 .git（工作树里它是一个指向 gitdir 的文件），不起 git 进程；哪个环节读不到都落到 unknown，不拦采样。</summary>
    internal static string GitShort()
    {
        try
        {
            string root = Directory.GetCurrentDirectory();
            string dotGit = Path.Combine(root, ".git");
            string gitDir;
            if (Directory.Exists(dotGit)) gitDir = dotGit;
            else if (File.Exists(dotGit))
            {
                string line = File.ReadLines(dotGit).First(l => l.StartsWith("gitdir:", StringComparison.Ordinal));
                gitDir = Path.GetFullPath(line.Substring(7).Trim(), root);
            }
            else return "unknown";
            string head = File.ReadAllText(Path.Combine(gitDir, "HEAD")).Trim();
            string sha = head.StartsWith("ref:", StringComparison.Ordinal)
                ? File.ReadAllText(Path.Combine(gitDir, head.Substring(5).Trim())).Trim()
                : head;
            return sha.Length >= 7 ? sha.Substring(0, 7) : "unknown";
        }
        catch (Exception) { return "unknown"; }
    }

    /// <summary>模型文件的 SHA-256 前 12 位（文件头 tag 的 model= 令牌）；读不到返回 null，令牌不写。</summary>
    internal static string ModelDigest(string path)
    {
        try
        {
            using FileStream stream = File.OpenRead(path);
            return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)).Substring(0, 12).ToLowerInvariant();
        }
        catch (Exception) { return null; }
    }

    /// <summary>一个座位的答案从哪里来：按 <c>--policy</c> 的策略名和有没有 <c>--labeler</c> 定（策略名是
    /// <see cref="Policies.Create"/> 认的那几个）。线策略自己会判，配了老师也不用；其余配了老师是老师标；
    /// mcts 不配老师是搜索自博弈；再其余没有答案。proof 直接钉这张表。</summary>
    public static AnswerSource SourceOf(string kind, string labeler) => kind switch
    {
        "line-boarlock" => AnswerSource.Self,
        "line-boarlock-v2" => AnswerSource.Self,
        "line-miracle-druid" => AnswerSource.Self,
        "line-illusionist-rogue" => AnswerSource.Self,
        "line-cthun-priest" => AnswerSource.Self,
        "line-miracle-rogue" => AnswerSource.Self,
        "line-seedlock" => AnswerSource.Self,
        "line-highlander-dh" => AnswerSource.Self,
        "line-blood-dk" => AnswerSource.Self,
        _ when labeler != null => AnswerSource.Teacher,
        "mcts" => AnswerSource.Search,
        _ => AnswerSource.None,
    };

    /// <summary>这一局这个座位用的策略（不带对手牌表的老签名：搜索不抽世界，第 3 步行为——game-log 这类
    /// 按老路子打日志的 proof 不受抽世界影响）。</summary>
    public IPolicy Seat(int seat, DeckList deck, int seed) => Seat(seat, deck, null, seed);

    /// <summary>这一局这个座位用的策略：要记样本的话，是包着录音的那一个；给了日志的话，最里层再包一个记决定的。
    /// theirDeck 是对手这一局的牌表：mcts 座位把它交给搜索，每次模拟抽一个对手的世界装进副本
    /// （Program 每局把两个座位的对手牌表各递进来；null ＝不抽世界）。</summary>
    public IPolicy Seat(int seat, DeckList deck, DeckList theirDeck, int seed)
    {
        _decks[seat - 1] = deck;
        bool mine = _options.AsDeck != null && (deck.Id == _options.AsDeck || deck.Key == _options.AsDeck);
        string kind = mine ? _options.AsPolicy : seat == 1 ? _options.Policy : _options.OpponentPolicy ?? _options.Policy;
        IPolicy policy = Policies.Create(kind, seed * 7919 + (seat == 1 ? 1 : 2),
            seat == 1 ? _options.Settings : _options.Settings2);
        MctsPolicy mcts = policy as MctsPolicy;
        _actingSearch[seat - 1] = mcts;
        if (mcts != null)
        {
            _mctsSeats.Add(mcts);
            mcts.OnNewFaultKind = NoteFault;   // 故障日志：每种整轮打一行，其余进汇总行
            // --world-audit：配了日志时逐模拟的账由 LoggedPolicy 写进决定块；没配就打控制台（诊断行，不走会缓冲的 RunOutput）。
            if (_options.WorldAudit && Log == null)
                mcts.OnWorldAudit = lines => { foreach (string line in lines) Console.WriteLine("world audit seat " + seat + ": " + line); };
            // 严格模式不把对手主牌表交给策略。兼容模式仍按座位传表。
            mcts.StrictPool = _options.StrictPool;
            if (!mcts.StrictPool && theirDeck != null)
            {
                var theirIds = new List<string>(theirDeck.Cards.Count);
                foreach (var card in theirDeck.Cards) theirIds.Add(card.Id);
                mcts.TheirTrueList = theirIds;
            }
            // 0.6 探针：不记样本而配了 --labeler 的 mcts 座位，老师在旁边对每个可搜索的决定判一次同票（老师只判、不出手）。
            if (_recorders[seat - 1] == null && _options.Labeler != null)
                policy = new LabelAgreement(mcts, Policies.Create(_options.Labeler, seed * 7919 + 10 + seat, _options.Settings), this);
        }
        // 答案来源按配置定一次；要问的那一个（会判的策略、搜索策略）在日志壳包上之前拿住——壳只转发估值。
        AnswerSource source = SourceOf(kind, _options.Labeler);
        _source[seat - 1] = source;
        _self[seat - 1] = source == AnswerSource.Self ? (IJudging)policy : null;
        _search[seat - 1] = source == AnswerSource.Search ? mcts : null;
        if (Log != null) policy = new LoggedPolicy(policy, mcts, seat, this);
        if (_recorders[seat - 1] == null || !Records(seat, mine)) return policy;
        _acting[seat - 1].Inner = policy;
        if (source == AnswerSource.Teacher) _teacher[seat - 1].Inner = Policies.Create(_options.Labeler, seed * 7919 + 10 + seat, _options.Settings);
        return _recorders[seat - 1];
    }

    /// <summary>搜索内部故障的日志（负责人定：容器里跑的时候要看得见）。一种故障（哪一步 + 异常类型 +
    /// 最顶一帧）整轮只在第一次见到时打一行，前 8 种逐条打，后面的只计数——系统性的故障不会每个决定刷一遍，
    /// 汇总行列每种的总次数。</summary>
    private void NoteFault(string line)
    {
        int ordinal = _faultKindsSeen.Count;
        if (!_faultKindsSeen.Add(line.Substring(0, line.IndexOf(" — ", StringComparison.Ordinal)))) return;
        if (ordinal < 8) Console.WriteLine("search fault: " + line);
        else if (ordinal == 8) Console.WriteLine("search fault: more kinds follow; the summary lists every kind with its count");
    }

    private bool Records(int seat, bool mine) => _options.SampleSeats switch
    {
        "1" => seat == 1,
        "2" => seat == 2,
        "deck" => mine,
        _ => true,
    };

    /// <summary>一个座位这一局的牌表的原型名（写样本时换原型词表里的序号；座位还没建过局时是 null）。</summary>
    internal string DeckArchetype(int seat) => _decks[seat - 1]?.Archetype;

    /// <summary>文件尾里的牌表号：deck_id，没有 deck_id 的用牌表代码的键；座位还没建过局时是空串。</summary>
    private static string DeckId(DeckList deck) => deck == null ? "" : string.IsNullOrEmpty(deck.Id) ? deck.Key : deck.Id;

    // 抽中哪一个：一个座位的合格决定（不是换牌、轮到它出牌）从 0 数起，第 ordinal 个在 (ordinal + 种子) mod every == 0 时标。
    // 加种子是为了让抽中的位置在一局里散开：只按序号取模的话，每局都是最前面那几个决定被标（每局的合格决定不到 every 个时尤其如此）。
    private RolloutLabel Rollout(int seat, Game game, Controller player, int decision)
    {
        if (!ReferenceEquals(game, _labelGame[seat - 1])) { _labelGame[seat - 1] = game; _eligible[seat - 1] = 0; }
        int ordinal = _eligible[seat - 1]++;
        if ((ordinal + ((int)game.Seed & int.MaxValue)) % _options.RolloutEvery != 0) return null;
        RolloutLabel label = _labelers[seat - 1].Label(game, player, decision);
        _labelMs += label.Ms;
        return label;
    }

    // 「哪一个动作」的答案：老师判的那一步、会判的策略刚才那一步、搜索座位留下的那几张（换牌）。搜索座位的普通决定
    // 不在这里答——答案是访问分布（Visits）。None 什么都没有。
    private (PlayerTask Task, int Phase) Label(int seat, Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        switch (_source[seat - 1])
        {
            case AnswerSource.Teacher:
                IPolicy teacher = _teacher[seat - 1].Inner;
                return teacher is IJudging judging ? judging.Judge(game, player, legal) : (teacher.Choose(game, player, legal), 0);
            case AnswerSource.Self:
                // 自己会判的策略：它刚才那一步就是答案，不重判一遍（重判一遍，交给贪心的随机选择会换一个）。
                return _self[seat - 1].Last;
            case AnswerSource.Search:
                // 换牌不搜索（设计第 8 节：走评估器的换牌头），答案是它自己留下的那一个 ChooseTask；LastChosen 刚由同一份
                // 合法清单上的 Choose 记下。
                return player.Choice?.ChoiceType == ChoiceType.MULLIGAN ? (legal[_search[seat - 1].LastChosen], 0) : (null, 0);
            default:
                return (null, 0);
        }
    }

    // 搜索自博弈座位的普通决定：这次搜索的改进策略量化计数（和合法清单同序），样本的答案写 -2。Gumbel 根目标
    // （round-6）把答案从原始访问数换成 σ(logit+g+c_visit·completedQ) 与访问分布混合后 ×256 的量化计数（每动作
    // ≥ 1）；SOLOSTONE_GUMBEL=0 时两者同值。整个决定没有产出（回退）时是全 0，照实写——搜索没访问过就是没
    // 访问过，训练侧不给它策略信号。换牌不搜索，没有访问分布（答案是留位，见 Label）。
    private int[] Visits(int seat, Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        MctsPolicy search = _search[seat - 1];
        return search != null && player.Choice?.ChoiceType != ChoiceType.MULLIGAN ? search.LastImprovedCounts : null;
    }

    // 搜索自博弈座位的普通决定：这次搜索的逐动作根均值（和合法清单同序，没访问过的动作是 NaN），门开着（RecordQ）
    // 才被接线；换牌没有搜索，返回 null。和 Visits 是同一时刻的同一份读数（MctsPolicy 每个决定一起刷新），
    // 读侧拿它算「这张牌该不该出」（Q(出) − V(局面)）和动作间价值差。
    private float[] Means(int seat, Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        MctsPolicy search = _search[seat - 1];
        return search != null && player.Choice?.ChoiceType != ChoiceType.MULLIGAN ? search.LastMeanValues : null;
    }

    private void Watch(int seat, Game game, Controller player, PlayerTask task, int[] stats)
    {
        if (_source[seat - 1] == AnswerSource.Teacher && _teacher[seat - 1].Inner is IJudging teacher) teacher.Watch(game, player, task, stats);
        else if (_source[seat - 1] == AnswerSource.Self) _self[seat - 1].Watch(game, player, task, stats);
    }

    public void Dispose()
    {
        Finish(0, 0);
        foreach (RecordingPolicy recorder in _recorders) recorder?.Dispose();
    }

    /// <summary>包着这一局真正做决定的策略，把每个决定写进这一局的日志。mcts 座位写决定块——每个候选一行（访问数、
    /// 平均价值），树选中的下标、根访问数、根价值、耗时，退回带原因，抽世界的读数一行，配了老师时把判票也写上；
    /// 换牌和唯一合法动作记一行「未搜索」；别的策略只写选了什么（报得出价值的带上价值）。
    /// 决定块是给「蒙特卡洛树搜索有没有生效」看的。</summary>
    private sealed class LoggedPolicy : IValuePolicy
    {
        private readonly IPolicy _inner;
        private readonly MctsPolicy _mcts;   // 里层不是 mcts（或 mcts 被包在 LabelAgreement 里）时是 null，统计从它身上读。
        private readonly int _seat;
        private readonly SeatPolicies _owner;
        private int _count;

        public LoggedPolicy(IPolicy inner, MctsPolicy mcts, int seat, SeatPolicies owner)
        {
            _inner = inner; _mcts = mcts; _seat = seat; _owner = owner;
        }

        // RecordingPolicy 从实际出手的包装链读取根值，开启日志不能改变样本。
        public float LastValue => _inner is IValuePolicy valued ? valued.LastValue : float.NaN;
        public string Name => _inner.Name;

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            int number = ++_count;
            int turn = game.Turn;
            // 选择类决定（发现、恩佐斯的技能和目标……）把全部候选记一行（负责人定：发现哪些卡、关联操纵全部都要给出）；
            // 在里面那个策略挑之前记，候选这时还挂在 Choice 上。换牌不算（它的「留」清单在决定行里）。
            GameLog offerLog = _owner.Log;
            if (offerLog != null && player.Choice != null && player.Choice.ChoiceType != ChoiceType.MULLIGAN)
                offerLog.Raw("#   offer: " + string.Join("/", player.Choice.Choices
                    .Select(id => game.IdEntityDic.TryGetValue(id, out var offered) ? offered.Card.Id : id.ToString())));
            PlayerTask task = _inner.Choose(game, player, legal);
            GameLog log = _owner.Log;
            if (log == null) return task;
            string Desc(PlayerTask chosen) => chosen == null ? "(nothing)" : Runner.Describe(player.PlayerId, chosen, game);

            int budget = _owner._options.ComboBudget;
            if (budget > 0 && player == game.CurrentPlayer && legal.Count > 1 && player.Choice == null)
            {
                // 只记录反事实候选，禁止把单个带随机性的分支当作监督答案。
                try
                {
                    var line = TacticalProbe.Find(game, unchecked((int)game.Seed + number), budget, 8);
                    if (line.Actions.Count > 0)
                        log.Raw($"# combo candidate seat {_seat}, turn {turn}, attempts {line.Attempts},"
                            + $" matched first {line.Actions[0] == Runner.Key(task, game)}: {string.Join(" -> ", line.Actions)}");
                }
                catch (InvalidOperationException ex)
                {
                    log.Raw($"# combo probe unavailable: {ex.Message}");
                }
            }

            if (_mcts == null)
            {
                string line = $"# decision, turn {turn}, seat {_seat} ({_inner.Name}): {Desc(task)}";
                if (_inner is IValuePolicy valued && !float.IsNaN(valued.LastValue))
                    line += $", value {GameLog.Value(valued.LastValue)}";
                log.Raw(line);
                return task;
            }
            if (player.Choice?.ChoiceType == ChoiceType.MULLIGAN)
            {
                int kept = task is ChooseTask choice ? choice.Choices.Count : 0;
                log.Raw($"# decision (mulligan, not searched), turn {turn}, seat {_seat}: kept {kept} of {player.HandZone.Count}");
                return task;
            }
            if (legal.Count == 1)
            {
                log.Raw($"# decision (single legal action, not searched), turn {turn}, seat {_seat}: {Desc(task)}");
                return task;
            }
            if (_mcts.LastFallback != null)
            {
                // 回退行带世界账：无解时原因之后是那一次的账（槽数、公开扣减、淘汰原因），首项合法动作只是照规则打出、不是搜索的答案。
                string account = _mcts.LastWorldAccount == null ? "" : " [" + _mcts.LastWorldAccount.Summary() + "]";
                log.Raw($"# decision {number}, turn {turn}, seat {_seat}: search fell back ({_mcts.LastFallback}){account}, first legal action chosen {Desc(task)}");
                return task;
            }
            // 耗时不进日志：它是墙钟数据，会把逐字节复现打破（proof game-log）；每个决定的耗时在策略身上（LastMs），
            // 跑完的汇总行照旧报，第 3 步的分相计时也走那里，不走日志。抽世界一行是纯计数，不影响逐字节复现。
            log.Raw($"# decision {number}, turn {turn}, seat {_seat}, {_mcts.Simulations} simulations, root visits {_mcts.LastRootVisits},"
                + $" root value {GameLog.Value(_mcts.LastValue)}, chose #{_mcts.LastChosen}, refused {_mcts.LastQuality.Refused} of {_mcts.LastQuality.Attempts} attempts");
            // 世界行：老读数（原型/版本/重抽/残差/发不满）照旧在前，后面接世界账——三个区按来源分的槽数（位置/身份/来路/残差/发牌）、
            // 公开扣减的张数和种数、池和版本牌表的大小、来路池不可用按牌表有放回抽的槽数，再接候选淘汰的汇总；--world-audit 时逐模拟的账各占一行。
            string worldAccount = _mcts.LastWorldAccount == null ? "" : " " + _mcts.LastWorldAccount.Summary(includeDrops: false);
            string drops = _mcts.LastWorldDrops == null ? "" : " drops=" + _mcts.LastWorldDrops;
            log.Raw($"#   world: arch={_mcts.LastWorldArch} ver={_mcts.LastWorldVersion} redraw={_mcts.LastWorldRedraw}"
                + $" resid={_mcts.LastWorldResidual} short={_mcts.LastWorldShort}{worldAccount}{drops}");
            foreach (string line in _mcts.LastWorldAudit) log.Raw("#   world: " + line);
            for (int i = 0; i < legal.Count; i++)
            {
                float value = i < _mcts.LastMeanValues.Length ? _mcts.LastMeanValues[i] : float.NaN;
                // 候选行带原始访问数（LastVisitCounts）——不是样本答案那份量化改进策略计数；「和 = 根访问数」的合同按它算。
                int visits = i < _mcts.LastVisitCounts.Length ? _mcts.LastVisitCounts[i] : 0;
                float prior = i < _mcts.LastPriors.Length ? _mcts.LastPriors[i] : 0f;
                // 先验进日志：访问数并列时（动作多过模拟数的决定）树按先验高者决定，对拍块要能复算它。
                log.Raw($"#   #{i} {Desc(legal[i])}  visits {visits}, prior {prior:G9}"
                    + (visits > 0 && !float.IsNaN(value) ? $", value {GameLog.Value(value)}" : ""));
            }
            if (_inner is LabelAgreement agreement && agreement.LastAgreed != null)
                log.Raw($"#   teacher {(_inner.Name.Split('+')[0])} {(agreement.LastAgreed.Value ? "agreed" : "disagreed")}");
            return task;
        }
    }

    /// <summary>包着 mcts：它先选，老师对同一局面再判一次。换牌和唯一合法动作不算（那不是搜索的决定）。</summary>
    private sealed class LabelAgreement : IPolicy
    {
        private readonly MctsPolicy _mcts;
        private readonly IPolicy _teacher;
        private readonly SeatPolicies _owner;

        public LabelAgreement(MctsPolicy mcts, IPolicy teacher, SeatPolicies owner)
        {
            _mcts = mcts;
            _teacher = teacher;
            _owner = owner;
        }

        public string Name => _mcts.Name + "+agreement";

        /// <summary>上一个可搜索决定老师判票的结果（没判是 null）；对局日志的决定块把它写上。</summary>
        internal bool? LastAgreed { get; private set; }

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            PlayerTask task = _mcts.Choose(game, player, legal);
            bool searchable = player.Choice?.ChoiceType != ChoiceType.MULLIGAN && legal.Count > 1;
            if (searchable)
            {
                _owner._judged++;
                PlayerTask pick = _teacher.Choose(game, player, legal);
                // 同票：引用相等（两个策略都从同一张 legal 表里挑），退一步按类型+来源+目标。
                bool same = pick != null && (ReferenceEquals(pick, task)
                    || (task != null && pick.PlayerTaskType == task.PlayerTaskType
                        && pick.Source?.Id == task.Source?.Id && pick.Target?.Id == task.Target?.Id));
                if (same) _owner._agree++;
                LastAgreed = same;
            }
            else LastAgreed = null;
            return task;
        }
    }
}
