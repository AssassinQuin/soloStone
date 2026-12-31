using System.Text;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>会报自己估的胜率的策略（网络策略）。每做一个决定报一次，样本里记下它。</summary>
public interface IValuePolicy : IPolicy
{
    float LastValue { get; }
}

/// <summary>逐局质量标志，写在完成位上方，两个座位共用。</summary>
[Flags]
public enum SampleQuality
{
    Unknown = 0,
    Known = 2,
    Crashed = 4,
    BlankPlayed = 8,
    ReplayUnaligned = 16,
    SearchFallback = 32,
    SearchAudited = 64,
    SearchRefused = 128,
    SearchFault = 256,
    SearchOverflow = 512,
    /// <summary>这局至少一个搜索决定的根观察里有词表外的卡（①类：引擎卡表里有、词表里没有的行；严格准入隔离）。</summary>
    SearchVocabMissing = 1024,
    /// <summary>这局至少一个搜索决定出了死路或截断出口（③类填充：引擎替网络填的票已不回传，但这局形状可疑）。</summary>
    SearchPadding = 2048,
    /// <summary>这局至少一个搜索决定里网络给的值不在 [0,1]（④类非法推理，已作废）。</summary>
    SearchIllegal = 4096,
}

/// <summary>决定头的质量旗标（格式 5 的 q_flags）：这一决定是哪几类不计有效票的出口碰过。位序是文件格式的一部分，
/// Python 读侧（train/samples.py 的 q_flags）按同一个位序解。</summary>
[Flags]
public enum DecisionQualityFlags
{
    None = 0,
    /// <summary>根观察里有词表外的行（q_unindexed &gt; 0）。</summary>
    VocabMissing = 1,
    /// <summary>根评估报了「没见过的卡」。</summary>
    UnseenRoot = 2,
    /// <summary>有模拟停在拒答叶（q_refused &gt; 0）。</summary>
    RefusedLeaf = 4,
    /// <summary>有死路出口。</summary>
    DeadEnd = 8,
    /// <summary>有截断出口。</summary>
    Truncated = 16,
    /// <summary>有值不在 [0,1] 的槽（已作废）。</summary>
    Illegal = 32,
    /// <summary>这个决定退回了（搜索一个模拟都没完成，或没有产出）。</summary>
    Fallback = 64,
    /// <summary>动作段被上限截断（预留：这种决定在写侧已被 Skipped，不落盘）。</summary>
    Overflow = 128,
    /// <summary>回合内护栏拿走过动作。</summary>
    Guarded = 256,
    /// <summary>换牌因为评估器拒答而全留。</summary>
    KeepAll = 512,
    /// <summary>先验走过均匀支（没有策略头、全掩或 NaN）。</summary>
    UniformPrior = 1024,
}

/// <summary>一个决定的质量块（格式 5 决定头的 8 个 int）：搜索的尝试数按出口分账，守恒
/// Attempts == Completed + Refused + Dead + Voided；Dead 是死路加截断，Truncated 是其中截断的；
/// Fault 是波内内部故障的槽数；RootUnindexed 是根观察里词表外的行数。换牌、老师座位和重演转换全 0
/// （换牌拒答的全留、词表外行照置旗标）。</summary>
public sealed record DecisionQuality(DecisionQualityFlags Flags, int Attempts, int Completed, int Refused, int Voided, int Fault,
    int Dead, int Truncated, int UniformPriors, bool RootUnseen, int RootUnindexed)
{
    public static readonly DecisionQuality None = new(DecisionQualityFlags.None, 0, 0, 0, 0, 0, 0, 0, 0, false, 0);
}

/// <summary>
/// 样本文件，格式 solostone-samples/5，小端。一个文件是一串对局，一局是一串决定，文件以文件尾收束（第 6 步起）。
/// <para>开头：8 个字节 "LSAMPLE5"，每行的数的个数（int），卡表词表（int 张数，每张一个 .NET 的长度前缀串，就是
/// <see cref="CardIndex"/> 的次序），原型词表（int 个数；每个是名字串、职业串、在该职业里的占比万分比 int、
/// 这副牌表的画像 <see cref="Observation.ProfileLen"/> 个 short，次序同统计文件的 archetypes，
/// <see cref="Archetypes"/> 没装载时是 0 个），这一个文件的说明（串）。</para>
/// <para>一局：序号、状态（最低位是完成位，高位是 <see cref="SampleQuality"/>，旧文件仅有完成位）、赢家（1、2，没有是 0）、
/// 回合数、记下的决定数、我的原型序号、对方的原型序号
/// （原型词表里的序号，对不上时是 -1）、我的牌表画像（<see cref="Observation.ProfileLen"/> 个 short，
/// 这局第一个记下的决定的 <see cref="Observation.MineProfile"/>；一个决定都没记下时是全 0）、
/// 8 个每局统计——以上和格式 3 一样；然后是第 6 步新加的：种子（int）、先手（int，1 或 2）、
/// 我的牌表号（串：统计文件的 deck_id，不知道是空串）、对方的牌表号（串）、终局痕迹（int 对，每对是卡牌序号、张数，
/// 按卡牌序号升序；这个座位打出的牌各是几张，没有是 0 对）、决定数（int），然后是各个决定。</para>
/// <para>一个决定：84 字节的头 = 格式 3 的 48 字节（在一局里是第几个决定、谁的（1、2）、第几回合、种类（0 换牌，1 普通）、
/// 答案、阶段、策略当时报的胜率（单精度，没有是 NaN），手牌、我的随从、对方的随从、计数各几行，动作张量几行）
/// 加一个 int rollouts（这个决定往后模拟了几局，没标是 0），再加格式 5 的质量块 8 个 int（<see cref="DecisionQuality"/>：
/// q_flags、q_attempts、q_completed、q_refused、q_voided、q_fault、q_dead、q_unindexed；换牌、老师座位、重演转换全 0）；
/// 然后是状态行块（行数 int，然后每行 44 个字节：
/// 卡牌序号、第二张卡、原型序号各 int，数 16 个 short——先写全部行的卡牌序号、再全部第二张卡、再全部原型序号、
/// 再全部数，和格式 2 的行一个排法；状态行里没有动作行）；然后是动作块（动作数 int，行同样是 44 个字节、
/// 排法同格式 2 的动作行，和合法清单同序）。</para>
/// <para>答案：普通决定是合法清单里的下标，没有答案是 -1；换牌是手牌各行的「留」压成的位；第三种是各动作的访问次数
/// ——答案写 -2，决定的尾巴上跟着 int 的个数和那几个 int（和合法清单同序），搜索自博弈各轮用它（设计第 3 节）。
/// 写侧开了逐动作均值（SOLOSTONE_RECORD_Q=1，文件头说明带 record-q=1）时，访问数后面跟哨兵 int -1 和每个动作一个
/// 单精度搜索均值（MctsPolicy.LastMeanValues，和合法清单同序，没访问过的动作是 NaN），尾巴的个数把整段数完
/// = 2×动作数 + 1；没开时个数正好是动作数，字节与旧文件逐位相同。访问数非负，-1 不可能是访问数，读侧按个数与
/// 哨兵认段；不知道这段的旧读侧按个数把整段读走，不炸。
/// 阶段是标答案的那一方给的（线策略用到哪条规则），没有是 0；下限各来源一致——1 换牌、2 普通，3 起是各线
/// 自己的阶段号（文件头 tag 认来源）。rollouts &gt; 0 的决定在尾巴上再有四个 int：
/// 往后模拟里终结的局数、威胁的局数、崩了的局数、没打完的局数（「都不是」= rollouts 减这四个；
/// 崩了的加没打完的超过一半，标签作废）。没标的决定两个尾巴都没有。</para>
/// <para>文件尾（最后一局之后）：int -1，然后 7 个 int——没打完的局数（这一份文件里 finished == 0 的局）、
/// 采集时抛了的局数（调用方给）、局数、决定数、往后模拟的局数、其中崩了的、其中没打完的——再加两个 long：
/// 打这些局的墙钟毫秒、往后模拟的墙钟毫秒。文件在文件尾的最后一个字节结束；没有文件尾的文件是被截断的，读侧报错。
/// 模拟器只写，Python 只读；两边的数对不对得上，由 league-neural-parity 那一组 proof 对拍。</para>
/// </summary>
public sealed class SampleWriter : IDisposable
{
    public const string Magic = "LSAMPLE5";
    public const int Stats = 8;
    /// <summary>决定头的字节数：格式 4 的 52 字节加质量块 8 个 int（Python 读侧的 HEAD_BYTES 同值，parity proof 对拍）。</summary>
    public const int HeadBytes = 84;

