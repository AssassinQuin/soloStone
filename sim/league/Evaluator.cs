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
/// 一份观察的推理结果。头是可选的：模型只导出它训了的头（元数据 outputs 列出），没有的头结果里是 null（向量）
/// 或 NaN（Value）。Logits 是动作的分数，min(ActionCount, MaxActions) 个，与观察的动作一一对应（观察已按 512
/// 截断，所以就是 ActionCount 个）；Value 是编码时行动方的胜率 0..1；WinNow/LoseSoon 是两个随状态走的辅助头，
/// 头缺席时跟着 Value 走（V 模型的截断值就是价值头，见 <see cref="OnnxEvaluator"/>）；Keep 是换牌时手牌每一行的
/// 「留」（10 个）；Belief 是对方候选卡组上的分布（8 个，不是候选的行是 0）；Route 是路线头的 RouteClasses 个数
/// （宽度从元数据 route_classes 读，今天 4）；Unseen 是输入里训练时没见过的卡有几张——根评估记决定级读数，
/// 叶评估不为 0 时搜索拒答这片叶子（不回传、不建子，边标拒答剪出后续选择，见 Search.FinishSlot）。
/// </summary>
public sealed class EvaluatorResult
{
    public float[] Logits;        // min(ActionCount, MaxActions) 个，与观察的动作一一对应；模型没有策略头（V 模型）时是 null
    public float Value;           // 编码时行动方的胜率 0..1；模型没有价值头时是 NaN
    public float WinNow, LoseSoon;   // 两个随状态走的辅助头；头缺席时跟着 Value 走（V 模型路径，评估器里赋）
    public float[] Keep;          // 10（Observation.MaxHand）；没有换牌头时是 null
    public float[] Belief;        // 8（Observation.MaxCandidates）；没有信念头时是 null（抽世界的采样器自己退占比）
    /// <summary>当前回合胜、下一全局回合内负、两回合内胜、六回合内胜的概率。</summary>
    public float[] Horizon;
    public float[] Route;         // RouteClasses 个（元数据 route_classes）；没有路线头时是 null
    public long Unseen;

    /// <summary>这次推理里模型真的有哪些头（null/NaN 的语义见各字段；win_now/lose_soon 缺席时跟 value 走，不设旗）。</summary>
    public bool HasLogits => Logits != null;
    public bool HasValue => !float.IsNaN(Value);
    public bool HasKeep => Keep != null;
    public bool HasBelief => Belief != null;
    public bool HasRoute => Route != null;
}

