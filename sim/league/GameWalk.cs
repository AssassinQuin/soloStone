using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// 实走（Runner.Play）与写记录（RecordedGame）共用的走局循环：守护条件（回合/动作/单回合/连发空转/观察层无进展上限）、
/// 决定分发（合法清单 → 策略挑选 → 校验）、白板计数、不变量检查、停摆与崩溃的 GameResult 组装，只有这一份。
/// 两方的差异全挂在钩子上：Execute 落一个决定（写记录方借它拦截换牌、不计步），Finish 在收局前落记录方的
/// 终局痕迹，afterStep/traced 是实走方的逐步出口（采样、对局日志）。每局一个实例，跑一次 <see cref="Run"/>。
/// </summary>
internal sealed class GameWalk
{
    private readonly Game _game;
    private readonly IPolicy _policy1, _policy2;
    private readonly Func<Game, PlayerTask, IReadOnlyList<PlayerTask>, int, string, StepOutcome> _execute;
    private readonly Action<Game, PlayerTask, int> _afterStep;
    private readonly Action<Game, PlayerTask, int, string> _traced;
    private readonly Action<string> _finish;
    private readonly bool _check;
    private readonly int _maxActions;
    private readonly bool _reportRecordedSteps;

    internal GameWalk(Game game, IPolicy policy1, IPolicy policy2,
        Func<Game, PlayerTask, IReadOnlyList<PlayerTask>, int, string, StepOutcome> execute,
        Action<Game, PlayerTask, int> afterStep, Action<Game, PlayerTask, int, string> traced,
        Action<string> finish, bool check, int maxActions, bool reportRecordedSteps = false)
    {
        _game = game;
        _policy1 = policy1;
        _policy2 = policy2;
        _execute = execute;
        _afterStep = afterStep;
        _traced = traced;
        _finish = finish;
        _check = check;
        _maxActions = maxActions;
        _reportRecordedSteps = reportRecordedSteps;
    }

    /// <summary>引擎拒绝一个动作的停摆串，实走和写记录共用同一条：同一个引擎故障，两方报法一致。</summary>
    internal static string RejectedAt(Game game, int step, string done) =>
        $"the engine rejected the chosen action at step {step}: {done}; waiting: {Runner.Waiting(game)}";

    /// <summary>局面签名：双方看得见的观察层压成一个字符串——棋盘卡名多重集（每只带攻/血与嘲讽/冻结/疲劳旗）、
    /// 手牌数、牌库数、英雄血、剩法力；不含实体号与槽位。</summary>
    internal static string Signature(Game game)
    {
        string Board(Controller player) => string.Join(";", player.BoardZone
            .Select(m => $"{m.Card.Id} {m.AttackDamage}/{m.Health}"
                + (m.HasTaunt ? "t" : "") + (m.IsFrozen ? "f" : "") + (m.IsExhausted ? "z" : ""))
            .OrderBy(entry => entry, StringComparer.Ordinal));
        return $"P1 hp{game.Player1.Hero.Health} mana{game.Player1.RemainingMana} hand{game.Player1.HandZone.Count} deck{game.Player1.DeckZone.Count} [{Board(game.Player1)}]"
            + $"|P2 hp{game.Player2.Hero.Health} mana{game.Player2.RemainingMana} hand{game.Player2.HandZone.Count} deck{game.Player2.DeckZone.Count} [{Board(game.Player2)}]";
    }