    private readonly BinaryWriter _out;
    private readonly MemoryStream _buffer = new();
    private readonly BinaryWriter _pending;
    private readonly short[] _mineProfile = new short[Observation.ProfileLen];   // 这局的我的画像：第一个记下的决定存住，End 写出
    private readonly List<SampleSpan> _spans = new();
    private int _decisions;
    private int _index;
    private bool _finished;   // 文件尾写过了：再写抛 InvalidOperationException，Dispose 不再补一份全 0 的
    private long _labelMs;    // 往后模拟花的墙钟毫秒（rollout.Ms 累上来），文件尾写出

    /// <summary>落过盘的每局块的字节跨度（并行采集的合并照它把各分片的局块抄成串行布局）；只在采集端有读数。</summary>
    public IReadOnlyList<SampleSpan> Spans => _spans;

    public SampleWriter(Stream stream, string tag = null)
    {
        _out = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        _pending = new BinaryWriter(_buffer, Encoding.UTF8, leaveOpen: true);
        _out.Write(Encoding.ASCII.GetBytes(Magic));
        _out.Write(Observation.Width);
        _out.Write(CardIndex.Count);
        foreach (string id in CardIndex.Ids) _out.Write(id);
        _out.Write(Archetypes.Table.Count);
        foreach (Archetypes.Entry archetype in Archetypes.Table)
        {
            if (archetype.Profile == null || archetype.Profile.Length != Observation.ProfileLen)
                throw new InvalidOperationException("archetype " + archetype.Name + " carries no deck profile of "
                    + Observation.ProfileLen + " shorts, so no format-3 sample file can be written");
            _out.Write(archetype.Name);
            _out.Write(archetype.Class);
            _out.Write(archetype.Share);
            foreach (short number in archetype.Profile) _out.Write(number);
        }
        // tag 照传写：训练轮的 tag 由 SeatPolicies 拼（Gumbel 根目标开着时它追加「gumbel=1」做训练侧分桶标记，格式 5 起
        // 还带模拟器版本、模型摘要和搜索配置），这里不感知搜索配置——答案语义不变，量化改进策略计数和原始访问数
        // 走同一个 -2 + int 数组的形状。
        _out.Write(tag ?? "");
    }

    public int Games { get; private set; }
    public int Decisions { get; private set; }
    /// <summary>已经写出的前推标签数及其中作废的标签数。</summary>
    public int Labelled { get; private set; }
    public int LabelsVoid { get; private set; }
    /// <summary>到今为止写出去的对局里没打完的（finished == 0）几局；文件尾写出。</summary>
    public int UnfinishedGames { get; private set; }
    /// <summary>到今为止往后模拟的局数，其中崩了的、没打完的各几局；文件尾写出。</summary>
    public long Rollouts { get; private set; }
    public long RolloutCrashed { get; private set; }
    public long RolloutUnfinished { get; private set; }

    /// <summary>记一个决定。答案和阶段见类上的说明。rollout 是这个决定往后模拟的分格（没标传 null）；
    /// quality 是质量块（搜索座位给；老师座位和换牌不给，写全 0）。</summary>
    public void Decision(int step, int seat, int turn, Observation observation, int label, int phase, float value,
        RolloutLabel rollout = null, DecisionQuality quality = null)
    {
        Write(step, seat, turn, observation, label, null, phase, value, rollout, null, quality);
    }

    /// <summary>搜索自博弈各轮的决定：答案是各动作的访问次数（和合法清单同序），样本里写成 -2 加决定尾巴上的一串数。
    /// means 是逐动作搜索均值（同序、没访问过的动作是 NaN；写侧的门开了才给，null 照旧不写均值段）；
    /// quality 是质量块（MctsPolicy.LastQuality，SeatPolicies 接线）。</summary>
    public void Decision(int step, int seat, int turn, Observation observation, int[] visits, int phase, float value,
        RolloutLabel rollout = null, float[] means = null, DecisionQuality quality = null)
    {
        if (visits == null) throw new ArgumentNullException(nameof(visits), "the visit counts of an answered decision are never null");
        Write(step, seat, turn, observation, -2, visits, phase, value, rollout, means, quality);
    }

