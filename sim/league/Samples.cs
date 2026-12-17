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

/// <summary>
/// 样本文件，格式 solostone-samples/3，小端。一个文件是一串对局，一局是一串决定。
/// <para>开头：8 个字节 "LSAMPLE3"，每行的数的个数（int），卡表词表（int 张数，每张一个 .NET 的长度前缀串，就是
/// <see cref="CardIndex"/> 的次序），原型词表（int 个数；每个是名字串、职业串、在该职业里的占比万分比 int、
/// 这副牌表的画像 <see cref="Observation.ProfileLen"/> 个 short，次序同统计文件的 archetypes，
/// <see cref="Archetypes"/> 没装载时是 0 个），这一个文件的说明（串）。</para>
/// <para>一局：序号、打完了没有、赢家（1、2，没有是 0）、回合数、记下的决定数、我的原型序号、对方的原型序号
/// （原型词表里的序号，对不上时是 -1）、我的牌表画像（<see cref="Observation.ProfileLen"/> 个 short，
/// 这局第一个记下的决定的 <see cref="Observation.MineProfile"/>；一个决定都没记下时是全 0）、
/// 8 个每局统计、决定数，然后是各个决定。</para>
/// <para>一个决定：48 字节的头（在一局里是第几个决定、谁的（1、2）、第几回合、种类（0 换牌，1 普通）、答案、阶段、
/// 策略当时报的胜率（单精度，没有是 NaN），手牌、我的随从、对方的随从、计数各几行，动作张量几行）；
/// 然后是状态行块（行数 int，然后每行 44 个字节：卡牌序号、第二张卡、原型序号各 int，数 16 个 short——先写
/// 全部行的卡牌序号、再全部第二张卡、再全部原型序号、再全部数，和格式 2 的行一个排法；状态行里没有动作行）；
/// 然后是动作块（动作数 int，行同样是 44 个字节、排法同格式 2 的动作行，和合法清单同序）。</para>
/// <para>答案：普通决定是合法清单里的下标，没有答案是 -1；换牌是手牌各行的「留」压成的位；第三种是各动作的访问次数
/// ——答案写 -2，决定的尾巴上跟着 int 的个数和那几个 int（和合法清单同序），搜索自博弈各轮用它（设计第 3 节）。
/// 阶段是标答案的那一方给的（线策略用到哪条规则），没有是 0。模拟器只写，Python 只读；
/// 两边的数对不对得上，由 league-neural-parity 那一组 proof 对拍。</para>
/// </summary>
public sealed class SampleWriter : IDisposable
{
    public const string Magic = "LSAMPLE3";
    public const int Stats = 8;

    private readonly BinaryWriter _out;
    private readonly MemoryStream _buffer = new();
    private readonly BinaryWriter _pending;
    private readonly short[] _mineProfile = new short[Observation.ProfileLen];   // 这局的我的画像：第一个记下的决定存住，End 写出
    private int _decisions;
    private int _index;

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
        _out.Write(tag ?? "");
    }

    public int Games { get; private set; }
    public int Decisions { get; private set; }

    /// <summary>记一个决定。答案和阶段见类上的说明。</summary>
    public void Decision(int step, int seat, int turn, Observation observation, int label, int phase, float value)
    {
        Write(step, seat, turn, observation, label, null, phase, value);
    }

    /// <summary>搜索自博弈各轮的决定：答案是各动作的访问次数（和合法清单同序），样本里写成 -2 加决定尾巴上的一串数。</summary>
    public void Decision(int step, int seat, int turn, Observation observation, int[] visits, int phase, float value)
    {
        if (visits == null) throw new ArgumentNullException(nameof(visits), "the visit counts of an answered decision are never null");
        Write(step, seat, turn, observation, -2, visits, phase, value);
    }

    private void Write(int step, int seat, int turn, Observation observation, int label, int[] visits, int phase, float value)
    {
        int rows = observation.Rows;
        if (observation.ActionCard == null || observation.ActionCard2 == null || observation.ActionNum == null
            || observation.ActionCard.Length != observation.ActionCount || observation.ActionCard2.Length != observation.ActionCount
            || observation.ActionNum.Length != observation.ActionCount * Observation.Width
            || observation.MineProfile == null || observation.MineProfile.Length != Observation.ProfileLen)
            throw new InvalidOperationException("the observation's action tensor or deck profile does not add up ("
                + observation.ActionCount + " actions, " + (observation.ActionNum?.Length ?? -1) + " action numbers)");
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
            _pending.Write(visits.Length);
            foreach (int visit in visits) _pending.Write(visit);
        }
        _decisions++;
    }

    /// <summary>一局打完了：把它写出去。两个原型序号是这个座位看的（我的、对方的）。</summary>
    public void End(bool finished, int winner, int turns, int steps, int[] stats, int mineArch = -1, int theirArch = -1)
    {
        _out.Write(_index++);
        _out.Write(finished ? 1 : 0);
        _out.Write(winner);
        _out.Write(turns);
        _out.Write(steps);
        _out.Write(mineArch);
        _out.Write(theirArch);
        for (int i = 0; i < Observation.ProfileLen; i++) _out.Write(_mineProfile[i]);   // 我的画像：紧跟两个原型序号
        for (int i = 0; i < Stats; i++) _out.Write(i < stats.Length ? stats[i] : 0);
        _out.Write(_decisions);
        _buffer.Position = 0;
        _buffer.CopyTo(_out.BaseStream);
        _buffer.SetLength(0);
        _out.Flush();
        Games++;
        Decisions += _decisions;
        _decisions = 0;
        Array.Clear(_mineProfile);
    }

    public void Dispose()
    {
        _pending.Dispose();
        _buffer.Dispose();
        _out.Dispose();
    }
}

