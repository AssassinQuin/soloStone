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
/// 样本文件，格式 solostone-samples/1，小端。一个文件是一串对局，一局是一串决定。
/// <para>开头：8 个字节 "LSAMPLE1"，每行的数的个数（int），词表（int 张数，每张一个 .NET 的长度前缀串，就是
/// <see cref="CardIndex"/> 的次序），这一个文件的说明（串）。</para>
/// <para>一局：序号、打完了没有、赢家（1、2，没有是 0）、回合数、记下的决定数、8 个每局统计、决定数，然后是各个决定。</para>
/// <para>一个决定：在一局里是第几个决定、谁的（1、2）、第几回合、种类（0 换牌，1 普通）、答案、阶段、策略当时报的胜率
/// （单精度，没有是 NaN），手牌、我的随从、对方的随从、计数、动作各几行，然后是每行的卡牌序号、第二张卡、数。</para>
/// <para>答案：普通决定是合法清单里的下标，没有答案是 -1；换牌是手牌各行的「留」压成的位。阶段是标答案的那一方给的
/// （线策略用到哪条规则），没有是 0。模拟器只写，Python 只读；两边的数对不对得上，由 league-neural-parity 那一组 proof 对拍。</para>
/// </summary>
public sealed class SampleWriter : IDisposable
{
    public const string Magic = "LSAMPLE1";
    public const int Stats = 8;

    private readonly BinaryWriter _out;
    private readonly MemoryStream _buffer = new();
    private readonly BinaryWriter _pending;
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
        _out.Write(tag ?? "");
    }

    public int Games { get; private set; }
    public int Decisions { get; private set; }

    /// <summary>记一个决定。答案和阶段见类上的说明。</summary>
    public void Decision(int step, int seat, int turn, Observation observation, int label, int phase, float value)
    {
        int rows = observation.Rows;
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
        _pending.Write(observation.Actions);
        foreach (int card in observation.Card) _pending.Write(card);
        foreach (int card in observation.Card2) _pending.Write(card);
        foreach (short number in observation.Num) _pending.Write(number);
        _decisions++;
    }

    /// <summary>一局打完了：把它写出去。</summary>
    public void End(bool finished, int winner, int turns, int steps, int[] stats)
    {
        _out.Write(_index++);
        _out.Write(finished ? 1 : 0);
        _out.Write(winner);
        _out.Write(turns);
        _out.Write(steps);
        for (int i = 0; i < Stats; i++) _out.Write(i < stats.Length ? stats[i] : 0);
        _out.Write(_decisions);
        _buffer.Position = 0;
        _buffer.CopyTo(_out.BaseStream);
        _buffer.SetLength(0);
        _out.Flush();
        Games++;
        Decisions += _decisions;
        _decisions = 0;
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
    public int Step, Seat, Turn, Kind, Label, Phase, Hand, Mine, Theirs, Counts, Actions;
    public float Value;
    public int[] Card, Card2;
    public short[] Num;
    public bool Mulligan => Kind == 0;
    public int Rows => Card.Length;
}

public sealed class SampleGame
{
    public int Index, Winner, Turns, Steps, Finished;
    public int[] Stats = new int[SampleWriter.Stats];
    public List<SampleDecision> Decisions = new();
}

public sealed class SampleSet
{
    public int Width;
    public string[] Vocab;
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
        set.Tag = reader.ReadString();
        while (stream.Position < stream.Length)
        {
            var game = new SampleGame { Index = reader.ReadInt32() };
            game.Finished = reader.ReadInt32();
            game.Winner = reader.ReadInt32();
            game.Turns = reader.ReadInt32();
            game.Steps = reader.ReadInt32();
            for (int i = 0; i < game.Stats.Length; i++) game.Stats[i] = reader.ReadInt32();
            int decisions = reader.ReadInt32();
            for (int d = 0; d < decisions; d++)
            {
                var decision = new SampleDecision {
                    Step = reader.ReadInt32(), Seat = reader.ReadInt32(), Turn = reader.ReadInt32(), Kind = reader.ReadInt32(),
                    Label = reader.ReadInt32(), Phase = reader.ReadInt32(), Value = reader.ReadSingle(),
                    Hand = reader.ReadInt32(), Mine = reader.ReadInt32(), Theirs = reader.ReadInt32(), Counts = reader.ReadInt32(), Actions = reader.ReadInt32(),
                };
                int rows = Observation.FixedRows + decision.Hand + decision.Mine + decision.Theirs + decision.Counts + decision.Actions;
                decision.Card = new int[rows];
                decision.Card2 = new int[rows];
                decision.Num = new short[rows * set.Width];
                for (int r = 0; r < rows; r++) decision.Card[r] = reader.ReadInt32();
                for (int r = 0; r < rows; r++) decision.Card2[r] = reader.ReadInt32();
                for (int i = 0; i < decision.Num.Length; i++) decision.Num[i] = reader.ReadInt16();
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
    private readonly int[] _stats = new int[SampleWriter.Stats];
    private Game _game;
    private int _steps;

    public RecordingPolicy(int seat, IPolicy inner, SampleWriter writer,
        Func<Game, Controller, IReadOnlyList<PlayerTask>, (PlayerTask Task, int Phase)> label = null,
        Action<Game, Controller, PlayerTask, int[]> watch = null)
    {
        _seat = seat;
        _inner = inner;
        _writer = writer;
        _label = label;
        _watch = watch;
    }

    public string Name => "recorded " + _inner.Name;

    /// <summary>没记下来的决定：合法动作多到编不下。</summary>
    public int Skipped { get; private set; }

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        if (!ReferenceEquals(game, _game))
        {
            Close();
            _game = game;
            _steps = 0;
            Array.Clear(_stats);
        }
        Observation observation = Observation.Build(game, player, legal);
        PlayerTask task = _inner.Choose(game, player, legal);
        int label = -1, phase = 0;
        if (_label != null)
        {
            (PlayerTask answer, phase) = _label(game, player, legal);
            label = answer != null && legal.Contains(answer) ? KeepOrIndex(observation, answer, legal) : -1;        }
        if (_writer != null)
        {
            if (observation.Overflow || label >= observation.Actions && !observation.Mulligan) Skipped++;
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
            _game.Player1.PlayState == PlayState.WON ? 1 : _game.Player2.PlayState == PlayState.WON ? 2 : 0, _game.Turn, _steps, _stats);
        _game = null;
    }

    public void Dispose()
    {
        Close();
        _writer?.Dispose();
    }
}