    private void Write(int step, int seat, int turn, Observation observation, int label, int[] visits, int phase, float value,
        RolloutLabel rollout, float[] means, DecisionQuality quality)
    {
        if (rollout != null && rollout.K == 0)
            throw new ArgumentException("an unlabelled decision passes null, not an empty rollout", nameof(rollout));
        int rows = observation.Rows;
        if (observation.ActionCard == null || observation.ActionCard2 == null || observation.ActionNum == null
            || observation.ActionCard.Length != observation.ActionCount || observation.ActionCard2.Length != observation.ActionCount
            || observation.ActionNum.Length != observation.ActionCount * Observation.Width
            || observation.MineProfile == null || observation.MineProfile.Length != Observation.ProfileLen)
            throw new InvalidOperationException("the observation's action tensor or deck profile does not add up ("
                + observation.ActionCount + " actions, " + (observation.ActionNum?.Length ?? -1) + " action numbers)");
        // 答案按合同铺在合法清单上：个数不齐的访问数/均值段写不出去——读侧靠个数与哨兵认段，
        // 一段错位的尾巴会把纯访问段误读成均值段（用 1 个动作写 3 个访问数就撞 3 = 2×1 + 1）。
        if (visits != null && visits.Length != observation.ActionCount)
            throw new InvalidOperationException("the visit counts lay out " + visits.Length + " numbers on "
                + observation.ActionCount + " legal action(s)");
        if (means != null && means.Length != observation.ActionCount)
            throw new InvalidOperationException("the mean values lay out " + means.Length + " numbers on "
                + observation.ActionCount + " legal action(s)");
        if (quality != null)
        {
            // 守恒在写侧就核：分账不齐的质量块是接线错了，不是数据（和访问数铺不满合法清单同一类错）。
            if (quality.Attempts != quality.Completed + quality.Refused + quality.Dead + quality.Voided)
                throw new InvalidOperationException($"the decision's quality block does not add up ({quality.Attempts} attempts, "
                    + $"{quality.Completed} completed, {quality.Refused} refused, {quality.Dead} dead, {quality.Voided} voided)");
            if (quality.Truncated > quality.Dead)
                throw new InvalidOperationException("the quality block reports more truncated slots than dead ends and truncations");
        }
        if (_decisions == 0) Array.Copy(observation.MineProfile, _mineProfile, Observation.ProfileLen);
        _pending.Write(step);
        _pending.Write(seat);
        _pending.Write(turn);
        _pending.Write(observation.Mulligan ? 0 : 1);
        _pending.Write(label);
        _pending.Write(phase);
        _pending.Write(value);
        _pending.Write(observation.Hand);
        _pending.Write(observation.Mine);
        _pending.Write(observation.Theirs);
        _pending.Write(observation.Counts);
        _pending.Write(observation.ActionCount);   // 头的 actions 字段：动作张量的行数
        _pending.Write(rollout?.K ?? 0);           // 头的 rollouts 字段（第 6 步）：这个决定往后模拟了几局，没标是 0
        // 质量块（格式 5）：8 个 int，每个决定固定有。没有的（老师座位、重演转换、换牌以外的非搜索路径）写全 0。
        _pending.Write((int)(quality?.Flags ?? DecisionQualityFlags.None));
        _pending.Write(quality?.Attempts ?? 0);
        _pending.Write(quality?.Completed ?? 0);
        _pending.Write(quality?.Refused ?? 0);
        _pending.Write(quality?.Voided ?? 0);
        _pending.Write(quality?.Fault ?? 0);
        _pending.Write(quality?.Dead ?? 0);
        _pending.Write(quality?.RootUnindexed ?? 0);
        // 状态行块：行数 int + 每行 44 个字节（卡、第二张卡、原型序号、16 个数；排法同格式 2 的行）。没有动作行。
        _pending.Write(rows);
        foreach (int card in observation.Card) _pending.Write(card);
        foreach (int card in observation.Card2) _pending.Write(card);
        foreach (int deck in observation.Deck) _pending.Write(deck);
        foreach (short number in observation.Num) _pending.Write(number);
        // 动作块：动作数 int + 每行 40 个字节（卡、第二张卡、16 个数；动作行没有原型列）。
        _pending.Write(observation.ActionCount);
        foreach (int card in observation.ActionCard) _pending.Write(card);
        foreach (int card in observation.ActionCard2) _pending.Write(card);
        foreach (short number in observation.ActionNum) _pending.Write(number);
        if (visits != null)
        {
            // 访问段开头的个数把整段数完：写侧给了逐动作均值（SOLOSTONE_RECORD_Q 的门开）时把哨兵和均值也数进去
            // （= 2×动作数 + 1），不知道均值段的旧读侧按个数把整段读走，不炸；没给时个数正好是动作数，字节照旧。
            _pending.Write(visits.Length + (means == null ? 0 : 1 + means.Length));
            foreach (int visit in visits) _pending.Write(visit);
            if (means != null)
            {
                _pending.Write(-1);   // 哨兵：访问数非负，-1 不可能是访问数，读侧拿它核对段从这里开始
                foreach (float mean in means) _pending.Write(mean);
            }
        }
        // 决定的尾巴（第 6 步）：标了往后模拟的再写四个分格，「都不是」= rollouts 减这四个。
        if (rollout != null && rollout.K > 0)
        {
            _pending.Write(rollout.Finish);
            _pending.Write(rollout.Threat);
            _pending.Write(rollout.Crash);
            _pending.Write(rollout.Unfinished);
            Labelled++;
            if (!rollout.Valid) LabelsVoid++;
            Rollouts += rollout.K;
            RolloutCrashed += rollout.Crash;
            RolloutUnfinished += rollout.Unfinished;
            _labelMs += rollout.Ms;
        }
        _decisions++;
    }

    /// <summary>一局打完了：把它写出去。两个原型序号是这个座位看的（我的、对方的）；种子、先手、两边的牌表号和
    /// 终局痕迹是第 6 步新加的（牌表号不知道是空串，痕迹没有是 0 对）。</summary>
    public void End(bool finished, int winner, int turns, int steps, int[] stats, int mineArch = -1, int theirArch = -1,
        int seed = 0, int first = 0, string mineDeck = "", string theirDeck = "", (int Card, int Copies)[] trace = null,
        SampleQuality quality = SampleQuality.Unknown)
    {
        long blockStart = _out.BaseStream.Position;
        _out.Write(_index++);
        _out.Write((finished ? 1 : 0) | (int)quality);
        _out.Write(winner);
        _out.Write(turns);
        _out.Write(steps);
        _out.Write(mineArch);
        _out.Write(theirArch);
        for (int i = 0; i < Observation.ProfileLen; i++) _out.Write(_mineProfile[i]);   // 我的画像：紧跟两个原型序号
        for (int i = 0; i < Stats; i++) _out.Write(i < stats.Length ? stats[i] : 0);
        // 第 6 步新加的：种子、先手、两边的牌表号、终局痕迹（卡牌序号升序，各是几张）。
        _out.Write(seed);
        _out.Write(first);
        _out.Write(mineDeck ?? "");
        _out.Write(theirDeck ?? "");
        _out.Write(trace?.Length ?? 0);
        if (trace != null)
            foreach ((int card, int copies) in trace) { _out.Write(card); _out.Write(copies); }
        _out.Write(_decisions);
        _buffer.Position = 0;
        _buffer.CopyTo(_out.BaseStream);
        _buffer.SetLength(0);
        _out.Flush();
        _spans.Add(new SampleSpan(_index - 1, seed, blockStart, _out.BaseStream.Position));
        Games++;
        Decisions += _decisions;
        if (!finished) UnfinishedGames++;
        _decisions = 0;
        Array.Clear(_mineProfile);
    }

    /// <summary>写文件尾（采集端收尾）。崩了的局数和打局的墙钟毫秒由调用方给（summary null 当全 0）；
    /// 调两次抛 InvalidOperationException。Dispose 时没调过就补一份全 0 的（读得出，读数不可信）。</summary>
    public void Finish(SampleRunSummary summary)
    {
        if (_finished) throw new InvalidOperationException("the sample file's trailer is already written");
        summary ??= new SampleRunSummary();
        _out.Write(-1);
        _out.Write(UnfinishedGames);
        _out.Write(summary.GamesCrashed);
        _out.Write(Games);
        _out.Write(Decisions);
        // 三个往后模拟的数在文件里是 int（读侧和 Python 都按 4 字节读）：计数器是 long，写的时候收窄。
        // 一份文件的往后模拟局数到不了 21 亿，溢出是 CollectionStop 之类真正的错，让它抛。
        _out.Write(checked((int)Rollouts));
        _out.Write(checked((int)RolloutCrashed));
        _out.Write(checked((int)RolloutUnfinished));
        _out.Write(summary.GameMs);
        _out.Write(summary.LabelMs);
        _out.Flush();
        _finished = true;
    }