/// <summary>
/// ONNX 的 <see cref="IEvaluator"/>：一个模型文件一个会话，整个进程共用（矩阵模式一局一局地建策略，不能每局都把模型
/// 读一遍）。装载时把模型自带的词表和引擎这一边的一张一张对：元数据的 card_vocab 对引擎的整张卡表、arch_vocab 对原型表
/// 的名字、deck_profile_len 对画像长度，对不上抛 <see cref="InvalidOperationException"/> 并说出第一处不同的位置和两边
/// 各是什么。元数据的键不存在按空词表处理——旧模型文件会在这里报错，这是有意的（格式 3 起模型必须自带词表）。
/// 核对没过的会话不进缓存，也不留给进程。
/// <para>输入 13 个（格式 3 的定长打包，torch 导出和 fixture 用的就是这些名字；头集不改输入——没有策略头的模型
/// 在网络里用一个恒为 0 的数让输出形式上依赖动作张量，输入表照旧）：状态张量 card、card2、deck、kind 是
/// int64 [批, <see cref="Rows"/>]，num 是 float [批, <see cref="Rows"/>, 16]，valid 是 float [批, <see cref="Rows"/>]；
/// 动作单独成张量 a_card、a_card2 是 int64 [批, <see cref="ActionRows"/>]，a_num 是 [批, <see cref="ActionRows"/>, 16]，
/// a_valid 和 is_action 是 [批, <see cref="ActionRows"/>]，两者同步（真动作行是 1，补空的行是 0；观察已按
/// <see cref="ActionRows"/> 截断）；卡组画像 deck_num 是 [批, 9, <see cref="Observation.ProfileLen"/>]、deck_valid 是
/// [批, 9]：第 0 份是我方牌表的画像，第 1 到 8 份按候选行的原型序号取（没有原型的那份全 0、deck_valid 为 0）。
/// 状态行不够补空行（valid 为 0，kind 为 0）；候选行没有原型时（对方职业在统计文件里没有）valid 也是 0，网络不读那一行。
/// 缓冲按批数 n 一次分配（行优先：[n·171]、[n·171·16]、[n·512]、[n·512·16]……），不每观察一个数组再拼；一批一次
/// <see cref="InferenceSession.Run"/>。</para>
/// <para>输出按模型元数据的 outputs 键（换行连接的输出名，次序照训练器 tools/league/train/model.py 的 OUTPUTS；
/// 旧文件没有这个键时按八个输出全有装载——tiny-policy.onnx 那一代的文件照旧读）：只取模型真正导出的头，
/// 按名字取、次序无关。logits float [批, 512]（与动作张量对齐；is_action 为 0 的位置是 −1e9；C# 只读前
/// min(ActionCount, 512) 个）、value/win_now/lose_soon float [批]、keep float [批, 10]、belief float [批, 8]、
/// route float [批, RouteClasses]（宽度从元数据 route_classes 读，旧文件按 8）、unseen int64 [批]（永远导出）。
/// 头集里没有的头不取：结果里向量是 null、标量是 NaN；win_now/lose_soon 缺席时跟着 value 走——V 模型（只有价值头）
/// 的搜索截断读的就是价值头，这两个辅助头跟着它，读它们的旧代码不用改。</para>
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
        OutputKeep = "keep", OutputBelief = "belief", OutputRoute = "route", OutputHorizon = "horizon", OutputUnseen = "unseen";
    /// <summary>ONNX 元数据里词表的键（训练器导出时写；值都是 \n 连接的串）。</summary>
    public const string MetaCardVocab = "card_vocab", MetaArchVocab = "arch_vocab";
    /// <summary>ONNX 元数据里卡组画像长度的键（值是十进制数，等于 <see cref="Observation.ProfileLen"/>）。</summary>
    public const string MetaDeckProfileLen = "deck_profile_len";
    /// <summary>ONNX 元数据里输出清单的键（\n 连接的输出名；旧文件没有时按 <see cref="AllOutputs"/> 全有装载）。</summary>
    public const string MetaOutputs = "outputs";
    /// <summary>ONNX 元数据里路线头宽度的键（值是十进制数；旧文件没有时按 8 = <see cref="Observation.MaxCandidates"/> 读）。</summary>
    public const string MetaRouteClasses = "route_classes";
    /// <summary>ONNX 元数据里头集名字的键（value、v1、v2 或头名加号相连；只是信息，装载不分支于它）。</summary>
    public const string MetaHeadSet = "head_set";
    /// <summary>全部输出名，次序照训练器 model.py 的 OUTPUTS（旧文件没有 outputs 元数据时按这个装载）。</summary>
    public static readonly string[] AllOutputs =
        { OutputLogits, OutputValue, OutputWinNow, OutputLoseSoon, OutputKeep, OutputBelief, OutputRoute, OutputUnseen };

    private static readonly Dictionary<string, InferenceSession> Sessions = new(StringComparer.Ordinal);
    private readonly InferenceSession _session;

    /// <summary>这个模型导出的输出名（元数据 outputs；按名字取输出就取这些）。</summary>
    public IReadOnlyList<string> Outputs { get; }
    /// <summary>路线头的宽度（元数据 route_classes；结果 Route 的长度就是它）。</summary>
    public int RouteClasses { get; }
    /// <summary>头集的名字（元数据 head_set；旧文件没有时是 null）。</summary>
    public string HeadSet { get; }

    public OnnxEvaluator(string model)
    {
        _session = Session(model);   // 装载时已核对词表、画像长度、outputs 名单和 route_classes（不过核对的会话不进缓存）
        Dictionary<string, string> metadata = _session.ModelMetadata?.CustomMetadataMap ?? new Dictionary<string, string>();
        Outputs = ReadOutputs(metadata);
        RouteClasses = ReadRouteClasses(metadata);
        HeadSet = metadata.TryGetValue(MetaHeadSet, out string headSet) && headSet.Length > 0 ? headSet : null;
    }

    private long _requestedRows, _inferredRows;

    /// <summary>该评估器收到的观察数，包含换牌和根评估。</summary>
    public long RequestedRows => Interlocked.Read(ref _requestedRows);

    /// <summary>同批去重后实际送给网络的行数。</summary>
    public long InferredRows => Interlocked.Read(ref _inferredRows);

    // 比较范围只在同一次 Evaluate 内，模型、词表与候选画像表固定。
    // Kind 和掩码由段长、Deck 和动作数推导。哈希只是分桶，碰撞时仍逐字段比较。
    private sealed class InputComparer : IEqualityComparer<Observation>
    {
        internal static readonly InputComparer Instance = new();

        public int GetHashCode(Observation o)
        {
            var hash = new HashCode();
            hash.AddBytes(System.Runtime.InteropServices.MemoryMarshal.AsBytes(o.Num.AsSpan()));
            hash.AddBytes(System.Runtime.InteropServices.MemoryMarshal.AsBytes(o.ActionNum.AsSpan()));
            return hash.ToHashCode();
        }

        public bool Equals(Observation x, Observation y) =>
            (x.Hand, x.Mine, x.Theirs, x.Counts) == (y.Hand, y.Mine, y.Theirs, y.Counts)
            && x.Card.AsSpan().SequenceEqual(y.Card) && x.Card2.AsSpan().SequenceEqual(y.Card2)
            && x.Deck.AsSpan().SequenceEqual(y.Deck) && x.Num.AsSpan().SequenceEqual(y.Num)
            && x.MineProfile.AsSpan().SequenceEqual(y.MineProfile)
            && x.ActionCard.AsSpan().SequenceEqual(y.ActionCard)
            && x.ActionCard2.AsSpan().SequenceEqual(y.ActionCard2)
            && x.ActionNum.AsSpan().SequenceEqual(y.ActionNum);
    }

    /// <summary>元数据的 outputs：换行连接的输出名。键不在（旧文件）按 <see cref="AllOutputs"/> 全有装载；
    /// 名单里有评估器不认识的名字时抛（这样的文件读不了，早报比取的时候报清楚）。</summary>
    private static string[] ReadOutputs(Dictionary<string, string> metadata)
    {
        if (!metadata.TryGetValue(MetaOutputs, out string text) || text.Length == 0)
            return (string[])AllOutputs.Clone();
        var names = new List<string>();
        foreach (string part in text.Split('\n'))
        {
            string name = part.Trim();
            if (name.Length == 0) continue;
            if (name != OutputHorizon && Array.IndexOf(AllOutputs, name) < 0)
                throw new InvalidOperationException(
                    $"the model's {MetaOutputs} metadata names \"{name}\"; the evaluator reads {string.Join(", ", AllOutputs)}");
            if (!names.Contains(name)) names.Add(name);
        }
        return names.ToArray();
    }

    /// <summary>元数据的 route_classes：路线头的宽度。键不在（旧文件）按 8 读——route 一直是候选行数的宽，
    /// 第 7 步起训练器才把它收成 route_classes 元数据。</summary>
    private static int ReadRouteClasses(Dictionary<string, string> metadata)
    {
        if (!metadata.TryGetValue(MetaRouteClasses, out string text) || text.Length == 0)
            return Observation.MaxCandidates;
        if (!int.TryParse(text, out int classes) || classes <= 0)
            throw new InvalidOperationException($"{MetaRouteClasses} is \"{text}\", not a positive number of route classes");
        return classes;
    }

    /// <summary>SOLOSTONE_ORT_FP16=1 时把旁挂 fp16 模型换上来（路径尾 .onnx 换成 .fp16.onnx，ort_pack.py 转出、
    /// 由调用方命名）；文件不存在就回退 fp32 并打一行。旗标未设时路径原样返回，装载行为逐位照旧——这里只换文件名，
    /// 会话选项、提供者选择和推理逻辑都不动。</summary>
    private static readonly HashSet<string> Fp16Reported = new();   // 同一模型的回退/启用说明只打一次（Session 会被反复调）

    private static string ResolveFp16(string path)
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("SOLOSTONE_ORT_FP16"), "1", StringComparison.OrdinalIgnoreCase)) return path;
        if (!path.EndsWith(".onnx", StringComparison.Ordinal)) return path;
        string sidecar = path[..^5] + ".fp16.onnx";
        if (!File.Exists(sidecar))
        {
            if (Fp16Reported.Add(path))
                Console.WriteLine($"ort: SOLOSTONE_ORT_FP16=1 but no sidecar {Path.GetFileName(sidecar)}; using fp32 {Path.GetFileName(path)}");
            return path;
        }
        if (Fp16Reported.Add(sidecar))
            Console.WriteLine($"ort: fp16 sidecar {Path.GetFileName(sidecar)} in use (SOLOSTONE_ORT_FP16=1)");
        return sidecar;
    }

    /// <summary>一个模型文件一个会话，整个进程共用：装载时核对词表和画像长度（见类的说明），对不上的会话 Dispose
    /// 不进缓存。会话本身按路径缓存（SOLOSTONE_ORT_FP16=1 时键是 ResolveFp16 解析出的旁挂路径），锁内建。</summary>
    public static InferenceSession Session(string path)
    {
        lock (Sessions)
        {
            path = ResolveFp16(path);   // 在缓存查找之前解析：命中旁挂会话与回退说明都只走一遍
            if (Sessions.TryGetValue(path, out InferenceSession session)) return session;
            var options = new SessionOptions { GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL, IntraOpNumThreads = 1, InterOpNumThreads = 1 };
            // SOLOSTONE_ORT_DEVICE=cuda：先挂 CUDA 提供者再落回 CPU（负责人的 GPU 路线；批 32 起划算）。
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
            Console.WriteLine(MemoryReport.Read("before the evaluator session"));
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
                // outputs 名单里有不认识的名字、route_classes 不是正数、名单里有文件没有的输出：都在这里抛，
                // 会话 Dispose 不进缓存（构造器那边再取的只是核对过的值）。
                string[] outputs = ReadOutputs(metadata);
                if (outputs.Contains(OutputHorizon) && session.OutputMetadata.TryGetValue(OutputHorizon, out var horizon)
                    && (horizon.Dimensions.Length != 2 || horizon.Dimensions[1] != 4 || horizon.ElementType != typeof(float)))
                    throw new InvalidOperationException("horizon must be a batch of four float probabilities");
                int routeClasses = ReadRouteClasses(metadata);
                foreach (string name in outputs)
                    if (!session.OutputMetadata.ContainsKey(name))
                        throw new InvalidOperationException($"the model's {MetaOutputs} metadata names \"{name}\", the file has no such output");
            }
            catch (Exception)
            {
                session.Dispose();
                throw;
            }
            Sessions.Add(path, session);
            Console.WriteLine(MemoryReport.Read("after the evaluator session"));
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
    /// <see cref="Archetypes.Table"/> 里那一份的画像（错位见 <see cref="PackDecks"/> 的注释）。空批直接返回，不进推理。
    /// 输出只取 <see cref="Outputs"/> 里的（头集缺的头不取，结果里是 null/NaN；win_now/lose_soon 缺席时跟着 value 走，
    /// 这是 V 模型的路径——搜索的截断值是价值头）。</summary>
    public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch)
    {
        if (batch.Count == 0) return Array.Empty<EvaluatorResult>();
        int[] source = null;
        IReadOnlyList<Observation> uniqueInputs = batch;
        if (batch.Count > 1)
        {
            source = new int[batch.Count];
            var unique = new List<Observation>(batch.Count);
            var indices = new Dictionary<Observation, int>(batch.Count, InputComparer.Instance);
            for (int i = 0; i < batch.Count; i++)
            {
                Observation observation = batch[i];
                if (!indices.TryGetValue(observation, out int row))
                {
                    row = unique.Count;
                    indices.Add(observation, row);
                    unique.Add(observation);
                }
                source[i] = row;
            }
            uniqueInputs = unique;
        }
        int n = uniqueInputs.Count;
        Interlocked.Add(ref _requestedRows, batch.Count);
        Interlocked.Add(ref _inferredRows, n);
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
            Observation observation = uniqueInputs[b];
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
        bool Has(string name) => Outputs.Contains(name);
        T[] Fetch<T>(string name) where T : struct
        {
            foreach (DisposableNamedOnnxValue output in outputs)
                if (output.Name == name)
                    return output.AsTensor<T>().ToArray();
            throw new InvalidOperationException("the model has no output named " + name);
        }
        float[] flatLogits = Has(OutputLogits) ? Fetch<float>(OutputLogits) : null;
        float[] flatValue = Has(OutputValue) ? Fetch<float>(OutputValue) : null;
        float[] flatWinNow = Has(OutputWinNow) ? Fetch<float>(OutputWinNow) : null;
        float[] flatLoseSoon = Has(OutputLoseSoon) ? Fetch<float>(OutputLoseSoon) : null;
        float[] flatKeep = Has(OutputKeep) ? Fetch<float>(OutputKeep) : null;
        float[] flatBelief = Has(OutputBelief) ? Fetch<float>(OutputBelief) : null;
        float[] horizon = Has(OutputHorizon) ? Fetch<float>(OutputHorizon) : null;
        float[] flatRoute = Has(OutputRoute) ? Fetch<float>(OutputRoute) : null;
        long[] flatUnseen = Has(OutputUnseen) ? Fetch<long>(OutputUnseen) : null;
        // 每个搜索槽仍获得独立的输出数组，回传路径和访问次数不共享。
        var results = new EvaluatorResult[batch.Count];
        for (int slot = 0; slot < results.Length; slot++)
        {
            int b = source == null ? slot : source[slot];
            Observation observation = batch[slot];
            float[] logits = null;
            if (flatLogits != null)
            {
                int scored = Math.Min(observation.ActionCount, ActionRows);
                logits = new float[scored];
                Array.Copy(flatLogits, b * ActionRows, logits, 0, scored);
            }
            // V 模型路径：win_now/lose_soon 两个截断辅助头缺席时跟着价值头走——搜索的截断值是价值头（Search 的
            // FinishSlot 读 Value），这两个跟着它，读它们的旧代码不用改；价值头也没有时是 NaN。
            float value = flatValue != null ? flatValue[b] : float.NaN;
            results[slot] = new EvaluatorResult
            {
                Logits = logits,
                Value = value,
                WinNow = flatWinNow != null ? flatWinNow[b] : value,
                LoseSoon = flatLoseSoon != null ? flatLoseSoon[b] : value,
                Keep = flatKeep == null ? null : Slice(flatKeep, b * Observation.MaxHand, Observation.MaxHand),
                Belief = flatBelief == null ? null : Slice(flatBelief, b * Observation.MaxCandidates, Observation.MaxCandidates),
                Horizon = horizon == null ? null : Slice(horizon, b * 4, 4),
                Route = flatRoute == null ? null : Slice(flatRoute, b * RouteClasses, RouteClasses),
                Unseen = flatUnseen != null ? flatUnseen[b] : 0,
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
