using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// 网络策略：把局面编成行（<see cref="Observation"/>），交给训练器导出的 ONNX 模型，给每个合法动作打分，取最高的那个
/// （带温度时按分数加权抽）。换牌看模型给手牌每一行的「留」。
/// <para>模型的输入（一批一行行）：card、card2、deck、kind 是整数 [批, <see cref="Rows"/>]，num、valid、is_action 是单精度
/// [批, <see cref="Rows"/>] 和 [批, <see cref="Rows"/>, 16]。行不够的地方补空行（valid 为 0）；候选行没有原型时（对方职业
/// 在统计文件里没有）valid 也是 0。
/// 输出：logits [批, <see cref="Rows"/>]，只有动作行有意义；value [批] 是报的胜率；keep [批, 10] 是换牌时手牌每一行留不留；
/// unseen [批] 是输入里训练时没见过的卡有几张。</para>
/// <para>三种情况不硬答，退回贪心并记一次（<see cref="Fallbacks"/>）：输入里有训练时没见过的卡，合法动作多到编不下，模型指的那一项不在合法清单里。</para>
/// <para>一个回合里同一种动作至多挑 <see cref="RepeatLimit"/> 次（<see cref="Guarded"/> 记它起作用的次数）：学来的循环没有「该停了」这一步。</para>
/// </summary>
public sealed class NeuralPolicy : IValuePolicy
{
    public const int Rows = Observation.MaxRows;
    public const string InputCard = "card", InputCard2 = "card2", InputDeck = "deck", InputNum = "num", InputKind = "kind", InputValid = "valid", InputAction = "is_action";
    public const string OutputLogits = "logits", OutputValue = "value", OutputKeep = "keep", OutputUnseen = "unseen";

    private static readonly Dictionary<string, InferenceSession> Sessions = new(StringComparer.Ordinal);
    private readonly InferenceSession _session;
    private readonly GreedyPolicy _fallback = new(1);
    private readonly Random _random;
    private readonly double _temperature;
    private readonly long[] _card = new long[Rows], _card2 = new long[Rows], _deck = new long[Rows], _kind = new long[Rows];
    private readonly float[] _num = new float[Rows * Observation.Width], _valid = new float[Rows], _action = new float[Rows];

    public string Name => "neural";

    /// <summary>退回贪心的次数；<see cref="Decisions"/> 是做过的决定数。</summary>
    public int Fallbacks { get; private set; }
    public int Decisions { get; private set; }
    /// <summary>上一个决定是不是退回了贪心。</summary>
    public bool LastWasFallback { get; private set; }
    /// <summary>上一次输入被截断时的具体原因；没有截断则为 None。</summary>
    public ObservationOverflow LastOverflowReasons { get; private set; }
    public float LastValue { get; private set; } = float.NaN;

    /// <summary>每答一个决定调用一次：编好的行、动作行的分数、胜率、换牌的分。给对拍用（--dump-model）。</summary>
    public Action<Observation, float[], float, float[]> OnOutput { get; set; }

    /// <summary>一个回合里同一种动作（同一种类、同一张牌、同一个目标，是一个选择的话再加上选的是哪几张）至多给网络挑这么多次。
    /// <para>线策略的循环靠一个编码里没有的计数知道什么时候停（这一回合转了几轮），学它的网络不知道：第一代（2026-12-14）自己打的时候
    /// 4,106 局里 401 局一个回合超过 300 个动作，最后一步都是激活恩佐斯或者在它的选择里挑。过了这个数，这一种动作这一回合不再给它挑；
    /// 剩下的一个不剩时照原样给。和贪心策略的「重复可打的牌」是同一条规则：策略要有防空转的护栏。</para></summary>
    public const int RepeatLimit = 24;
    private readonly Dictionary<string, int> _repeats = new(StringComparer.Ordinal);
    private Game _game;
    private int _turn = -1;

    /// <summary>护栏起作用的决定数（那一次有动作因为这一回合做得太多被拿走了）。</summary>
    public int Guarded { get; private set; }

    /// <summary>整个进程里的合计（矩阵的一份是一个进程，策略一局一局地建，只能记在这儿）：决定数、退回贪心的次数、护栏起作用的决定数。</summary>
    public static int AllDecisions, AllFallbacks, AllGuarded;

    /// <summary>一轮跑完以后的一行：网络策略决定了多少次、多少次退回了贪心、多少次护栏拿走了动作。没用网络策略时是空串。</summary>
    public static string Summary() => AllDecisions == 0 ? ""
        : $"neural policy: {AllDecisions} decisions, {AllFallbacks} fell back to the greedy policy, {AllGuarded} lost an action to the repeat guard ({RepeatLimit} of one action a turn)";

    public NeuralPolicy(string model, int seed, double temperature = 0)
    {
        if (model == null) throw new ArgumentException("the neural policy needs a model file (--model)", nameof(model));
        _session = Session(model);
        _random = new Random(seed);
        _temperature = temperature;
    }