    /// <summary>并行合并的文件尾计数：把各分片合计的六个数装进这个只写过头的 writer（Games/Decisions/…本来由
    /// End 一局一局累上来，合并的文件一局都没经过它），<see cref="Finish"/> 照常写出文件尾。</summary>
    internal void Adopt(int games, int decisions, int unfinished, long rollouts, long rolloutCrashed, long rolloutUnfinished)
    {
        Games = games;
        Decisions = decisions;
        UnfinishedGames = unfinished;
        Rollouts = rollouts;
        RolloutCrashed = rolloutCrashed;
        RolloutUnfinished = rolloutUnfinished;
    }

    /// <summary>把并行采集的分片合并成串行布局的一份（Program 的 --parallel N 收尾）：头照 tag 现写（词表和原型表是
    /// 同一个进程的同一份，逐字节同各分片的头），局块照种子次序（种子 = 轮种子 + 局号 - 1，正是串行的局次序）从各分片
    /// 原样抄进来、块头的下标重编成 0..块数-1，文件尾用各分片合计的计数加 summary（崩了的局数和两个墙钟毫秒由调用方
    /// 给；墙钟毫秒是这次运行自己的，串行重跑它们也不一样）。种子出界或有重，抛——那是调度错了，不落一份重局的文件；
    /// 局数本身由 ParallelRun 的局队列保证（每局恰好打一次），座位按局挑着录的（--sample-seats deck）块数照实收。
    /// 分片的文件路径和录音策略（块跨度、局数、决定数在它的 writer 上）成对给出；合并不动分片文件，调用方删。
    /// 一个座位没录任何局照串行写一份只有头的空文件。只抄字节，决定头的长度（格式 5 的 84 字节）由分片自己带着。</summary>
    public static void Merge(string target, string tag, IReadOnlyList<(string Path, RecordingPolicy Recorder)> parts,
        int firstSeed, int expectedGames, SampleRunSummary summary)
    {
        var blocks = parts.SelectMany(part => part.Recorder.Writer.Spans.Select(span => (part.Path, span)))
            .OrderBy(entry => entry.span.Seed).ToList();
        int lastSeed = int.MinValue;
        foreach (var (_, span) in blocks)
        {
            if (span.Seed < firstSeed || span.Seed >= firstSeed + expectedGames || span.Seed == lastSeed)
                throw new InvalidOperationException($"a sample part names game seed {span.Seed} outside the run's seeds"
                    + $" {firstSeed}..{firstSeed + expectedGames - 1} or twice in a row; the parts do not add up to the run");
            lastSeed = span.Seed;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target))!);
        using var targetStream = new FileStream(target, FileMode.Create, FileAccess.Write);
        using (var writer = new SampleWriter(targetStream, tag))
        {
            var buffer = new byte[64 * 1024];
            Span<byte> head = stackalloc byte[4];
            for (int index = 0; index < blocks.Count; index++)
            {
                (string path, SampleSpan span) = blocks[index];
                using var source = new FileStream(path, FileMode.Open, FileAccess.Read);
                // 块头 4 字节是分片自己的局下标（End 的 _index++），重编成串行的局下标；其余字节原样抄。
                source.Seek(span.Start + 4, SeekOrigin.Begin);
                System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(head, index);
                targetStream.Write(head);
                long remaining = span.End - span.Start - 4;
                while (remaining > 0)
                {
                    int read = source.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                    if (read == 0)
                        throw new IOException($"the sample part {path} ends inside its game block (seed {span.Seed})");
                    targetStream.Write(buffer, 0, read);
                    remaining -= read;
                }
            }
            writer.Adopt(parts.Sum(part => part.Recorder.Writer.Games), parts.Sum(part => part.Recorder.Writer.Decisions),
                parts.Sum(part => part.Recorder.Writer.UnfinishedGames), parts.Sum(part => part.Recorder.Writer.Rollouts),
                parts.Sum(part => part.Recorder.Writer.RolloutCrashed), parts.Sum(part => part.Recorder.Writer.RolloutUnfinished));
            writer.Finish(summary);
        }
    }

    public void Dispose()
    {
        if (!_finished) Finish(null);
        _pending.Dispose();
        _buffer.Dispose();
        _out.Dispose();
    }
}

/// <summary>一份局块在样本文件里的字节跨度（<see cref="SampleWriter.End"/> 落块时记下）：文件里的下标（这一份文件里的
/// 第几局）、这局的种子（并行合并照它排出串行的局次序）、块的起止（含块头 4 字节的下标 int）。</summary>
public sealed record SampleSpan(int Index, int Seed, long Start, long End);

/// <summary>文件尾里由采集端给的几个数（第 6 步）：采集时抛了的局数，打这些局和往后模拟的墙钟毫秒。</summary>
public sealed class SampleRunSummary
{
    public int GamesCrashed;
    public long GameMs, LabelMs;
}

public sealed class SampleDecision
{
    public int Step, Seat, Turn, Kind, Label, Phase, Hand, Mine, Theirs, Counts;
    /// <summary>头里的 actions 字段：动作张量的行数（换牌是 0；动作过了上限被截断时是截断后的行数）。</summary>
    public int Actions;
    public float Value;
    /// <summary>质量块（格式 5）：旗标和搜索的出口分账，守恒 Attempts == Completed + Refused + Dead + Voided；
    /// 老师座位、重演转换和换牌的计数全 0。</summary>
    public DecisionQualityFlags Flags;
    public int Attempts, Completed, Refused, Voided, Fault, Dead, Unindexed;
    public int[] Card, Card2;
    /// <summary>每一行的原型序号（候选行和我的卡组行之外是 -1）。</summary>
    public int[] Deck;
    /// <summary>答案是访问次数（Label == -2）时的那一串数，和合法清单同序；其他答案是 null。写侧开了逐动作均值时
    /// 尾巴里跟着的哨兵和均值已裁掉，长度照旧 = 动作数。</summary>
    public int[] Visits;
    /// <summary>逐动作搜索均值（float[Actions]，和动作块同序；没访问过的动作是 NaN）：写侧开了 SOLOSTONE_RECORD_Q
    /// 的 -2 决定才有，其余 null。</summary>
    public float[] Means;
    /// <summary>状态行的数，行优先，每行 Width 个；动作行的数在 <see cref="ActionNum"/>。</summary>
    public short[] Num;
    /// <summary>动作块：和合法清单同序的动作行，行数是 <see cref="Actions"/>。</summary>
    public int[] ActionCard, ActionCard2;
    public short[] ActionNum;
    /// <summary>这个决定往后模拟了几局（第 6 步），没标是 0；标了的话四个分格跟着（「都不是」= rollouts 减这四个）。</summary>
    public int Rollouts, Finish, Threat, Crash, Unfinished;
    public bool Mulligan => Kind == 0;
    public bool Labelled => Rollouts > 0;
    /// <summary>崩了的加没打完的没超过一半，标签可信。</summary>
    public bool LabelValid => RolloutLabel.IsValid(Rollouts, Rollouts - Crash - Unfinished);
    public int Rows => Card.Length;
}

