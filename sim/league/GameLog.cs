using System.Globalization;
using SabberStoneCore.Model;

namespace LeagueSim;

/// <summary>
/// 一局对局的完整日志，写成一个文本文件，文件名里带种子和先手：拿出某局就是按名字打开（负责人 2026-12-17 的要求）。
/// <para>
/// 四个部分：<see cref="Open"/> 写头（两副牌表、种子和先手、这一轮的策略说明、复跑命令——照它重跑一遍，
/// 两个文件 diff 应逐字节相同，这就是「模拟是否正确」的可执行判据，确定性由 proof <c>game-log</c> 钉住）；
/// mcts 座位的每个决定一块（SeatPolicies.LoggedPolicy 拼行：每个候选的访问数和平均价值、树选中的下标、
/// 根访问数、根价值、耗时，抽世界的读数一行（<c>world: arch=… ver=… redraw=… resid=… short=…</c>，第 5 步），
/// 退回带原因，老师判票、换牌和唯一合法动作记「未搜索」），回答「蒙特卡洛树搜索有没有生效」；
/// 动作行沿用 --trace-dir 的格式（第几步、第几回合、谁做了什么、做完之后双方看得见的状态），回答「模拟得对不对」；
/// <see cref="Result"/> 写尾行。矩阵模式沿用 --trace-dir 和 --trace-games 的门（没打完的总写），
/// 普通对局 --log-dir 每局都写。</para>
/// <para>日志里没有时间戳这一类跑一次变一样的东西：同种子重打要能逐字节复现。行进内存里攒着，
/// <see cref="Save"/> 才落盘——矩阵模式打完了才知道这一局过不过门。</para>
/// </summary>
public sealed class GameLog
{
    private readonly List<string> _lines = new();

    private GameLog() { }

    /// <summary>开一个日志：头四行（牌表、种子和先手、策略、复跑命令）加动作行的格式说明。文件在 <see cref="Save"/> 时才写出。</summary>
    public static GameLog Open(string directory, string fileName, GameSpec spec, string policies, bool invariants, string rerun)
    {
        var log = new GameLog { FilePath = Path.Combine(directory, fileName) };
        foreach (var (name, deck) in new[] { ("deck1", spec.Deck1), ("deck2", spec.Deck2) })
            log._lines.Add($"# {name} {deck.Id} {deck.Key} {deck.Archetype} / {deck.Name}");
        log._lines.Add($"# seed {spec.Seed}, first player {spec.FirstPlayer}, {policies}{(invariants ? ", invariants checked" : "")}");
        log._lines.Add("# rerun: " + (string.IsNullOrEmpty(rerun) ? "(not recorded)" : rerun));
        log._lines.Add("# step, turn, action (player, kind, source card, target card, and for a choice the cards chosen), then each side as seen after it:"
            + " health/armor/attack, mana left/crystals, hand, deck, secrets, weapon, board (card attack/health; t taunt, f frozen, z exhausted)");
        return log;
    }

    /// <summary>日志要写到的位置；<see cref="Save"/> 之前文件不存在。</summary>
    public string FilePath { get; private set; }

    /// <summary>决定块和别的说明行整行进来（行在 SeatPolicies.LoggedPolicy 里拼，这里不拼格式）。</summary>
    public void Raw(string line) => _lines.Add(line);

    /// <summary>一个动作做完之后的行：第几步、第几回合、谁做了什么，然后双方看得见的状态。
    /// 动作的写法（done）要在做之前记好（做完之后实体的位置就不可靠了，Runner 是这么给的）。</summary>
    public void Action(int step, int turn, string done, SabberStoneCore.Model.Game game) => _lines.Add($"{step}\t{turn}\t{done}\t{Seen(game)}");

    /// <summary>一局打完的尾行。error 里的换行压成空格，日志一行一条。</summary>
    public void Result(GameResult result)
    {
        string error = result.Error == null ? "" : "; " + result.Error.Replace('\n', ' ').Replace('\r', ' ');
        _lines.Add($"# result: {(result.Finished ? "finished" : "NOT FINISHED")}, winner {result.Winner}, tied {(result.Tied ? 1 : 0)},"
            + $" turns {result.Turns}, actions {result.Actions}{error}");
    }

    /// <summary>写出文件（目录不存在就建）。矩阵模式只给过门的局（--trace-games 和没打完的）调它；普通对局每局都写。</summary>
    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(FilePath))!);
        File.WriteAllLines(FilePath, _lines);
    }

    /// <summary>双方看得见的状态：血量/护甲/攻击、剩的法力/水晶、手牌和牌库的张数、奥秘数、武器，然后是战场。
    /// 原来是 Program 里给 --trace-dir 用的局部函数，日志成了一等公民后搬到这里。</summary>
    public static string Seen(SabberStoneCore.Model.Game game)
    {
        var text = new System.Text.StringBuilder();
        foreach (var side in new[] { game.Player1, game.Player2 })
        {
            text.Append('P').Append(side.PlayerId).Append(' ').Append(side.Hero.Health).Append('/').Append(side.Hero.Armor).Append('/').Append(side.Hero.AttackDamage)
                .Append(" m").Append(side.RemainingMana).Append('/').Append(side.BaseMana)
                .Append(" h").Append(side.HandZone.Count).Append(" d").Append(side.DeckZone.Count)
                .Append(" s").Append(side.SecretZone.Count).Append(" w").Append(side.Hero.Weapon?.Card.Id ?? "-").Append(" [");
            foreach (var minion in side.BoardZone)
                text.Append(minion.Card.Id).Append(' ').Append(minion.AttackDamage).Append('/').Append(minion.Health)
                    .Append(minion.HasTaunt ? "t" : "").Append(minion.IsFrozen ? "f" : "").Append(minion.IsExhausted ? "z" : "").Append("; ");
            text.Append("]  ");
        }
        return text.ToString();
    }

    /// <summary>价值的写法：不变文化（日志要能跨机器逐字节复现），最多三位小数就够读。</summary>
    internal static string Value(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