    internal GameResult Run()
    {
        int step = 0, turnStart = 0, turn = _game.Turn;   // step 记每次被接受的执行（换牌也算，录制器另存 mulligan 不计进记录步）
        int recorded = 0;                                 // 计进记录/结果的动作数（Counted 的）：录制方的 GameResult.Actions 报它
        string stalled = null, lastAction = null, lastKey = null, doing = null;
        int attempted = 0;                                // 崩溃消息报的「第几个动作」：选动作前就记下，策略里崩了也不误报上一步
        int repeats = 0;
        int noProgress = 0;                               // 观察层无进展的连续步数：和 repeats 一样，回合一换就清零
        string lastSignature = null;
        var blanks = new SortedSet<string>(StringComparer.Ordinal);
        int blankPlays = 0;
        try
        {
            while (_game.State != State.COMPLETE)
            {
                if (_game.Turn > Runner.MaxTurns) { stalled = $"turn {_game.Turn} exceeds {Runner.MaxTurns} after {step} actions; the last one was {lastAction ?? "none"}"; break; }
                if (step >= _maxActions) { stalled = $"game reached its action limit of {_maxActions}; the last one was {lastAction ?? "none"}"; break; }
                if (_game.Turn != turn) { turn = _game.Turn; turnStart = step; noProgress = 0; lastSignature = null; }
                if (step - turnStart >= Runner.MaxActionsPerTurn) { stalled = $"turn {turn} reached its action limit of {Runner.MaxActionsPerTurn}; the last one was {lastAction ?? "none"}"; break; }

                attempted = step + 1;
                doing = null;
                var legal = Runner.Legal(_game);
                if (legal.Count == 0) { stalled = $"no legal action at step {step}, turn {_game.Turn}"; break; }
                Controller actor = legal[0].Controller;
                PlayerTask task = (actor == _game.Player1 ? _policy1 : _policy2).Choose(_game, actor, legal);
                if (task == null || !legal.Contains(task)) { stalled = $"the policy named an action that is not legal at step {step}"; break; }
                // 玩家是几号看 PlayerId：Controller.Id 是实体的号（Game.cs 构造时定成 2 和 3），不是座次号。
                string done = Runner.Describe(actor.PlayerId, task, _game);     // 做完之后实体的位置就不可靠了，动作要在做之前记
                doing = done;
                string key = Runner.Key(task, _game);

                StepOutcome outcome = _execute(_game, task, legal, step, done);
                if (outcome.Stalled != null) { stalled = outcome.Stalled; break; }
                step++;   // 换牌也消耗执行预算并推进步数——实走与录制同一本账
                // 记录步数紧跟执行结果记账（录制在钩子里已落盘，后面不变量崩了它也算）：录制方的 Actions 报它。
                if (outcome.Counted) recorded++;
                // 白板照常结算（数值进场、文字不发生），这里只记一笔，run 汇总点名（和 ReplayPlayer.ExecuteStep 同一条判定）。
                string blank = Runner.BlankId(task);
                if (blank != null) { blanks.Add(blank); blankPlays++; }
                // 同一个玩家连着做三十次一模一样的动作就是在空转：不等单回合的上限，现在就报，并说出是哪一个动作
                // （冒烟局里有整回合卡满上限才报的，还得二分牌表才知道是哪个动作）。空转判定对换牌一样成立。
                repeats = key == lastKey ? repeats + 1 : 1;
                lastKey = key;
                lastAction = done;
                if (_game.State != State.COMPLETE && repeats >= Runner.MaxRepeats) { stalled = $"turn {_game.Turn}: the same action {repeats} times in a row: {done}" + AttackState(_game, done); }
                // 观察层无进展是连发守卫的另一只眼：连发认「同一个动作」，认不出在 12 个槽位对之间轮换的互死攻击——
                // 假面狂欢者的亡语在死者原槽位换皮重召同名同身材的即攻复制，场面逐位回到原样，键却在轮换，谁也
                // 到不了三十连发，只能烧满单回合上限。签名（<see cref="Signature"/>）对实体号与槽位不敏感，正好盖住
                // 这个形状；正常攻击要改血量、上疲劳旗或收掉谁，签名跟着变，数不满三十，不误杀。计数从上一个动作
                // 结算后起算，所以签名一变就归一重来。
                if (stalled == null && _game.State != State.COMPLETE)
                {
                    string signature = Signature(_game);
                    noProgress = signature == lastSignature ? noProgress + 1 : 1;
                    lastSignature = signature;
                    if (noProgress >= Runner.MaxRepeats)
                        stalled = $"turn {_game.Turn}: no progress for {noProgress} actions in a row (the board signature never changed): {done}" + AttackState(_game, done);
                }
                if (_check)
                {
                    var problems = Invariants.Check(_game);
                    if (problems.Count != 0) throw new InvalidOperationException($"after step {step}: {string.Join("; ", problems)}");
                }
                if (stalled != null) break;
                // 换牌的记录拦截：答掉了，不是记录里的步骤，afterStep/traced 都不走。
                if (!outcome.Counted) continue;
                _afterStep?.Invoke(_game, task, step);
                _traced?.Invoke(_game, task, step, done);
            }
        }
        catch (Exception error)
        {
            _finish?.Invoke(stalled);
            // 抛异常也要说出在做哪一步（和停摆一样）：只报异常名的时候，还得二分牌表才知道是哪张牌。
            // 引擎里最靠上的几帧一并给出，文件和行号来自构建出来的符号。
            var frames = (error.StackTrace ?? "").Split('\n')
                .Select(line => line.Trim()).Where(line => line.Contains(".cs:")).Take(6).ToList();
            string waiting;
            try { waiting = Runner.Waiting(_game); }
            catch { waiting = "（崩得太深，挂起状态读不出来）"; }
            return new GameResult {
                Crashed = true,
                Turns = _game.Turn, Actions = _reportRecordedSteps ? recorded : step,
                BlankCards = blanks, BlankPlays = blankPlays,
                Error = $"{error.GetType().Name}: {error.Message} (turn {_game.Turn}, action {attempted}: {doing ?? "before choosing"})"
                    + "\n    " + waiting
                    + (frames.Count == 0 ? "" : "\n    " + string.Join("\n    ", frames))
            };
        }
        _finish?.Invoke(stalled);
        bool finished = _game.State == State.COMPLETE;
        return new GameResult {
            Finished = finished, Turns = _game.Turn, Actions = _reportRecordedSteps ? recorded : step,
            BlankCards = blanks, BlankPlays = blankPlays,
            Winner = _game.Player1.PlayState == PlayState.WON ? 1 : _game.Player2.PlayState == PlayState.WON ? 2 : 0,
            Tied = finished && _game.Player1.PlayState == PlayState.TIED,
            Hero1Health = _game.Player1.Hero.Health, Hero2Health = _game.Player2.Hero.Health,
            Error = stalled
        };
    }