public sealed class SampleGame
{
    public int Index, Winner, Turns, Steps, Finished;
    public SampleQuality Quality;
    /// <summary>这个座位看的原型：我的、对方的（原型词表里的序号，对不上是 -1）。</summary>
    public int MineArch, TheirArch;
    /// <summary>我的牌表画像：这局第一个记下的决定的观察带的画像（一个决定都没有时是全 0）。</summary>
    public short[] MineProfile = new short[Observation.ProfileLen];
    public int[] Stats = new int[SampleWriter.Stats];
    /// <summary>这局的随机种子和先手（1、2），第 6 步新加的；种子是每副牌表的一次洗牌。</summary>
    public int Seed, First;
    /// <summary>两边的牌表号（统计文件的 deck_id），这个座位看的在前；不知道是空串。</summary>
    public string MineDeck, TheirDeck;
    /// <summary>这个座位打出的牌各是几张（卡牌序号升序）；痕迹没记（重演转换）是空数组。</summary>
    public (int Card, int Copies)[] Trace = Array.Empty<(int Card, int Copies)>();
    public List<SampleDecision> Decisions = new();
}

public sealed class SampleSet
{
    public int Width;
    public string[] Vocab;
    /// <summary>文件头的原型词表：名字、职业、在该职业里的占比（万分比），次序同统计文件。</summary>
    public string[] ArchetypeNames, ArchetypeClasses;
    public int[] ArchetypeShares;
    /// <summary>文件头的原型词表里每个原型的卡组画像（<see cref="Observation.ProfileLen"/> 个 short），次序同上。</summary>
    public short[][] ArchetypeProfiles;
    public string Tag;
    /// <summary>文件尾（第 6 步）：没打完的局数、采集时抛了的局数、往后模拟的局数、其中崩了的、其中没打完的；
    /// 局数和决定数不存（就是 <see cref="Games"/> 和各局决定的加起来）。GameMs 是打这些局的墙钟毫秒，
    /// LabelMs 是往后模拟的。</summary>
    public int GamesUnfinished, GamesCrashed, Rollouts, RolloutCrashed, RolloutUnfinished;
    public long GameMs, LabelMs;
    public List<SampleGame> Games = new();

