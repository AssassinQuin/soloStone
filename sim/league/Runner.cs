using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>开一局要的一切：两边的牌表、随机种子、谁先手。Shuffled 关掉时不洗牌，牌表顺序就是抽牌顺序
/// （回放模式专用：记录里没有牌表，重放一方只能照开手和抽牌摆库，随机数要和写记录的一局对上，
/// 两个游戏都不能在开局洗牌）。</summary>
public sealed record GameSpec(DeckList Deck1, DeckList Deck2, int Seed, int FirstPlayer = 1)
{
    public bool Shuffled { get; init; } = true;
}

/// <summary>一局的结果。没打完时 Finished 为假，Error 写原因。</summary>
public sealed class GameResult
{
    public int Winner { get; init; }       // 1 或 2；平局或没打完是 0
    public bool Tied { get; init; }
    public bool Finished { get; init; }
    /// <summary>抛了异常的局（Error 里是异常）；停摆的局 <see cref="Finished"/> 为假而它是假。</summary>
    public bool Crashed { get; init; }
    public int Turns { get; init; }
    public int Actions { get; init; }
    public int Hero1Health { get; init; }
    public int Hero2Health { get; init; }
    public string Error { get; init; }
    /// <summary>这一局打出的白板（引擎有这张卡、没写行为）的卡牌 ID，去重排序；<see cref="BlankPlays"/> 是打出次数。</summary>
    public IReadOnlyCollection<string> BlankCards { get; init; } = Array.Empty<string>();
    public int BlankPlays { get; init; }
}

/// <summary>
/// 把一局打到结束的循环。决定全部走引擎自己的入口：待回答的选择、换牌和普通动作。
/// 写法照被删掉的上游模拟器（sim/HsSim/Simulation.cs，在 git 历史里）。
/// </summary>
public static class Runner
{
    public const int MaxTurns = 200;
    public const int MaxActions = 20000;
    public const int MaxActionsPerTurn = 300;
    /// <summary>同一个玩家连着做这么多次一模一样的动作，就算空转，马上报出来。</summary>
    public const int MaxRepeats = 30;

    public static Game NewGame(GameSpec spec)
    {
        // 先手只能是 1 或 2。不先查的话，引擎在开局时按下标取玩家，报的是一处越界和一串引擎里的调用栈，看不出是这里传错了
        // （2026-12-14，一个 proof 把种子当成了先手）。
        if (spec.FirstPlayer != 1 && spec.FirstPlayer != 2)
            throw new ArgumentException("the first player is 1 or 2, not " + spec.FirstPlayer, nameof(spec));
        var game = new Game(new GameConfig {
            Player1Name = "Player 1", Player2Name = "Player 2",
            Player1HeroCard = spec.Deck1.Hero, Player1HeroClass = spec.Deck1.Hero.Class, Player1Deck = spec.Deck1.Cards.ToList(),
            Player2HeroCard = spec.Deck2.Hero, Player2HeroClass = spec.Deck2.Hero.Class, Player2Deck = spec.Deck2.Cards.ToList(),
            // 构筑类卡的备牌：不交，带这种牌的牌表开局就被引擎拒掉（Missing sideboard selections）。
            Player1Sideboards = spec.Deck1.Sideboards, Player2Sideboards = spec.Deck2.Sideboards,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            StartPlayer = spec.FirstPlayer, Shuffle = spec.Shuffled, RandomSeed = spec.Seed,
            SkipMulligan = false, History = false, Logging = false
        });
        game.StartGame();
        LeagueInvariants.Seats(game);
        return game;
    }