    /// <summary>一个模型文件一个会话，整个进程共用：矩阵模式一局一局地建策略，不能每局都把模型读一遍。</summary>
    public static InferenceSession Session(string path)
    {
        lock (Sessions)
        {
            if (Sessions.TryGetValue(path, out InferenceSession session)) return session;
            var options = new SessionOptions { GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL, IntraOpNumThreads = 1, InterOpNumThreads = 1 };
            session = new InferenceSession(path, options);
            Sessions.Add(path, session);
            return session;
        }
    }

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        Decisions++;
        AllDecisions++;
        LastValue = float.NaN;
        LastWasFallback = false;
        LastOverflowReasons = ObservationOverflow.None;
        IReadOnlyList<PlayerTask> allowed = player.Choice?.ChoiceType == ChoiceType.MULLIGAN ? legal : Allowed(game, legal);
        Observation observation = Observation.Build(game, player, allowed);
        LastOverflowReasons = observation.OverflowReasons;
        if (observation.Overflow || observation.Rows > Rows) return Fallback(game, player, allowed);
        Pack(observation);
        using var outputs = _session.Run(Inputs());
        if (outputs.First(output => output.Name == OutputUnseen).AsTensor<long>().GetValue(0) != 0) return Fallback(game, player, allowed);
        LastValue = outputs.First(output => output.Name == OutputValue).AsTensor<float>().GetValue(0);
        float[] keepOut = outputs.First(output => output.Name == OutputKeep).AsTensor<float>().ToArray();
        float[] scores = outputs.First(output => output.Name == OutputLogits).AsTensor<float>().ToArray();
        OnOutput?.Invoke(observation, scores, LastValue, keepOut);
        if (observation.Mulligan)
        {
            PlayerTask kept = Keep(observation, keepOut, legal);
            return kept ?? Fallback(game, player, legal);
        }
        int start = observation.ActionStart, count = observation.Actions;
        if (count == 0) return Fallback(game, player, allowed);
        float[] logits = scores;
        int best = start;
        if (_temperature <= 0)
        {
            for (int row = start + 1; row < start + count; row++)
                if (logits[row] > logits[best]) best = row;
        }
        else
        {
            double total = 0;
            var weights = new double[count];
            for (int i = 0; i < count; i++)
            {
                weights[i] = Math.Exp((logits[start + i] - logits[start]) / _temperature);
                total += weights[i];
            }
            double pick = _random.NextDouble() * total;
            for (int i = 0; i < count; i++)
            {
                best = start + i;
                pick -= weights[i];
                if (pick <= 0) break;
            }
        }
        PlayerTask chosen = allowed[best - start];
        Count(game, chosen);
        return chosen;
    }

    // 护栏：这一回合做得太多的那几种动作先拿走。留下的一个不剩（挂着的选择只剩这几个选项）就照原样给。
    private IReadOnlyList<PlayerTask> Allowed(Game game, IReadOnlyList<PlayerTask> legal)
    {
        if (!ReferenceEquals(game, _game) || game.Turn != _turn)
        {
            _game = game;
            _turn = game.Turn;
            _repeats.Clear();
        }
        var kept = new List<PlayerTask>(legal.Count);
        bool dropped = false;
        foreach (PlayerTask task in legal)
        {
            if (_repeats.TryGetValue(Runner.Key(task, game), out int count) && count >= RepeatLimit) dropped = true;
            else kept.Add(task);
        }
        if (!dropped) return legal;
        if (kept.Count == 0) return legal;
        Guarded++;
        AllGuarded++;
        return kept;
    }

    private void Count(Game game, PlayerTask task)
    {
        if (game.Turn != _turn) return;
        string key = Runner.Key(task, game);
        _repeats.TryGetValue(key, out int count);
        _repeats[key] = count + 1;
    }

    private PlayerTask Fallback(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        Fallbacks++;
        AllFallbacks++;
        LastWasFallback = true;
        PlayerTask task = _fallback.Choose(game, player, legal);
        if (player.Choice?.ChoiceType != ChoiceType.MULLIGAN) Count(game, task);
        return task;
    }

    // 最后一个参数 false：数组按行优先摆（第一维最外），不是倒过来的次序。
    private List<NamedOnnxValue> Inputs() => new()
    {
        NamedOnnxValue.CreateFromTensor(InputCard, new DenseTensor<long>(_card, new[] { 1, Rows }, false)),
        NamedOnnxValue.CreateFromTensor(InputCard2, new DenseTensor<long>(_card2, new[] { 1, Rows }, false)),
        NamedOnnxValue.CreateFromTensor(InputDeck, new DenseTensor<long>(_deck, new[] { 1, Rows }, false)),
        NamedOnnxValue.CreateFromTensor(InputNum, new DenseTensor<float>(_num, new[] { 1, Rows, Observation.Width }, false)),
        NamedOnnxValue.CreateFromTensor(InputKind, new DenseTensor<long>(_kind, new[] { 1, Rows }, false)),
        NamedOnnxValue.CreateFromTensor(InputValid, new DenseTensor<float>(_valid, new[] { 1, Rows }, false)),
        NamedOnnxValue.CreateFromTensor(InputAction, new DenseTensor<float>(_action, new[] { 1, Rows }, false)),
    };

    /// <summary>把编码好的行放进输入缓冲：真行在前，后面补空行。候选行没有原型时（对方职业在统计文件里没有）valid 为 0，
    /// 网络不读那一行；候选行之外都是 1。</summary>
    private void Pack(Observation observation)
    {
        Array.Fill(_card, -1L);
        Array.Fill(_card2, -1L);
        Array.Fill(_deck, -1L);
        Array.Clear(_kind);
        Array.Clear(_num);
        Array.Clear(_valid);
        Array.Clear(_action);
        for (int row = 0; row < observation.Rows; row++)
        {
            _card[row] = observation.Card[row];
            _card2[row] = observation.Card2[row];
            _deck[row] = observation.Deck[row];
            _kind[row] = observation.Kind(row);
            _valid[row] = observation.Kind(row) == Observation.KindCandidate && observation.Deck[row] < 0 ? 0 : 1;
            if (row >= observation.ActionStart) _action[row] = 1;
            for (int slot = 0; slot < Observation.Width; slot++) _num[row * Observation.Width + slot] = observation.Num[row * Observation.Width + slot];
        }
    }

    // 换牌：模型说留的手牌各行，合成「留下哪几张」的一个合法决定。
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
}