    /// <summary>把一整个文件读进内存。proof 和对拍用；训练器有自己的读法，不一次读完。</summary>
    public static SampleSet Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        var set = new SampleSet();
        string magic = System.Text.Encoding.ASCII.GetString(reader.ReadBytes(SampleWriter.Magic.Length));
        if (magic == "LSAMPLE3")
            throw new InvalidDataException(magic + ": a solostone-samples/3 file; the roll-forward labels and the game facts were added in step 6, so format 3 is no longer read");
        if (magic == "LSAMPLE4")
            throw new InvalidDataException(magic + ": a solostone-samples/4 file; the per-decision quality block was added in format 5,"
                + " so format 4 is no longer read - resample with the current simulator");
        Check(magic == SampleWriter.Magic, "sample file magic (not solostone-samples/5)");
        set.Width = reader.ReadInt32();
        Check(set.Width == Observation.Width, "sample file width " + set.Width + " is not " + Observation.Width);
        set.Vocab = new string[reader.ReadInt32()];
        for (int i = 0; i < set.Vocab.Length; i++) set.Vocab[i] = reader.ReadString();
        int archetypes = reader.ReadInt32();
        set.ArchetypeNames = new string[archetypes];
        set.ArchetypeClasses = new string[archetypes];
        set.ArchetypeShares = new int[archetypes];
        set.ArchetypeProfiles = new short[archetypes][];
        for (int i = 0; i < archetypes; i++)
        {
            set.ArchetypeNames[i] = reader.ReadString();
            set.ArchetypeClasses[i] = reader.ReadString();
            set.ArchetypeShares[i] = reader.ReadInt32();
            set.ArchetypeProfiles[i] = new short[Observation.ProfileLen];
            for (int s = 0; s < Observation.ProfileLen; s++) set.ArchetypeProfiles[i][s] = reader.ReadInt16();
        }
        set.Tag = reader.ReadString();
        // 一局接一局，局号读在头里；紧跟每局的那个 int 是 -1（文件尾）或下一局的序号。
        int index = reader.ReadInt32();
        while (index != -1)
        {
            var game = new SampleGame { Index = index };
            int status = reader.ReadInt32();
            game.Finished = status & 1;
            game.Quality = (SampleQuality)(status & ~1);
            const SampleQuality knownBits = SampleQuality.Known | SampleQuality.Crashed
                | SampleQuality.BlankPlayed | SampleQuality.ReplayUnaligned | SampleQuality.SearchFallback
                | SampleQuality.SearchAudited | SampleQuality.SearchRefused | SampleQuality.SearchFault | SampleQuality.SearchOverflow
                | SampleQuality.SearchVocabMissing | SampleQuality.SearchPadding | SampleQuality.SearchIllegal;
            Check((game.Quality & ~knownBits) == 0
                && (game.Quality == SampleQuality.Unknown || (game.Quality & SampleQuality.Known) != 0),
                $"game {index}: invalid status {status}");
            game.Winner = reader.ReadInt32();
            game.Turns = reader.ReadInt32();
            game.Steps = reader.ReadInt32();
            game.MineArch = reader.ReadInt32();
            game.TheirArch = reader.ReadInt32();
            for (int s = 0; s < Observation.ProfileLen; s++) game.MineProfile[s] = reader.ReadInt16();
            for (int i = 0; i < game.Stats.Length; i++) game.Stats[i] = reader.ReadInt32();
            // 第 6 步新加的：种子、先手、两边的牌表号、终局痕迹（卡牌序号升序，各是几张）。
            game.Seed = reader.ReadInt32();
            game.First = reader.ReadInt32();
            // 0 也是合法值：不知道先手的记录和 proof 直接造的合成单局文件用它（1、2 是真的先手）。
            Check(game.First is 0 or 1 or 2, "game " + game.Index + ": the first player is 0 (unknown), 1 or 2, not " + game.First);
            game.MineDeck = reader.ReadString();
            game.TheirDeck = reader.ReadString();
            game.Trace = new (int Card, int Copies)[reader.ReadInt32()];
            for (int i = 0; i < game.Trace.Length; i++) game.Trace[i] = (reader.ReadInt32(), reader.ReadInt32());
            for (int i = 0; i < game.Trace.Length; i++)
            {
                if (game.Trace[i].Copies < 1)
                    throw new InvalidDataException("game " + game.Index + ": trace entry " + i + " has " + game.Trace[i].Copies + " copies");
                if (i > 0 && game.Trace[i].Card <= game.Trace[i - 1].Card)
                    throw new InvalidDataException("game " + game.Index + ": trace entry " + i + " (card " + game.Trace[i].Card
                        + ") does not ascend strictly past card " + game.Trace[i - 1].Card);
            }
            int decisions = reader.ReadInt32();
            for (int d = 0; d < decisions; d++)
            {
                var decision = new SampleDecision {
                    Step = reader.ReadInt32(), Seat = reader.ReadInt32(), Turn = reader.ReadInt32(), Kind = reader.ReadInt32(),
                    Label = reader.ReadInt32(), Phase = reader.ReadInt32(), Value = reader.ReadSingle(),
                    Hand = reader.ReadInt32(), Mine = reader.ReadInt32(), Theirs = reader.ReadInt32(), Counts = reader.ReadInt32(), Actions = reader.ReadInt32(),
                    Rollouts = reader.ReadInt32(),
                    // 质量块（格式 5）：8 个 int 紧跟 rollouts。
                    Flags = (DecisionQualityFlags)reader.ReadInt32(), Attempts = reader.ReadInt32(), Completed = reader.ReadInt32(),
                    Refused = reader.ReadInt32(), Voided = reader.ReadInt32(), Fault = reader.ReadInt32(), Dead = reader.ReadInt32(),
                    Unindexed = reader.ReadInt32(),
                };
                Check(decision.Attempts >= 0 && decision.Completed >= 0 && decision.Refused >= 0 && decision.Voided >= 0
                    && decision.Fault >= 0 && decision.Dead >= 0 && decision.Unindexed >= 0
                    && decision.Attempts >= decision.Completed + decision.Refused + decision.Dead + decision.Voided,
                    "decision " + decision.Step + ": the quality block does not add up (" + decision.Attempts + " attempts, "
                    + decision.Completed + " completed, " + decision.Refused + " refused, " + decision.Dead + " dead, " + decision.Voided + " voided)");
                // 状态行块：行数 int（writer 写的，和头的各段加出来对得上就过）+ 每行 44 个字节
                //（卡、第二张卡、原型序号、16 个数；排法同格式 2 的行）。没有动作行。
                int writtenRows = reader.ReadInt32();
                int rows = Observation.FixedRows + decision.Hand + decision.Mine + decision.Theirs
                    + Observation.ActivationRows + decision.Counts;
                Check(writtenRows == rows, "decision " + decision.Step + ": the state block says " + writtenRows
                    + " rows and the head adds up to " + rows);
                decision.Card = new int[rows];
                decision.Card2 = new int[rows];
                decision.Deck = new int[rows];
                decision.Num = new short[rows * set.Width];
                for (int r = 0; r < rows; r++) decision.Card[r] = reader.ReadInt32();
                for (int r = 0; r < rows; r++) decision.Card2[r] = reader.ReadInt32();
                for (int r = 0; r < rows; r++) decision.Deck[r] = reader.ReadInt32();
                for (int i = 0; i < decision.Num.Length; i++) decision.Num[i] = reader.ReadInt16();
                // 动作块：动作数 int + 每行 40 个字节（卡、第二张卡、16 个数；动作行没有原型列）。
                // 和头里的 actions 字段对不上就不是这个格式写出来的。
                int actionRows = reader.ReadInt32();
                Check(decision.Actions == actionRows, "decision " + decision.Step + ": the head says " + decision.Actions
                    + " action rows and the action block says " + actionRows);
                decision.ActionCard = new int[actionRows];
                decision.ActionCard2 = new int[actionRows];
                decision.ActionNum = new short[actionRows * set.Width];
                for (int r = 0; r < actionRows; r++) decision.ActionCard[r] = reader.ReadInt32();
                for (int r = 0; r < actionRows; r++) decision.ActionCard2[r] = reader.ReadInt32();
                for (int i = 0; i < decision.ActionNum.Length; i++) decision.ActionNum[i] = reader.ReadInt16();
                if (decision.Label == -2)
                {
                    decision.Visits = new int[reader.ReadInt32()];
                    for (int i = 0; i < decision.Visits.Length; i++) decision.Visits[i] = reader.ReadInt32();
                    // 访问段的个数：老形状正好是动作数；写侧开了逐动作均值（SOLOSTONE_RECORD_Q）的是 2×动作数 + 1
                    // ——访问数、哨兵 -1、每个动作一个均值（float 按 int 槽写）。都不是就不是这个写法写出来的。
                    if (decision.Visits.Length != decision.Actions)
                    {
                        Check(decision.Visits.Length == 2 * decision.Actions + 1, "decision " + decision.Step
                            + ": the visit tail holds " + decision.Visits.Length + " ints for " + decision.Actions + " action(s)");
                        Check(decision.Visits[decision.Actions] == -1, "decision " + decision.Step
                            + ": the mean-values segment does not start with the -1 sentinel (slot " + decision.Actions + " is "
                            + decision.Visits[decision.Actions] + ")");
                        decision.Means = new float[decision.Actions];
                        Buffer.BlockCopy(decision.Visits, 4 * (decision.Actions + 1), decision.Means, 0, 4 * decision.Actions);
                        Array.Resize(ref decision.Visits, decision.Actions);
                    }
                }
                // 决定的尾巴（第 6 步）：标了往后模拟的再读四个分格，「都不是」= rollouts 减这四个。
                if (decision.Rollouts > 0)
                {
                    decision.Finish = reader.ReadInt32();
                    decision.Threat = reader.ReadInt32();
                    decision.Crash = reader.ReadInt32();
                    decision.Unfinished = reader.ReadInt32();
                    Check(decision.Finish + decision.Threat + decision.Crash + decision.Unfinished <= decision.Rollouts,
                        "decision " + decision.Step + ": the four labelled outcomes add up past the " + decision.Rollouts + " rollouts");
                }
                game.Decisions.Add(decision);
            }
            set.Games.Add(game);
            // 文件尾（第 6 步）：每一局读完都得跟着它；文件在文件尾的最后一个字节结束，没有文件尾的文件是被截断的。
            if (stream.Position == stream.Length)
                throw new InvalidDataException(set.Tag + ": the file has no trailer; it is cut after game " + set.Games.Count);
            try
            {
                index = reader.ReadInt32();
            }
            // 文件尾读到一半断了：数没读全和整个没有一样是被截断，报一条说了原因的错，不放流的异常出去。
            catch (EndOfStreamException)
            {
                throw new InvalidDataException(set.Tag + ": the trailer is cut (the file ends inside the trailer)");
            }
        }
        // 文件尾：7 个 int（没打完的局数、采集时抛了的局数、局数、决定数、往后模拟的局数、其中崩了的、其中没打完的）
        // 加两个 long（打这些局的墙钟毫秒、往后模拟的墙钟毫秒）。局数和决定数就是读出来的那些，不再存。
        try
        {
            set.GamesUnfinished = reader.ReadInt32();
            set.GamesCrashed = reader.ReadInt32();
            _ = reader.ReadInt32();
            _ = reader.ReadInt32();
            set.Rollouts = reader.ReadInt32();
            set.RolloutCrashed = reader.ReadInt32();
            set.RolloutUnfinished = reader.ReadInt32();
            set.GameMs = reader.ReadInt64();
            set.LabelMs = reader.ReadInt64();
        }
        // 同上：文件尾的数读到一半断了就报截断，消息带 tag 和原因。
        catch (EndOfStreamException)
        {
            throw new InvalidDataException(set.Tag + ": the trailer is cut (the file ends inside the trailer)");
        }
        Check(stream.Position == stream.Length, "the file has " + (stream.Length - stream.Position) + " bytes after the trailer");
        return set;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }
}