    /// <summary>
    /// 现在该谁做决定，以及它合法的决定，顺序固定。换牌时是“留下哪几张”的全部选法（引擎的换牌选项是留下的清单）；
    /// 有待回答的选择时是各个选项；其余时候是当前玩家的动作。
    /// </summary>
    public static List<PlayerTask> Legal(Game game)
    {
        Controller mulligan = new[] { game.Player2, game.Player1 }
            .FirstOrDefault(player => player.Choice?.ChoiceType == ChoiceType.MULLIGAN);
        if (mulligan != null)
        {
            int[] cards = mulligan.Choice.Choices.OrderBy(id => id).ToArray();
            return Enumerable.Range(0, 1 << cards.Length)
                .Select(mask => (PlayerTask)ChooseTask.Mulligan(mulligan,
                    cards.Where((_, bit) => (mask & (1 << bit)) != 0).ToList()))
                .ToList();
        }
        if (game.CurrentPlayer.Choice == null && game.CurrentOpponent.Choice != null)
            return game.CurrentOpponent.Choice.Choices.Select(id => (PlayerTask)ChooseTask.Pick(game.CurrentOpponent, id)).ToList();
        if (game.CurrentPlayer.Choice == null)
        {
            // 两边的 Choice 都是空的，却挂着一条要人回答的决定（引擎的新式决定不一定体现在 Choice 上）：先答它，谁的都一样，
            // 不答的话列出来的是普通动作，哪一个都会被引擎拒绝。
            var pending = Pending(game);
            if (pending != null)
            {
                Controller owner = pending.ControllerId == game.Player1.Id ? game.Player1 : game.Player2;
                return pending.Options.Select(option => (PlayerTask)ChooseTask.Pick(owner, option.EntityId)).ToList();
            }
        }
        return game.CurrentPlayer.Options();
    }

    /// <summary>引擎里挂着的、要人回答的决定；「现在能做什么」那一条不算。没有就是 null。</summary>
    public static PendingDecision Pending(Game game) =>
        game.GetPendingDecisions().FirstOrDefault(d => d.Kind != DecisionKind.Options);

    /// <summary>引擎拒绝一个动作时，把当时挂着的东西写出来：阶段、有没有待选的效果、两边的决定和 Choice。</summary>
    public static string Waiting(Game game)
    {
        var decisions = game.GetPendingDecisions().Select(d => $"{(d.ControllerId == game.Player1.Id ? 1 : 2)}:{d.Kind}({d.Options.Count})");
        string ChoiceOf(Controller player) => player.Choice == null ? "-"
            : $"{player.Choice.ChoiceType}(src={SourceCard(game, player.Choice.SourceId)}, {player.Choice.Choices.Count} 张)";
        return $"step {game.Step}, suspended effect {game.Resolution.HasSuspendedEffect}, decisions [{string.Join(", ", decisions)}],"
            + $" choices {ChoiceOf(game.Player1)}/{ChoiceOf(game.Player2)}";
    }

    private static string SourceCard(Game game, int entityId)
    {
        try { return game.IdEntityDic[entityId].Card.Id; }
        catch { return "entity " + entityId; }
    }

    /// <summary>
    /// 执行一个决定。挂着待选的效果时只有 TryAnswer 这一条路；两边都换完牌之后由这里调用 MainBegin 开局。
    /// 返回引擎是否接受。
    /// </summary>
    public static bool Act(Game game, PlayerTask task)
    {
        if (game.Resolution.HasSuspendedEffect)
        {
            var pending = Pending(game);
            return task is ChooseTask choice && pending != null
                && game.TryAnswer(new DecisionAnswer(pending.Id, task.Controller.Id, choice.Choices), out _);
        }
        bool accepted = game.Process(task);
        if (game.Step == Step.BEGIN_MULLIGAN && game.Player1.MulliganState == Mulligan.DONE && game.Player2.MulliganState == Mulligan.DONE)
            game.MainBegin();
        return accepted;
    }

    /// <summary>
    /// 打完一局。没打完（回合或动作超限、引擎拒绝、抛异常）不算失败抛出，而是记在 GameResult 里。
    /// check 为真时每一步之后都查一遍不变量，查出来就当作异常。
    /// traced：每一步做完之后调用一次，给出对局、这一步的动作、第几步和这个动作的写法（做之前记下的），给对局日志用。
    /// </summary>
    public static GameResult Play(GameSpec spec, IPolicy policy1, IPolicy policy2, Action<Game, PlayerTask, int> afterStep = null, bool check = false,
        Action<Game, PlayerTask, int, string> traced = null) =>
        Play(NewGame(spec), policy1, policy2, afterStep, check, traced);

