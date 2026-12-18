using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace LeagueSim;

/// <summary>
/// 评估器：一批编码好的观察（状态行、动作行、卡组画像都在 <see cref="Observation"/> 里）进一次 ONNX 推理，
/// 每份观察拿回一份 <see cref="EvaluatorResult"/>，返回与批一一对应。NeuralPolicy（批为一、一次一个决定）和
/// 搜索（MctsPolicy，叶子的先验和值）都走这一个口。
/// </summary>
public interface IEvaluator : IDisposable
{
    /// <summary>一批观察（状态行、动作行、画像都在观察里）一次推理；返回与批一一对应。</summary>
    EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch);
}

/// <summary>
/// 一份观察的推理结果。Logits 是动作的分数，min(ActionCount, MaxActions) 个，与观察的动作一一对应（观察已按 512
/// 截断，所以就是 ActionCount 个）；Value 是编码时行动方的胜率 0..1，WinNow/LoseSoon 是两个随状态走的辅助头；
/// Keep 是换牌时手牌每一行的「留」（10 个）；Belief 是对方候选卡组上的分布（8 个，不是候选的行是 0）；Route 是
/// 路线头的 8 个数；Unseen 是输入里训练时没见过的卡有几张。
/// </summary>
public sealed class EvaluatorResult
{
    public float[] Logits;        // min(ActionCount, MaxActions) 个，与观察的动作一一对应
    public float Value;           // 编码时行动方的胜率 0..1
    public float WinNow, LoseSoon;
    public float[] Keep;          // 10
    public float[] Belief;        // 8
    public float[] Route;         // 8
    public long Unseen;
}

/// <summary>
/// ONNX 的 <see cref="IEvaluator"/>：一个模型文件一个会话，整个进程共用（矩阵模式一局一局地建策略，不能每局都把模型
/// 读一遍）。装载时把模型自带的词表和引擎这一边的一张一张对：元数据的 card_vocab 对引擎的整张卡表、arch_vocab 对原型表
/// 的名字、deck_profile_len 对画像长度，对不上抛 <see cref="InvalidOperationException"/> 并说出第一处不同的位置和两边
/// 各是什么。元数据的键不存在按空词表处理——旧模型文件会在这里报错，这是有意的（格式 3 起模型必须自带词表）。
/// 核对没过的会话不进缓存，也不留给进程。
/// <para>输入 13 个（格式 3 的定长打包，torch 导出和 fixture 用的就是这些名字）：状态张量 card、card2、deck、kind 是
/// int64 [批, <see cref="Rows"/>]，num 是 float [批, <see cref="Rows"/>, 16]，valid 是 float [批, <see cref="Rows"/>]；
/// 动作单独成张量 a_card、a_card2 是 int64 [批, <see cref="ActionRows"/>]，a_num 是 [批, <see cref="ActionRows"/>, 16]，
/// a_valid 和 is_action 是 [批, <see cref="ActionRows"/>]，两者同步（真动作行是 1，补空的行是 0；观察已按
/// <see cref="ActionRows"/> 截断）；卡组画像 deck_num 是 [批, 9, <see cref="Observation.ProfileLen"/>]、deck_valid 是
/// [批, 9]：第 0 份是我方牌表的画像，第 1 到 8 份按候选行的原型序号取（没有原型的那份全 0、deck_valid 为 0）。
/// 状态行不够补空行（valid 为 0，kind 为 0）；候选行没有原型时（对方职业在统计文件里没有）valid 也是 0，网络不读那一行。
/// 缓冲按批数 n 一次分配（行优先：[n·171]、[n·171·16]、[n·512]、[n·512·16]……），不每观察一个数组再拼；一批一次
/// <see cref="InferenceSession.Run"/>。</para>
/// <para>输出 8 个：logits float [批, 512]（与动作张量对齐；is_action 为 0 的位置是 −1e9；C# 只读前
/// min(ActionCount, 512) 个）、value、win_now、lose_soon float [批]、keep float [批, 10]、belief float [批, 8]、
/// route float [批, 8]、unseen int64 [批]。</para>
/// </summary>
public sealed class OnnxEvaluator : IEvaluator
{
    public const int Rows = Observation.MaxRows;
    /// <summary>动作张量的行数（合法动作更多时观察只编进这么多，多出的截断只记诊断位，不退回）。</summary>
    public const int ActionRows = Observation.MaxActions;
    public const string InputCard = "card", InputCard2 = "card2", InputDeck = "deck", InputNum = "num", InputKind = "kind", InputValid = "valid";
    public const string InputACard = "a_card", InputACard2 = "a_card2", InputANum = "a_num", InputAValid = "a_valid", InputAction = "is_action";
    public const string InputDeckNum = "deck_num", InputDeckValid = "deck_valid";
    public const string OutputLogits = "logits", OutputValue = "value", OutputWinNow = "win_now", OutputLoseSoon = "lose_soon",
        OutputKeep = "keep", OutputBelief = "belief", OutputRoute = "route", OutputUnseen = "unseen";
    /// <summary>ONNX 元数据里词表的键（训练器导出时写；值都是 \n 连接的串）。</summary>
    public const string MetaCardVocab = "card_vocab", MetaArchVocab = "arch_vocab";
    /// <summary>ONNX 元数据里卡组画像长度的键（值是十进制数，等于 <see cref="Observation.ProfileLen"/>）。</summary>
    public const string MetaDeckProfileLen = "deck_profile_len";