/// <summary>
/// 把一个策略的每个决定写成样本：它做决定之前先把局面编码，做完（有人标答案的话再标上）再记一行。
/// 它自己不挑动作。换一个对局就是上一局结束了，那一局这时候才写出去，结果从打完的对局上读；
/// 最后一个对局在 <see cref="Dispose"/> 的时候写。
/// <para>watch：每局统计的钩子，记这条线走到哪一步（几号位、做了什么、8 个计数），线策略自己提供。</para>
/// <para>decks：两边的牌表号（统计文件的 deck_id），局完了问一次，第 6 步写进每局块；不给是空串。
/// rollout：这个座位普通决定（不是换牌、不是对方回合里让我答的选择）的往后模拟标签，
/// <see cref="RolloutLabeler.Label"/> 的返回值；标签、作废数和墙钟毫秒都从它来，文件尾的 label ms 也由它累。</para>
/// <para>label 和 visits 两种答案来源互斥，由接线的一方按座位的角色给（SeatPolicies 的 <see cref="AnswerSource"/>）：
/// label 是老师或会判的策略给的「哪一个动作」（普通决定是合法清单里的下标，换牌是留下的那一个 ChooseTask，
/// 录音策略换成留位）；visits 是搜索自博弈座位给的根访问分布——普通决定的答案写 -2，换牌没有访问分布，
/// 答案仍是 label 给的留位（搜索座位的换牌不搜索，是它自己的换牌头留的）。两个都不给的决定没有答案（-1）。
/// means 是同一搜索座位的逐动作根均值（写侧的门 SOLOSTONE_RECORD_Q 开了才接线）：跟着 visits 一起取一起查长度，
/// 落在 -2 决定访问段的后面（SampleWriter 的 Decision）。</para>
/// <para>quality：搜索座位的决定质量块（MctsPolicy.LastQuality，每个决定一份；不是搜索座位是 null，写全 0）。
/// 录音策略自己再补两处：根观察里词表外的行数取两者的大（①类的判点在 Observation.Build，这里和搜索各看一份），
/// 搜索没有产出时置 fallback 位。</para>
/// </summary>
public sealed class RecordingPolicy : IPolicy, IDisposable
{
    private readonly int _seat;
    private readonly IPolicy _inner;
    private readonly SampleWriter _writer;
    private readonly Func<Game, Controller, IReadOnlyList<PlayerTask>, (PlayerTask Task, int Phase)> _label;
    /// <summary>搜索自博弈座位的普通决定：这次搜索在根上各合法动作的访问次数（和合法清单同序）；不是搜索座位是 null。</summary>
    private readonly Func<Game, Controller, IReadOnlyList<PlayerTask>, int[]> _visits;
    /// <summary>同一搜索座位的逐动作根均值（写侧的门开了才接线；关着或不是搜索座位是 null）。</summary>
    private readonly Func<Game, Controller, IReadOnlyList<PlayerTask>, float[]> _means;
    /// <summary>搜索座位的决定质量块（格式 5 的决定头）；不是搜索座位是 null。</summary>
    private readonly Func<Game, Controller, IReadOnlyList<PlayerTask>, DecisionQuality> _quality;
    private readonly Action<Game, Controller, PlayerTask, int[]> _watch;
    /// <summary>这一局的原型对（我的、对方的，从记录的座位看）：局完了写出去的时候问一次。</summary>
    private readonly Func<Game, Controller, (int Mine, int Theirs)> _archetypes;
    /// <summary>这一局的牌表号对（统计文件的 deck_id）：局完了问一次，第 6 步写进每局块；不给是空串。</summary>
    private readonly Func<Game, Controller, (string Mine, string Theirs)> _decks;
    /// <summary>这个座位普通决定的往后模拟标签（第 6 步）：换牌和对方回合的选择不标（这两个头没有标签）。</summary>
    private readonly Func<Game, Controller, int, RolloutLabel> _rollout;
    private bool _searchFallback;
    private readonly int[] _stats = new int[SampleWriter.Stats];
    private Game _game;
    private Controller _player;   // 这一局这个座位：局完了 Close 从它问牌表号、读终局痕迹
    private int _steps;
    private int _mineArch = -1, _theirArch = -1;   // 这局开始时读定的原型对，Close 时写进块头
    private string _mineDeck = "", _theirDeck = "";   // 这局开始时读定的牌表号对，Close 时写进块头（懒 Close 的坑同原型对）

    public RecordingPolicy(int seat, IPolicy inner, SampleWriter writer,
        Func<Game, Controller, IReadOnlyList<PlayerTask>, (PlayerTask Task, int Phase)> label = null,
        Action<Game, Controller, PlayerTask, int[]> watch = null,
        Func<Game, Controller, (int Mine, int Theirs)> archetypes = null,
        Func<Game, Controller, (string Mine, string Theirs)> decks = null,
        Func<Game, Controller, int, RolloutLabel> rollout = null,
        Func<Game, Controller, IReadOnlyList<PlayerTask>, int[]> visits = null,
        Func<Game, Controller, IReadOnlyList<PlayerTask>, float[]> means = null,
        Func<Game, Controller, IReadOnlyList<PlayerTask>, DecisionQuality> quality = null)
    {
        _seat = seat;
        _inner = inner;
        _writer = writer;
        _label = label;
        _watch = watch;
        _archetypes = archetypes;
        _decks = decks;
        _rollout = rollout;
        _visits = visits;
        _means = means;
        _quality = quality;
    }

    public string Name => "recorded " + _inner.Name;

    /// <summary>这个座位的样本 writer（并行采集的合并从它拿分片的块跨度、局数和决定数；没配 --samples-dir 是 null）。</summary>
    internal SampleWriter Writer => _writer;

    /// <summary>没记下来的决定：普通决定的下标答案指着一个被动作张量截掉的动作（下标越过了落盘的动作行），
    /// 或者访问分布比截断后的动作行长（它和合法清单同序，长出来的那截没有动作行）。换牌不会被截。</summary>
    public int Skipped { get; private set; }

    /// <summary>已落盘且带前推标签的决定数。</summary>
    public int Labelled => _writer?.Labelled ?? 0;

    /// <summary>标签作废的决定数：崩了的加没打完的超过一半（作废规则见 <see cref="SampleWriter"/> 的类说明）。</summary>
    public int LabelsVoid => _writer?.LabelsVoid ?? 0;