    /// <summary>把一局已经开好的对局打完（proof 里先摆好场面再交给它）。</summary>
    public static GameResult Play(Game game, IPolicy policy1, IPolicy policy2, Action<Game, PlayerTask, int> afterStep = null, bool check = false,
        Action<Game, PlayerTask, int, string> traced = null, int maxActions = MaxActions) =>
        PlayCore(game, policy1, policy2, check, null, afterStep, traced, maxActions);

    /// <summary>模拟与录制在同一循环中检查动作，录制结果只统计写入的非换牌步骤。</summary>
    internal static GameResult PlayCore(Game game, IPolicy policy1, IPolicy policy2, bool check,
        RecordedGame.Recorder recorder, Action<Game, PlayerTask, int> afterStep = null,
        Action<Game, PlayerTask, int, string> traced = null, int maxActions = MaxActions)
    {
        int step = 0, attempted = 0;
        string stalled = null, doing = null;
        var limits = new PlayLimits(maxActions);
        var blanks = new SortedSet<string>(StringComparer.Ordinal);
        int blankPlays = 0;
        try
        {
            while (game.State != State.COMPLETE)
            {
                stalled = limits.BeforeAction(game);
                if (stalled != null) break;

                attempted = step + 1;
                doing = null;
                var legal = Legal(game);
                if (legal.Count == 0) { stalled = $"no legal action at step {step}, turn {game.Turn}"; break; }
                Controller actor = legal[0].Controller;
                PlayerTask task = (actor == game.Player1 ? policy1 : policy2).Choose(game, actor, legal);
                if (task == null || !legal.Contains(task)) { stalled = $"the policy named an action that is not legal at step {step}"; break; }
                // 玩家是几号看 PlayerId：Controller.Id 是实体的号（Game.cs 构造时定成 2 和 3），2026-12-13 之前的报错里写的都是它。
                string done = Describe(actor.PlayerId, task, game);     // 做完之后实体的位置就不可靠了，动作要在做之前记
                doing = done;
                string blank = BlankId(task);
                bool accepted = recorder?.TryRecord(task, legal) ?? Act(game, task);
                if (!accepted)
                {
                    stalled = $"the engine rejected the chosen action at step {step}: {done}; waiting: {Waiting(game)}";
                    break;
                }
                step++;
                // 白板照常结算（数值进场、文字不发生），这里只记一笔，run 汇总点名（和 ReplayPlayer.ExecuteStep 同一条判定）。
                if (blank != null) { blanks.Add(blank); blankPlays++; }
                stalled = limits.AfterAction(game, done);
                if (check)
                {
                    var problems = Invariants.Check(game);
                    if (problems.Count != 0) throw new InvalidOperationException($"after step {step}: {string.Join("; ", problems)}");
                }
                if (stalled != null) break;
                afterStep?.Invoke(game, task, step);
                traced?.Invoke(game, task, step, done);
            }
        }
        catch (Exception error)
        {
            // 策略尚未给出动作时不能误报上一步。
            // 引擎里最靠上的几帧一并给出，文件和行号来自构建出来的符号。
            var frames = (error.StackTrace ?? "").Split('\n')
                .Select(line => line.Trim()).Where(line => line.Contains(".cs:")).Take(6).ToList();
            string waiting;
            try { waiting = Waiting(game); }
            catch { waiting = "（崩得太深，挂起状态读不出来）"; }
            return new GameResult {
                Crashed = true,
                Turns = game.Turn, Actions = recorder?.Record.Steps.Count ?? step,
                BlankCards = blanks, BlankPlays = blankPlays,
                Error = $"{error.GetType().Name}: {error.Message} (turn {game.Turn}, action {attempted}: {doing ?? "before choosing"})"
                    + "\n    " + waiting
                    + (frames.Count == 0 ? "" : "\n    " + string.Join("\n    ", frames))
            };
        }
        bool finished = game.State == State.COMPLETE;
        return new GameResult {
            Finished = finished, Turns = game.Turn, Actions = recorder?.Record.Steps.Count ?? step,
            BlankCards = blanks, BlankPlays = blankPlays,
            Winner = game.Player1.PlayState == PlayState.WON ? 1 : game.Player2.PlayState == PlayState.WON ? 2 : 0,
            Tied = finished && game.Player1.PlayState == PlayState.TIED,
            Hero1Health = game.Player1.Hero.Health, Hero2Health = game.Player2.Hero.Health,
            Error = stalled
        };
    }

