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
/// <para>模型的输入（格式 3，一批一份）：状态张量 card、card2、deck、kind 是整数 [批, <see cref="Rows"/>]，num、valid 是单精度
/// [批, <see cref="Rows"/>] 和 [批, <see cref="Rows"/>, 16]，行不够的地方补空行（valid 为 0）；候选行没有原型时（对方职业
/// 在统计文件里没有）valid 也是 0。动作从状态行里拿出来单独成张量：a_card、a_card2 是整数 [批, <see cref="ActionRows"/>]，
/// a_num 是 [批, <see cref="ActionRows"/>, 16]，a_valid 和 is_action 是 [批, <see cref="ActionRows"/>]，两者同步（真动作行是 1，
/// 补空的行是 0）。卡组画像 deck_num 是 [批, 9, <see cref="Observation.ProfileLen"/>]、deck_valid 是 [批, 9]：第 0 份是
/// 我方牌表的画像，第 1 到 8 份按候选行的原型序号取（没有原型的那份全 0、deck_valid 为 0）。
/// 输出：logits [批, <see cref="Rows"/> + <see cref="ActionRows"/>]，状态行的段在前、动作的段在后，只有动作段有意义；
/// value [批] 是报的胜率；keep [批, 10] 是换牌时手牌每一行留不留；unseen [批] 是输入里训练时没见过的卡有几张。</para>
/// <para>模型自带的词表在装载时核对（<see cref="Session"/>：元数据的 card_vocab、arch_vocab 和引擎的卡表、原型表一张一张对，
/// 对不上抛 <see cref="InvalidOperationException"/> 并说出第一处不同的位置；旧模型没有元数据，按空词表处理，同样报错——这是有意的）。</para>
/// <para>三种情况不硬答，退回贪心并记一次（<see cref="Fallbacks"/>）：输入里有训练时没见过的卡而 <see cref="RefuseUnseenCards"/>
/// 开着（默认开；关掉照常评估），状态行数超过上限，没有可答的合法动作（换牌合成不出「留」的决定也算）。动作多过
/// <see cref="ActionRows"/> 不在这一列：观察只编进前一段并记诊断位，决定照答。</para>
/// <para>一个回合里同一种动作至多挑 <see cref="RepeatLimit"/> 次（<see cref="Guarded"/> 记它起作用的次数）：学来的循环没有「该停了」这一步。</para>
/// </summary>
public sealed class NeuralPolicy : IValuePolicy
{
    public const int Rows = Observation.MaxRows;
    /// <summary>动作张量的行数（合法动作更多时观察只编进这么多，多出的截断只记诊断位，不退回）。</summary>
    public const int ActionRows = Observation.MaxActions;
    public const string InputCard = "card", InputCard2 = "card2", InputDeck = "deck", InputNum = "num", InputKind = "kind", InputValid = "valid";
    public const string InputACard = "a_card", InputACard2 = "a_card2", InputANum = "a_num", InputAValid = "a_valid", InputAction = "is_action";
    public const string InputDeckNum = "deck_num", InputDeckValid = "deck_valid";
    public const string OutputLogits = "logits", OutputValue = "value", OutputKeep = "keep", OutputUnseen = "unseen";
    /// <summary>ONNX 元数据里词表的键（训练器导出时写；值都是 \n 连接的串）。</summary>
    public const string MetaCardVocab = "card_vocab", MetaArchVocab = "arch_vocab";
    /// <summary>ONNX 元数据里卡组画像长度的键（值是十进制数，等于 <see cref="Observation.ProfileLen"/>）。</summary>
    public const string MetaDeckProfileLen = "deck_profile_len";

    /// <summary>开着（默认）：模型报的「没见过的卡」不是 0 的决定照旧退回贪心并计数；关掉照常评估（给实验用）。</summary>
    public static bool RefuseUnseenCards { get; set; } = true;

    private static readonly Dictionary<string, InferenceSession> Sessions = new(StringComparer.Ordinal);
    private readonly InferenceSession _session;
    private readonly GreedyPolicy _fallback = new(1);
    private readonly Random _random;
    private readonly double _temperature;
    private readonly long[] _card = new long[Rows], _card2 = new long[Rows], _deck = new long[Rows], _kind = new long[Rows];
    private readonly float[] _num = new float[Rows * Observation.Width], _valid = new float[Rows];
    private readonly long[] _aCard = new long[ActionRows], _aCard2 = new long[ActionRows];
    private readonly float[] _aNum = new float[ActionRows * Observation.Width], _aValid = new float[ActionRows], _action = new float[ActionRows];
    private readonly float[] _deckNum = new float[(Observation.MaxCandidates + 1) * Observation.ProfileLen], _deckValid = new float[Observation.MaxCandidates + 1];
    /// <summary>最近一次 Run 实际打包的 deck_num/deck_valid（9 × 52、9）：--dump-model 把它们带进对拍 JSON——
    /// 模型的分数是喂了这两张算出来的，torch 那边重算要同一批输入；dump 里不带或带全 0 对拍必红。</summary>
    public float[] LastDeckNum { get; } = new float[(Observation.MaxCandidates + 1) * Observation.ProfileLen];
    public float[] LastDeckValid { get; } = new float[Observation.MaxCandidates + 1];