public sealed class SampleDecision
{
    public int Step, Seat, Turn, Kind, Label, Phase, Hand, Mine, Theirs, Counts;
    /// <summary>头里的 actions 字段：动作张量的行数（换牌是 0；动作过了上限被截断时是截断后的行数）。</summary>
    public int Actions;
    public float Value;
    public int[] Card, Card2;
    /// <summary>每一行的原型序号（候选行和我的卡组行之外是 -1）。</summary>
    public int[] Deck;
    /// <summary>答案是访问次数（Label == -2）时的那一串数，和合法清单同序；其他答案是 null。</summary>
    public int[] Visits;
    /// <summary>状态行的数，行优先，每行 Width 个；动作行的数在 <see cref="ActionNum"/>。</summary>
    public short[] Num;
    /// <summary>动作块：和合法清单同序的动作行，行数是 <see cref="Actions"/>。</summary>
    public int[] ActionCard, ActionCard2;
    public short[] ActionNum;
    public bool Mulligan => Kind == 0;
    public int Rows => Card.Length;
}

public sealed class SampleGame
{
    public int Index, Winner, Turns, Steps, Finished;
    /// <summary>这个座位看的原型：我的、对方的（原型词表里的序号，对不上是 -1）。</summary>
    public int MineArch, TheirArch;
    /// <summary>我的牌表画像：这局第一个记下的决定的观察带的画像（一个决定都没有时是全 0）。</summary>
    public short[] MineProfile = new short[Observation.ProfileLen];
    public int[] Stats = new int[SampleWriter.Stats];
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
    public List<SampleGame> Games = new();