    /// <summary>空转的是一次攻击时，把攻击方、被打方的现场写出来（0 血不死的「僵尸」是这类空转最常见的原因，
    /// 假面狂欢者打恐龙统领的空转就是这样定的）。</summary>
    private static string AttackState(Game game, string done)
    {
        var parts = done.Split(' ');
        if (parts.Length < 4 || parts[1] != "MINION_ATTACK") return "";
        string State(Minion m) => m == null ? "-"
            : $"{m.Card.Id} a{m.AttackDamage} h{m.Health}/{m.BaseHealth} dmg{m.Damage} tbd={m.ToBeDestroyed} zone={m.Zone.Type}"
            + $" dormant={m[GameTag.DORMANT]} untouch={m[GameTag.UNTOUCHABLE]}";
        var ids = new[] { parts[2], parts[3] };
        var named = game.Player1.BoardZone.Concat(game.Player2.BoardZone)
            .Where(m => ids.Contains(m.Card.Id)).Select(State).ToList();
        string waiting;
        try { waiting = Runner.Waiting(game); }
        catch { waiting = "（崩得太深，挂起状态读不出来）"; }
        return "\n    " + string.Join("; ", named) + "\n    " + waiting;
    }
}

/// <summary>Execute 落一个决定的落点：<see cref="Stalled"/> 非空就是引擎拒绝、停摆收局；<see cref="Counted"/> 为假
/// 是决定已被钩子处理、不算一步（换牌记录路），循环不计步不计数直接走下一轮。</summary>
internal readonly struct StepOutcome
{
    private StepOutcome(bool counted, string stalled)
    {
        Counted = counted;
        Stalled = stalled;
    }

    /// <summary>照常落成一步。</summary>
    internal static StepOutcome Step { get; } = new(true, null);

    /// <summary>决定已被钩子处理（换牌的记录拦截），不算一步。</summary>
    internal static StepOutcome NotAStep { get; } = new(false, null);

    /// <summary>引擎拒绝了这一步：停摆收局，原因是这条。</summary>
    internal static StepOutcome Rejected(string reason) => new(false, reason);

    internal bool Counted { get; }
    internal string Stalled { get; }
}