    /// <summary>为模拟和录制对局统一计算已执行动作与停摆边界。</summary>
    internal sealed class PlayLimits(int maxActions)
    {
        private int _actions, _turnStart, _turn, _repeats;
        private string _lastAction;

        /// <summary>在询问策略前检查回合和动作上限，并按动作发起时的回合归账。</summary>
        internal string BeforeAction(Game game)
        {
            string last = _lastAction ?? "none";
            if (game.Turn > MaxTurns) return $"turn {game.Turn} exceeds {MaxTurns} after {_actions} actions; the last one was {last}";
            if (_actions >= maxActions) return $"game reached its action limit of {maxActions}; the last one was {last}";
            if (game.Turn != _turn)
            {
                _turn = game.Turn;
                _turnStart = _actions;
            }
            if (_actions - _turnStart >= MaxActionsPerTurn)
                return $"turn {_turn} reached its action limit of {MaxActionsPerTurn}; the last one was {last}";
            return null;
        }

        /// <summary>登记引擎已接受的动作，并在连续重复达到上限时报告该动作。</summary>
        internal string AfterAction(Game game, string action)
        {
            // 换牌也消耗执行预算，即使录制器将它另存为 mulligan。
            _actions++;
            _repeats = action == _lastAction ? _repeats + 1 : 1;
            _lastAction = action;
            if (_repeats >= MaxRepeats && game.State != State.COMPLETE)
                return $"turn {game.Turn}: the same action {_repeats} times in a row: {action}" + AttackState(game, action);
            return null;
        }
    }

    /// <summary>空转的是一次攻击时，把攻击方、被打方的现场写出来（0 血不死的「僵尸」是这类空转最常见的原因，
    /// 2026-12-14 假面狂欢者打恐龙统领的空转就是这样定的）。</summary>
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
        try { waiting = Waiting(game); }
        catch { waiting = "（崩得太深，挂起状态读不出来）"; }
        return "\n    " + string.Join("; ", named) + "\n    " + waiting;
    }

    /// <summary>一个动作的身份：谁的、哪一种、哪张牌或哪个随从、打谁；是一个选择（CHOOSE）时，最后多写选中的是哪几张牌
    /// （发现选了哪张、恩佐斯用了哪个技能、技能打谁），实体号要在动作做之前查。不用 PlayerTask.ToString()：动作做完之后它可能抛异常。
    /// 对局日志的决定块也用它写每个候选（SeatPolicies.LoggedPolicy）。</summary>
    public static string Describe(int actor, PlayerTask task, Game game)
    {
        string choice = task is ChooseTask pick
            ? string.Join("/", pick.Choices.Select(id => game.IdEntityDic.TryGetValue(id, out var entity) ? entity.Card.Id : id.ToString()))
            : "";
        return $"{actor} {task.PlayerTaskType} {task.Source?.Card?.Id ?? "-"} {task.Target?.Card?.Id ?? "-"}{(choice.Length == 0 ? "" : " " + choice)}";
    }

    /// <summary>一个动作的身份，给策略数「同一种动作这一回合做过几次」用（<see cref="NeuralPolicy.RepeatLimit"/>）。动作做之前查。</summary>
    public static string Key(PlayerTask task, Game game) => Describe(0, task, game);

    /// <summary>
    /// 这个动作打出了一张白板（引擎有这张卡、没写行为）就给出卡牌 ID，否则 null。
    /// 判定和 ReplayPlayer.ExecuteStep 记 BlankCards 那一段同一条规则；英雄和英雄技能按玩家认，不在这里。
    /// 白板照常结算，模拟器不改引擎：只负责把它记下来，run 汇总点名，好让「环境里混进了没实现的卡」自己浮出来。
    /// </summary>
    public static string BlankId(PlayerTask task) =>
        task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Card is Card played && !played.Implemented
            ? played.Id : null;
}