    /// <summary>往后模拟花的墙钟毫秒（这个策略记下的），<see cref="Finish"/> 转给文件尾的 label ms。</summary>
    public long LabelMs { get; private set; }

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        if (!ReferenceEquals(game, _game))
        {
            Close();
            _game = game;
            // 原型对和牌表号对都在这局开始时读定、存住：Close 要等下一局的第一个决定才跑，到那时真实接线里
            // SeatPolicies 的牌表已被下一局覆写，再读就是下一局的一对（牌表号对同坑：串行里下一局的牌表盖了
            // 上一局写出去的 deck_id，@原型抽牌时局局不同就看得出，固定牌表看不见）。
            (_mineArch, _theirArch) = _archetypes != null ? _archetypes(game, player) : (-1, -1);
            (_mineDeck, _theirDeck) = _decks != null ? _decks(game, player) : ("", "");
            _player = player;
            _steps = 0;
            _searchFallback = false;
            Array.Clear(_stats);
        }
        Observation observation = Observation.Build(game, player, legal);
        RolloutLabel rollout = null;
        // 换牌的决定和对方回合里让我做的选择不做往后模拟：这两个头在这些决定上没有标签（12-16 第 3 节）。
        if (_rollout != null && !observation.Mulligan && game.CurrentPlayer.PlayerId == player.PlayerId)
        {
            rollout = _rollout(game, player, _steps);
            LabelMs += rollout?.Ms ?? 0;
        }
        PlayerTask task = _inner.Choose(game, player, legal);
        int label = -1, phase = 0;
        if (_label != null)
        {
            (PlayerTask answer, phase) = _label(game, player, legal);
            label = answer != null && legal.Contains(answer) ? KeepOrIndex(observation, answer, legal) : -1;
            // 不变值④：普通决定的答案下标要落回同一批实例的合法清单；换牌的答案是手牌各行的留位掩码，不是下标。
            if (LeagueInvariants.Check && !observation.Mulligan && answer != null)
                LeagueInvariants.AnswerPointsAtTask(legal, answer, label);
        }
        // 搜索自博弈座位的普通决定：答案是这次搜索的根访问分布（和合法清单同序，样本写 -2）；换牌没有访问分布，
        // 答案是上面那一条留位。不是搜索座位是 null。分布必须铺满合法清单，铺不满就不写：这是接线错了，不是数据。
        int[] visits = null;
        float[] means = null;
        if (_visits != null && !observation.Mulligan)
        {
            visits = _visits(game, player, legal);
            if (visits != null && !visits.Any(n => n > 0)) _searchFallback = true;
            if (visits != null && visits.Length != legal.Count)
                throw new InvalidOperationException($"the search's visit counts lay out {visits.Length} numbers on {legal.Count} legal actions");
            // 逐动作均值跟着访问数一起取（门开才接线）：同一份合法清单，长度对不上是接线错了，不是数据。
            means = _means?.Invoke(game, player, legal);
            if (means != null && means.Length != legal.Count)
                throw new InvalidOperationException($"the search's mean values lay out {means.Length} numbers on {legal.Count} legal actions");
        }
        // 质量块：搜索座位给；这里补录音策略自己看得到的两处——根观察里词表外的行数（取两者的大）、
        // 搜索没有产出（访问分布全 0）时的 fallback 位。
        DecisionQuality quality = _quality?.Invoke(game, player, legal);
        if (quality != null)
        {
            DecisionQualityFlags flags = quality.Flags;
            if (observation.UnindexedCards > 0) flags |= DecisionQualityFlags.VocabMissing;
            if (visits != null && !visits.Any(n => n > 0)) flags |= DecisionQualityFlags.Fallback;
            quality = quality with { Flags = flags, RootUnindexed = Math.Max(quality.RootUnindexed, observation.UnindexedCards) };
        }
        if (_writer != null)
        {
            // 换牌的答案是手牌的「留」位，不指动作；普通决定的答案是动作张量里的下标，动作被上限截掉之后的答案没法落盘：
            // 下标指着一个被截掉的动作不落盘，访问分布比截断后的动作行长也不落盘。
            float value = _inner is IValuePolicy valued ? valued.LastValue : float.NaN;
            bool cut = !observation.Mulligan && (visits != null ? observation.ActionCount < legal.Count : label >= observation.ActionCount);
            if (cut) Skipped++;
            else if (visits != null) _writer.Decision(_steps++, _seat, game.Turn, observation, visits, phase, value, rollout, means, quality);
            else _writer.Decision(_steps++, _seat, game.Turn, observation, label, phase, value, rollout, quality);
        }
        _watch?.Invoke(game, player, task, _stats);
        return task;
    }

    /// <summary>换牌的决定把「留哪几张」记成手牌各行的位，其余记合法清单里的下标。</summary>
    public static int KeepOrIndex(Observation observation, PlayerTask task, IReadOnlyList<PlayerTask> legal)
    {
        if (!observation.Mulligan)
        {
            for (int i = 0; i < legal.Count; i++)
                if (ReferenceEquals(legal[i], task)) return i;
            return -1;
        }
        int mask = 0;
        if (task is ChooseTask pick)
            for (int row = 0; row < observation.HandIds.Length; row++)
                if (pick.Choices.Contains(observation.HandIds[row])) mask |= 1 << row;
        return mask;
    }

    /// <summary>采集端给本局两个座位传入同一份实战结果。</summary>
    public void CompleteGame(GameResult result, SampleQuality searchQuality = SampleQuality.Unknown)
    {
        SampleQuality quality = SampleQuality.Known | searchQuality;
        if (result.Crashed) quality |= SampleQuality.Crashed;
        if (result.BlankPlays > 0) quality |= SampleQuality.BlankPlayed;
        if (_searchFallback) quality |= SampleQuality.SearchFallback;
        Close(quality);
    }

    private void Close(SampleQuality quality = SampleQuality.Unknown)
    {
        if (_game == null || _writer == null) return;
        _writer.End(_game.State == State.COMPLETE,
            _game.Player1.PlayState == PlayState.WON ? 1 : _game.Player2.PlayState == PlayState.WON ? 2 : 0, _game.Turn, _steps, _stats,
            _mineArch, _theirArch, (int)_game.Seed, _game.FirstPlayer.PlayerId, _mineDeck, _theirDeck, Trace(_player), quality);
        _game = null;
    }

    /// <summary>终局痕迹：这个座位这局打出的牌各是几张（PlayHistory 只在打出时记一条），按卡牌序号升序。</summary>
    private static (int Card, int Copies)[] Trace(Controller player) =>
        player.PlayHistory
            .Select(entry => CardIndex.Of(entry.SourceCard.Id))
            .GroupBy(card => card)
            .Select(group => (Card: group.Key, Copies: group.Count()))
            .OrderBy(pair => pair.Card)
            .ToArray();

    /// <summary>采集端收尾（这一批跑完了）：先把还没落盘的最后一局关掉（Close 是懒的，要等下一局的第一个决定或 Dispose，
    /// 直接写文件尾会把整局块留在文件尾后面），再写文件尾。崩了的局数和打局的墙钟毫秒由调用方给。</summary>
    public void Finish(int gamesCrashed, long gameMs)
    {
        Close();
        _writer?.Finish(new SampleRunSummary { GamesCrashed = gamesCrashed, GameMs = Math.Max(0, gameMs), LabelMs = LabelMs });   // Dispose 兜底的 Finish(0, 0) 会算出负的打局毫秒，钳到 0
    }

    public void Dispose()
    {
        Close();
        _writer?.Dispose();
    }
}
