using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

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
/// <para><c>--samples-dir</c>：每个要记的座位一个样本文件（文件名是这一轮的说明加座位）。答案的来源有两种：
/// 点了 <c>--labeler</c>（网络自己打、老师在旁边判），或者是自己会判的策略（线策略），那它刚才那一步就是答案。</para>
/// </summary>
public sealed class SeatPolicies : IDisposable
{
    private readonly CommandLine _options;
    private readonly RecordingPolicy[] _recorders = new RecordingPolicy[2];
    private readonly Switchable[] _acting = { new Switchable(), new Switchable() };
    private readonly Switchable[] _teacher = { new Switchable(), new Switchable() };
    private readonly bool[] _hasTeacher = new bool[2];
    private readonly DeckList[] _decks = new DeckList[2];
    private readonly List<MctsPolicy> _mctsSeats = new();
    private long _judged, _agree;

    /// <summary>这一轮里各局建过的 mcts 策略：聚合计数（Decisions/Fallbacks/…）在策略实例上，Program 汇总打印。</summary>
    public IReadOnlyList<MctsPolicy> MctsSeats => _mctsSeats;

    /// <summary>0.6 探针：老师判票的（判过的，同票的）可搜索决定数；不记样本而配了 --labeler 的 mcts 座位才累计。</summary>
    public (long Judged, long Agree) Agreement => (_judged, _agree);

    public string Description { get; }

    private SeatPolicies(CommandLine options)
    {
        _options = options;
        Description = $"{(options.AsDeck == null ? options.Policy : options.OpponentPolicy ?? options.Policy)} vs {options.OpponentPolicy ?? options.Policy}"
            + (options.AsDeck == null ? "" : $"; the seat with deck {options.AsDeck} plays {options.AsPolicy}")
            + (options.Labeler == null ? "" : $"; answers labelled by {options.Labeler}")
            + (options.SamplesDir == null ? "" : $"; samples in {options.SamplesDir} ({options.SampleSeats})");
    }

    public static SeatPolicies Open(CommandLine options, string tag)
    {
        var seats = new SeatPolicies(options);
        if (options.SamplesDir == null) return seats;
        Directory.CreateDirectory(options.SamplesDir);
        for (int seat = 1; seat <= 2; seat++)
        {
            int number = seat;
            var stream = new FileStream(Path.Combine(options.SamplesDir, $"{tag}-seat{number}.ls2"), FileMode.Create, FileAccess.Write);
            seats._recorders[number - 1] = new RecordingPolicy(number, seats._acting[number - 1], new SampleWriter(stream, tag),
                (game, player, legal) => seats.Label(number, game, player, legal),
                (game, player, task, stats) => seats.Watch(number, game, player, task, stats),
                // Controller.Id 是实体号（2、3），不是座位的 1、2：按 Player1 比对出座位。
                (game, player) => (Archetypes.IndexOf(seats.DeckArchetype(player == game.Player1 ? 1 : 2)),
                    Archetypes.IndexOf(seats.DeckArchetype(player == game.Player1 ? 2 : 1))));
        }
        return seats;
    }

    /// <summary>这一局这个座位用的策略：要记样本的话，是包着录音的那一个。</summary>
    public IPolicy Seat(int seat, DeckList deck, int seed)
    {
        _decks[seat - 1] = deck;
        bool mine = _options.AsDeck != null && (deck.Id == _options.AsDeck || deck.Key == _options.AsDeck);
        string kind = mine ? _options.AsPolicy : seat == 1 ? _options.Policy : _options.OpponentPolicy ?? _options.Policy;
        IPolicy policy = Policies.Create(kind, seed * 7919 + (seat == 1 ? 1 : 2), _options.Settings);
        if (policy is MctsPolicy mcts)
        {
            _mctsSeats.Add(mcts);
            // 0.6 探针：不记样本而配了 --labeler 的 mcts 座位，老师在旁边对每个可搜索的决定判一次同票（老师只判、不出手）。
            if (_recorders[seat - 1] == null && _options.Labeler != null)
                return new LabelAgreement(mcts, Policies.Create(_options.Labeler, seed * 7919 + 10 + seat, _options.Settings), this);
        }
        if (_recorders[seat - 1] == null || !Records(seat, mine)) return policy;
        _acting[seat - 1].Inner = policy;
        _hasTeacher[seat - 1] = _options.Labeler != null && policy is not IJudging;
        if (_hasTeacher[seat - 1]) _teacher[seat - 1].Inner = Policies.Create(_options.Labeler, seed * 7919 + 10 + seat, _options.Settings);
        return _recorders[seat - 1];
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

    private (PlayerTask Task, int Phase) Label(int seat, Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        if (_hasTeacher[seat - 1])
        {
            IPolicy teacher = _teacher[seat - 1].Inner;
            return teacher is IJudging judging ? judging.Judge(game, player, legal) : (teacher.Choose(game, player, legal), 0);
        }
        // 自己会判的策略：它刚才那一步就是答案，不重判一遍（重判一遍，交给贪心的随机选择会换一个）。
        return _acting[seat - 1].Inner is IJudging acting ? acting.Last : (null, 0);
    }

    private void Watch(int seat, Game game, Controller player, PlayerTask task, int[] stats)
    {
        IPolicy judge = _hasTeacher[seat - 1] ? _teacher[seat - 1].Inner : _acting[seat - 1].Inner;
        if (judge is IJudging judging) judging.Watch(game, player, task, stats);
    }

    public void Dispose()
    {
        foreach (RecordingPolicy recorder in _recorders) recorder?.Dispose();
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

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            PlayerTask task = _mcts.Choose(game, player, legal);
            bool searchable = player.Choice?.ChoiceType != ChoiceType.MULLIGAN && legal.Count > 1;
            if (searchable)
            {
                _owner._judged++;
                PlayerTask pick = _teacher.Choose(game, player, legal);
                // 同票：引用相等（两个策略都从同一张 legal 表里挑），退一步按类型+来源+目标。
                if (pick != null && (ReferenceEquals(pick, task)
                    || (task != null && pick.PlayerTaskType == task.PlayerTaskType
                        && pick.Source?.Id == task.Source?.Id && pick.Target?.Id == task.Target?.Id)))
                    _owner._agree++;
            }
            return task;
        }
    }
}