/// <summary>每一步之后都应该成立的事。查出来一条就是引擎错了。</summary>
public static class Invariants
{
    public static IReadOnlyList<string> Check(Game game)
    {
        var problems = new List<string>();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            string who = player == game.Player1 ? "player 1" : "player 2";
            if (player.HandZone.Count > Controller.MaxHandSize) problems.Add($"{who} holds {player.HandZone.Count} cards");
            if (player.BoardZone.SlotCount > Game.MAX_MINIONS_ON_BOARD) problems.Add($"{who} has {player.BoardZone.SlotCount} slots used");
            // 水晶的上限是这个玩家身上的 MAXRESOURCES（Generic.ChangeManaCrystal 以它为顶），平时是 10；
            // 抬高上限的卡（EDR_000 伊瑟拉、VAC_949 攀上新高）把它往上加，所以不能写死 10。
            if (player.BaseMana < 0 || player.BaseMana > player[GameTag.MAXRESOURCES]) problems.Add($"{who} has {player.BaseMana} mana crystals");
            // 过载锁住的水晶可以比这一回合有的水晶还多（同一回合连着几张过载牌，比如雷霆绽放被日蚀施放两次）：
            // 真实对局里这时就是 0 点法力，多锁的那几个不留到下一回合。引擎照公式算（水晶 + 临时 - 已用 - 锁住），
            // RemainingMana 会是负的，0 费的牌照常能打。所以只在这个数低于“多锁的那几个”时才算引擎错了。
            int overLocked = Math.Max(0, player.OverloadLocked - player.BaseMana - player.TemporaryMana);
            if (player.RemainingMana < -overLocked) problems.Add($"{who} has {player.RemainingMana} mana left");
            if (game.State == State.RUNNING && player.Hero.Health <= 0) problems.Add($"{who} is at {player.Hero.Health} health in a running game");
            // 牌库或手牌的列表里列着一张不在这里的牌：引擎的 Add 不会把牌从原来的区域摘掉（docs/PITFALLS.md），哪一条路忘了先摘，
            // 牌库里就留下一张“幽灵”——之后抽到的是同一个实体，带着它在战场上受过的伤（2026-12-13：Madam Goya 召唤的黄金狗头人）。
            foreach (var (zone, name) in new[] { ((SabberStoneCore.Model.Zones.LimitedZone<IPlayable>)player.DeckZone, "deck"), (player.HandZone, "hand") })
                foreach (var card in zone)
                    if (card.Zone != zone)
                        problems.Add($"{who}'s {name} lists {card.Card.Id}#{card.Id}, which is in {(card.Zone == null ? "no zone" : card.Zone.Type.ToString())}");
            // ⑬：手牌的实际费用（card.Cost，不是定义上的 card.Card.Cost）不低于 0，也不低于当时的费用下限。
            foreach (var card in player.HandZone)
            {
                string costProblem = LeagueInvariants.HandCostProblem(who, card, card.Cost, LeagueInvariants.HandCostFloor(card));
                if (costProblem != null) problems.Add(costProblem);
            }
            // 0 血还在场上的随从：引擎没发现它死了（没标「待销毁」），或者效果已经做完却没跑死亡结算。两种都是引擎错了：
            // 留着它，打它的攻击每次都白做，对局要卡满三百个动作才报出来（2026-12-12 恶魔猎手那批的冒烟局）。
            // 效果中途的等待不算：多米诺效应先打 2 点再问往哪边，这期间被击倒的随从带着「待销毁」留在场上是合法的。
            // 等待有两种（2026-12-13 法师的冒烟局种子 38 翻出来的）：挂在 Resolution 上的可挂起效果，和旧式的选择——
            // 冰霜打击（RLK_025）打死随从以后先开发现、答完才清场（FrostStrike.cs：零售的次序），这个等待是 Controller.Choice。
            if (game.State == State.RUNNING)
            {
                bool waiting = game.Resolution.HasSuspendedEffect || player.Choice != null || player.Opponent.Choice != null;
                foreach (var minion in player.BoardZone)
                    if (minion.Health <= 0 && (!minion.ToBeDestroyed || !waiting))
                        problems.Add($"{who} keeps {minion.Card.Id} on the board at {minion.Health} health");
            }
        }
        return problems;
    }
}