    public string Name => "neural";

    /// <summary>退回贪心的次数；<see cref="Decisions"/> 是做过的决定数。</summary>
    public int Fallbacks { get; private set; }
    public int Decisions { get; private set; }
    /// <summary>上一个决定是不是退回了贪心。</summary>
    public bool LastWasFallback { get; private set; }
    /// <summary>上一次输入被截断时的具体原因；没有截断则为 None。截断是诊断，不改变决定（动作的截断不退回）。</summary>
    public ObservationOverflow LastOverflowReasons { get; private set; }
    public float LastValue { get; private set; } = float.NaN;

    /// <summary>每答一个决定调用一次：编好的行、模型输出的分数（<see cref="Rows"/> + <see cref="ActionRows"/> 个，动作的分数
    /// 在 <see cref="Rows"/> 之后）、胜率、换牌的分。给对拍用（--dump-model）。</summary>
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

    /// <summary>一个模型文件一个会话，整个进程共用：矩阵模式一局一局地建策略，不能每局都把模型读一遍。
    /// <para>装载时把模型自带的词表和引擎这一边的对一遍：元数据的 card_vocab 对引擎的整张卡表、arch_vocab 对原型表的名字、
    /// deck_profile_len 对画像长度，对不上抛 <see cref="InvalidOperationException"/>。元数据的键不存在按空词表处理——
    /// 旧模型文件会在这里报错，这是有意的（格式 3 起模型必须自带词表）。核对没过的会话不进缓存，也不留给进程。</para></summary>
    public static InferenceSession Session(string path)
    {
        lock (Sessions)
        {
            if (Sessions.TryGetValue(path, out InferenceSession session)) return session;
            var options = new SessionOptions { GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL, IntraOpNumThreads = 1, InterOpNumThreads = 1 };
            session = new InferenceSession(path, options);
            try
            {
                Dictionary<string, string> metadata = session.ModelMetadata?.CustomMetadataMap ?? new Dictionary<string, string>();
                metadata.TryGetValue(MetaCardVocab, out string cardText);
                metadata.TryGetValue(MetaArchVocab, out string archText);
                metadata.TryGetValue(MetaDeckProfileLen, out string profileText);
                CheckVocabulary(cardText?.Split('\n') ?? Array.Empty<string>(), archText?.Split('\n') ?? Array.Empty<string>());
                if (profileText != null && (!int.TryParse(profileText, out int len) || len != Observation.ProfileLen))
                    throw new InvalidOperationException($"deck_profile_len is \"{profileText}\", the policy packs {Observation.ProfileLen} numbers of deck profile");
            }
            catch (Exception)
            {
                session.Dispose();
                throw;
            }
            Sessions.Add(path, session);
            return session;
        }
    }

    /// <summary>模型自带的词表和引擎这一边的一张一张对：卡牌对 <see cref="CardIndex.Ids"/>（整张卡表按字符序），原型对
    /// <see cref="Archetypes.Table"/> 的名字。对不上抛 <see cref="InvalidOperationException"/>，消息说出第一处不同的位置
    /// 和两边各是什么；一方到头了在共同长度那里报。proof 直接调它（造一份改了元数据的 ONNX 不现实）。</summary>
    public static void CheckVocabulary(string[] cardVocab, string[] archVocab)
    {
        Compare(cardVocab, CardIndex.Ids, "card vocab");
        Compare(archVocab, Archetypes.Table.Select(entry => entry.Name).ToArray(), "arch vocab");
    }