    private static readonly Dictionary<string, InferenceSession> Sessions = new(StringComparer.Ordinal);
    private readonly InferenceSession _session;

    public OnnxEvaluator(string model) => _session = Session(model);

    /// <summary>一个模型文件一个会话，整个进程共用：装载时核对词表和画像长度（见类的说明），对不上的会话 Dispose
    /// 不进缓存。会话本身按路径缓存，锁内建。</summary>
    public static InferenceSession Session(string path)
    {
        lock (Sessions)
        {
            if (Sessions.TryGetValue(path, out InferenceSession session)) return session;
            var options = new SessionOptions { GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL, IntraOpNumThreads = 1, InterOpNumThreads = 1 };
            // SOLOSTONE_ORT_DEVICE=cuda：先挂 CUDA 提供者再落回 CPU（负责人 2026-12-18 的 GPU 路线；批 32 起划算）。
            // 环境里没有 CUDA 运行库时 AppendExecutionProvider_CUDA 抛异常——退回 CPU 并打一行，不炸训练。
            if (string.Equals(Environment.GetEnvironmentVariable("SOLOSTONE_ORT_DEVICE"), "cuda", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    options.AppendExecutionProvider_CUDA(0);
                    Console.WriteLine($"ort: CUDA execution provider enabled for {Path.GetFileName(path)}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"ort: CUDA provider unavailable ({ex.GetType().Name}: {ex.Message}); falling back to CPU");
                }
            }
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

    /// <summary>一批一次推理。真行在前、补空的行在后：状态张量装观察的状态行（不够 171 行补空行；状态行数设计里
    /// 不会再溢出，超过 <see cref="Rows"/> 的防御性裁剪保留）；动作张量装观察的动作行，a_valid 和 is_action 同步；
    /// 卡组画像第 0 份是观察的 <see cref="Observation.MineProfile"/>、第 1 到 8 份按候选行的原型序号取
    /// <see cref="Archetypes.Table"/> 里那一份的画像（错位见 <see cref="PackDecks"/> 的注释）。空批直接返回，不进推理。</summary>
    public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
    {
        int n = batch.Count;
        if (n == 0) return Array.Empty<EvaluatorResult>();
        var card = new long[n * Rows];
        var card2 = new long[n * Rows];
        var deck = new long[n * Rows];
        var kind = new long[n * Rows];
        var num = new float[n * Rows * Observation.Width];
        var valid = new float[n * Rows];
        var aCard = new long[n * ActionRows];
        var aCard2 = new long[n * ActionRows];
        var aNum = new float[n * ActionRows * Observation.Width];
        var aValid = new float[n * ActionRows];
        var isAction = new float[n * ActionRows];
        var deckNum = new float[n * (Observation.MaxCandidates + 1) * Observation.ProfileLen];
        var deckValid = new float[n * (Observation.MaxCandidates + 1)];
        Array.Fill(card, -1L);
        Array.Fill(card2, -1L);
        Array.Fill(deck, -1L);
        Array.Fill(aCard, -1L);
        Array.Fill(aCard2, -1L);
        for (int b = 0; b < n; b++)
        {
            Observation observation = batch[b];
            int rows = Math.Min(observation.Rows, Rows);
            for (int row = 0; row < rows; row++)
            {
                card[b * Rows + row] = observation.Card[row];
                card2[b * Rows + row] = observation.Card2[row];
                deck[b * Rows + row] = observation.Deck[row];
                kind[b * Rows + row] = observation.Kind(row);
                valid[b * Rows + row] = observation.Kind(row) == Observation.KindCandidate && observation.Deck[row] < 0 ? 0 : 1;
                for (int slot = 0; slot < Observation.Width; slot++)
                    num[(b * Rows + row) * Observation.Width + slot] = observation.Num[row * Observation.Width + slot];
            }
            int count = Math.Min(observation.ActionCount, ActionRows);
            for (int i = 0; i < count; i++)
            {
                aCard[b * ActionRows + i] = observation.ActionCard[i];
                aCard2[b * ActionRows + i] = observation.ActionCard2[i];
                aValid[b * ActionRows + i] = 1;
                isAction[b * ActionRows + i] = 1;
                for (int slot = 0; slot < Observation.Width; slot++)
                    aNum[(b * ActionRows + i) * Observation.Width + slot] = observation.ActionNum[i * Observation.Width + slot];
            }
            PackDecks(observation, deckNum, b * (Observation.MaxCandidates + 1) * Observation.ProfileLen,
                deckValid, b * (Observation.MaxCandidates + 1));
        }
        var inputs = new List<NamedOnnxValue>(13)
        {
            NamedOnnxValue.CreateFromTensor(InputCard, new DenseTensor<long>(card, new[] { n, Rows }, false)),
            NamedOnnxValue.CreateFromTensor(InputCard2, new DenseTensor<long>(card2, new[] { n, Rows }, false)),
            NamedOnnxValue.CreateFromTensor(InputDeck, new DenseTensor<long>(deck, new[] { n, Rows }, false)),
            NamedOnnxValue.CreateFromTensor(InputNum, new DenseTensor<float>(num, new[] { n, Rows, Observation.Width }, false)),
            NamedOnnxValue.CreateFromTensor(InputKind, new DenseTensor<long>(kind, new[] { n, Rows }, false)),
            NamedOnnxValue.CreateFromTensor(InputValid, new DenseTensor<float>(valid, new[] { n, Rows }, false)),
            NamedOnnxValue.CreateFromTensor(InputACard, new DenseTensor<long>(aCard, new[] { n, ActionRows }, false)),
            NamedOnnxValue.CreateFromTensor(InputACard2, new DenseTensor<long>(aCard2, new[] { n, ActionRows }, false)),
            NamedOnnxValue.CreateFromTensor(InputANum, new DenseTensor<float>(aNum, new[] { n, ActionRows, Observation.Width }, false)),
            NamedOnnxValue.CreateFromTensor(InputAValid, new DenseTensor<float>(aValid, new[] { n, ActionRows }, false)),
            NamedOnnxValue.CreateFromTensor(InputAction, new DenseTensor<float>(isAction, new[] { n, ActionRows }, false)),
            NamedOnnxValue.CreateFromTensor(InputDeckNum, new DenseTensor<float>(deckNum, new[] { n, Observation.MaxCandidates + 1, Observation.ProfileLen }, false)),
            NamedOnnxValue.CreateFromTensor(InputDeckValid, new DenseTensor<float>(deckValid, new[] { n, Observation.MaxCandidates + 1 }, false)),
        };
        using var outputs = _session.Run(inputs);
        T[] Fetch<T>(string name) where T : struct
        {
            foreach (DisposableNamedOnnxValue output in outputs)
                if (output.Name == name)
                    return output.AsTensor<T>().ToArray();
            throw new InvalidOperationException("the model has no output named " + name);
        }
        float[] flatLogits = Fetch<float>(OutputLogits);
        float[] flatValue = Fetch<float>(OutputValue);
        float[] flatWinNow = Fetch<float>(OutputWinNow);
        float[] flatLoseSoon = Fetch<float>(OutputLoseSoon);
        float[] flatKeep = Fetch<float>(OutputKeep);
        float[] flatBelief = Fetch<float>(OutputBelief);
        float[] flatRoute = Fetch<float>(OutputRoute);
        long[] flatUnseen = Fetch<long>(OutputUnseen);
        var results = new EvaluatorResult[n];
        for (int b = 0; b < n; b++)
        {
            Observation observation = batch[b];
            int scored = Math.Min(observation.ActionCount, ActionRows);
            var logits = new float[scored];
            Array.Copy(flatLogits, b * ActionRows, logits, 0, scored);
            results[b] = new EvaluatorResult
            {
                Logits = logits,
                Value = flatValue[b],
                WinNow = flatWinNow[b],
                LoseSoon = flatLoseSoon[b],
                Keep = Slice(flatKeep, b * Observation.MaxHand, Observation.MaxHand),
                Belief = Slice(flatBelief, b * Observation.MaxCandidates, Observation.MaxCandidates),
                Route = Slice(flatRoute, b * Observation.MaxCandidates, Observation.MaxCandidates),
                Unseen = flatUnseen[b],
            };
        }
        return results;
    }

    private static float[] Slice(float[] source, int start, int length)
    {
        var part = new float[length];
        Array.Copy(source, start, part, 0, length);
        return part;
    }

    /// <summary>卡组画像 9 份打进 deck_num/deck_valid 的一片（批的第 b 份从 numOffset/validOffset 起，先清这片）：
    /// 第 0 份是观察的 <see cref="Observation.MineProfile"/>（deck_valid[0] 为 1），第 1 到 8 份按候选行的原型序号取
    /// <see cref="Archetypes.Table"/> 里那一份的画像，不是候选的行全 0、deck_valid 为 0。候选行是固定块的最后
    /// MaxCandidates 行（固定块 = 全局 0、资源 1–2、英雄 3–8、我的卡组 9、候选 10–17），所以第 i 份画像读的是
    /// FixedRows − MaxCandidates + i 行——候选段的行号要先减去候选段自己占的行数，这个错位 2b 修过。
    /// NeuralPolicy 的 LastDeckNum/LastDeckValid（对拍 dump 要带的两个数组）也用它打包，两边不会漂。</summary>
    internal static void PackDecks(Observation observation, float[] deckNum, int numOffset, float[] deckValid, int validOffset)
    {
        Array.Clear(deckNum, numOffset, (Observation.MaxCandidates + 1) * Observation.ProfileLen);
        Array.Clear(deckValid, validOffset, Observation.MaxCandidates + 1);
        short[] mine = observation.MineProfile;
        deckValid[validOffset] = 1;
        if (mine != null)
            for (int slot = 0; slot < Observation.ProfileLen; slot++) deckNum[numOffset + slot] = mine[slot];
        for (int i = 0; i < Observation.MaxCandidates; i++)
        {
            int arch = observation.Deck[Observation.FixedRows - Observation.MaxCandidates + i];
            if (arch < 0) continue;
            var profile = Archetypes.Table[arch].Profile;
            if (profile == null) continue;
            deckValid[validOffset + 1 + i] = 1;
            for (int slot = 0; slot < Observation.ProfileLen; slot++) deckNum[numOffset + (1 + i) * Observation.ProfileLen + slot] = profile[slot];
        }
    }

    /// <summary>空实现：会话按模型文件进程级共享（<see cref="Session"/>），评估器对象本身没有要还的资源；
    /// IDisposable 只为 <see cref="IEvaluator"/> 的形状（using 用得上）。</summary>
    public void Dispose() { }
}