    /// <summary>把一整个文件读进内存。proof 和对拍用；训练器有自己的读法，不一次读完。</summary>
    public static SampleSet Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        var set = new SampleSet();
        Check(System.Text.Encoding.ASCII.GetString(reader.ReadBytes(SampleWriter.Magic.Length)) == SampleWriter.Magic, "sample file magic");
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
        while (stream.Position < stream.Length)
        {
            var game = new SampleGame { Index = reader.ReadInt32() };
            game.Finished = reader.ReadInt32();
            game.Winner = reader.ReadInt32();
            game.Turns = reader.ReadInt32();
            game.Steps = reader.ReadInt32();
            game.MineArch = reader.ReadInt32();
            game.TheirArch = reader.ReadInt32();
            for (int s = 0; s < Observation.ProfileLen; s++) game.MineProfile[s] = reader.ReadInt16();
            for (int i = 0; i < game.Stats.Length; i++) game.Stats[i] = reader.ReadInt32();
            int decisions = reader.ReadInt32();
            for (int d = 0; d < decisions; d++)
            {
                var decision = new SampleDecision {
                    Step = reader.ReadInt32(), Seat = reader.ReadInt32(), Turn = reader.ReadInt32(), Kind = reader.ReadInt32(),
                    Label = reader.ReadInt32(), Phase = reader.ReadInt32(), Value = reader.ReadSingle(),
                    Hand = reader.ReadInt32(), Mine = reader.ReadInt32(), Theirs = reader.ReadInt32(), Counts = reader.ReadInt32(), Actions = reader.ReadInt32(),
                };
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
                }
                game.Decisions.Add(decision);
            }
            set.Games.Add(game);
        }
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
/// </summary>
public sealed class RecordingPolicy : IPolicy, IDisposable
{
    private readonly int _seat;
    private readonly IPolicy _inner;
    private readonly SampleWriter _writer;
    private readonly Func<Game, Controller, IReadOnlyList<PlayerTask>, (PlayerTask Task, int Phase)> _label;
    private readonly Action<Game, Controller, PlayerTask, int[]> _watch;
    /// <summary>这一局的原型对（我的、对方的，从记录的座位看）：局完了写出去的时候问一次。</summary>
    private readonly Func<Game, Controller, (int Mine, int Theirs)> _archetypes;
    /// <summary>我的牌表画像的来源：接线的一方（SeatPolicies）在牌表落地时给；不给时观察自己从看得见的段现算。
    /// 牌表画像和现算画像差的是硬币一类不在牌表里的牌——训练样本要的是牌表画像，直记和重演转换的画像才同源。</summary>
    internal Func<Controller, short[]> ProfileProvider { get; set; }
    private readonly int[] _stats = new int[SampleWriter.Stats];
    private Game _game;
    private int _steps;
    private int _mineArch = -1, _theirArch = -1;   // 这局开始时读定的原型对，Close 时写进块头

    public RecordingPolicy(int seat, IPolicy inner, SampleWriter writer,
        Func<Game, Controller, IReadOnlyList<PlayerTask>, (PlayerTask Task, int Phase)> label = null,
        Action<Game, Controller, PlayerTask, int[]> watch = null,
        Func<Game, Controller, (int Mine, int Theirs)> archetypes = null)
    {
        _seat = seat;
        _inner = inner;
        _writer = writer;
        _label = label;
        _watch = watch;
        _archetypes = archetypes;
    }

    public string Name => "recorded " + _inner.Name;

    /// <summary>没记下来的决定：普通决定的答案指着一个被动作张量截掉的动作（下标越过了落盘的动作行）。</summary>
    public int Skipped { get; private set; }

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        if (!ReferenceEquals(game, _game))
        {
            Close();
            _game = game;
            // 原型对在这局开始时读定、存住：Close 要等下一局的第一个决定才跑，到那时真实接线里
            // SeatPolicies 的牌表已被下一局覆写，再读就是下一局的一对（2026-12-17 终审发现 2）。
            (_mineArch, _theirArch) = _archetypes != null ? _archetypes(game, player) : (-1, -1);
            _steps = 0;
            Array.Clear(_stats);
        }
        Observation observation = Observation.Build(game, player, legal, ProfileProvider?.Invoke(player));
        PlayerTask task = _inner.Choose(game, player, legal);
        int label = -1, phase = 0;
        if (_label != null)
        {
            (PlayerTask answer, phase) = _label(game, player, legal);
            label = answer != null && legal.Contains(answer) ? KeepOrIndex(observation, answer, legal) : -1;
        }
        if (_writer != null)
        {
            // 换牌的答案是手牌的「留」位，不指动作；普通决定的答案是动作张量里的下标，动作被上限截掉之后的答案没法落盘。
            if (!observation.Mulligan && label >= observation.ActionCount) Skipped++;
            else
            {
                _writer.Decision(_steps++, _seat, game.Turn, observation, label, phase, _inner is IValuePolicy valued ? valued.LastValue : float.NaN);
            }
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

    private void Close()
    {
        if (_game == null || _writer == null) return;
        _writer.End(_game.State == State.COMPLETE,
            _game.Player1.PlayState == PlayState.WON ? 1 : _game.Player2.PlayState == PlayState.WON ? 2 : 0, _game.Turn, _steps, _stats,
            _mineArch, _theirArch);
        _game = null;
    }

    public void Dispose()
    {
        Close();
        _writer?.Dispose();
    }
}