    private static void Compare(string[] modelVocab, IReadOnlyList<string> engineVocab, string what)
    {
        int shared = Math.Min(modelVocab.Length, engineVocab.Count);
        for (int i = 0; i < shared; i++)
            if (modelVocab[i] != engineVocab[i])
                throw new InvalidOperationException($"{what} differs at {i}: the model has \"{modelVocab[i]}\", the engine has \"{engineVocab[i]}\"");
        if (modelVocab.Length != engineVocab.Count)
            throw new InvalidOperationException($"{what} differs at {shared}: the model has {modelVocab.Length} ids, the engine has {engineVocab.Count}");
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
        if (observation.Rows > Rows) return Fallback(game, player, allowed);
        Pack(observation);
        using var outputs = _session.Run(Inputs());
        if (RefuseUnseenCards && outputs.First(output => output.Name == OutputUnseen).AsTensor<long>().GetValue(0) != 0)
            return Fallback(game, player, allowed);
        LastValue = outputs.First(output => output.Name == OutputValue).AsTensor<float>().GetValue(0);
        float[] keepOut = outputs.First(output => output.Name == OutputKeep).AsTensor<float>().ToArray();
        float[] scores = outputs.First(output => output.Name == OutputLogits).AsTensor<float>().ToArray();
        OnOutput?.Invoke(observation, scores, LastValue, keepOut);
        if (observation.Mulligan)
        {
            PlayerTask kept = Keep(observation, keepOut, legal);
            return kept ?? Fallback(game, player, legal);
        }
        int count = observation.ActionCount;
        if (count == 0) return Fallback(game, player, allowed);
        float[] logits = scores;
        int start = Rows;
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
        NamedOnnxValue.CreateFromTensor(InputACard, new DenseTensor<long>(_aCard, new[] { 1, ActionRows }, false)),
        NamedOnnxValue.CreateFromTensor(InputACard2, new DenseTensor<long>(_aCard2, new[] { 1, ActionRows }, false)),
        NamedOnnxValue.CreateFromTensor(InputANum, new DenseTensor<float>(_aNum, new[] { 1, ActionRows, Observation.Width }, false)),
        NamedOnnxValue.CreateFromTensor(InputAValid, new DenseTensor<float>(_aValid, new[] { 1, ActionRows }, false)),
        NamedOnnxValue.CreateFromTensor(InputAction, new DenseTensor<float>(_action, new[] { 1, ActionRows }, false)),
        NamedOnnxValue.CreateFromTensor(InputDeckNum, new DenseTensor<float>(_deckNum, new[] { 1, Observation.MaxCandidates + 1, Observation.ProfileLen }, false)),
        NamedOnnxValue.CreateFromTensor(InputDeckValid, new DenseTensor<float>(_deckValid, new[] { 1, Observation.MaxCandidates + 1 }, false)),
    };

    /// <summary>把编码好的行放进输入缓冲：真行在前，后面补空行。状态张量装观察的状态行（动作不再在状态行块里）；
    /// 候选行没有原型时（对方职业在统计文件里没有）valid 为 0，网络不读那一行，候选行之外都是 1。
    /// 动作张量装观察的动作行（观察已按 <see cref="ActionRows"/> 截断），a_valid 和 is_action 同步：真动作行是 1，补空的行是 0。
    /// 卡组画像：第 0 份是观察的 <see cref="Observation.MineProfile"/>（deck_valid[0] 为 1），第 1 到 8 份按候选行的原型序号取
    /// <see cref="Archetypes.Table"/> 里那一份的画像，不是候选的行全 0、deck_valid 为 0。</summary>
    private void Pack(Observation observation)
    {
        Array.Fill(_card, -1L);
        Array.Fill(_card2, -1L);
        Array.Fill(_deck, -1L);
        Array.Clear(_kind);
        Array.Clear(_num);
        Array.Clear(_valid);
        Array.Fill(_aCard, -1L);
        Array.Fill(_aCard2, -1L);
        Array.Clear(_aNum);
        Array.Clear(_aValid);
        Array.Clear(_action);
        Array.Clear(_deckNum);
        Array.Clear(_deckValid);
        for (int row = 0; row < Math.Min(observation.Rows, Rows); row++)
        {
            _card[row] = observation.Card[row];
            _card2[row] = observation.Card2[row];
            _deck[row] = observation.Deck[row];
            _kind[row] = observation.Kind(row);
            _valid[row] = observation.Kind(row) == Observation.KindCandidate && observation.Deck[row] < 0 ? 0 : 1;
            for (int slot = 0; slot < Observation.Width; slot++) _num[row * Observation.Width + slot] = observation.Num[row * Observation.Width + slot];
        }
        int count = Math.Min(observation.ActionCount, ActionRows);
        for (int i = 0; i < count; i++)
        {
            _aCard[i] = observation.ActionCard[i];
            _aCard2[i] = observation.ActionCard2[i];
            _aValid[i] = 1;
            _action[i] = 1;
            for (int slot = 0; slot < Observation.Width; slot++) _aNum[i * Observation.Width + slot] = observation.ActionNum[i * Observation.Width + slot];
        }
        short[] mine = observation.MineProfile;
        _deckValid[0] = 1;
        if (mine != null)
            for (int slot = 0; slot < Observation.ProfileLen; slot++) _deckNum[slot] = mine[slot];
        for (int i = 0; i < Observation.MaxCandidates; i++)
        {
            // 候选行是固定块的最后 MaxCandidates 行（固定块 = 全局 0、资源 1–2、英雄 3–8、我的卡组 9、候选 10–17）。
            int arch = observation.Deck[Observation.FixedRows - Observation.MaxCandidates + i];
            if (arch < 0) continue;
            var profile = Archetypes.Table[arch].Profile;
            if (profile == null) continue;
            _deckValid[1 + i] = 1;
            for (int slot = 0; slot < Observation.ProfileLen; slot++) _deckNum[(1 + i) * Observation.ProfileLen + slot] = profile[slot];
        }
        Array.Copy(_deckNum, LastDeckNum, _deckNum.Length);
        Array.Copy(_deckValid, LastDeckValid, _deckValid.Length);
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
