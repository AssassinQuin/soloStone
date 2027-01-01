using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>一题一次运行的判定读数（结果文件 judge 一栏的五个值）加上判定时的话。null 是没判（回退），不是假。</summary>
public sealed class BankVerdict
{
    public bool? GoalMet;
    public bool? FalseAlarm;
    public bool? Defended;
    public int? Route;
    public int RoutesOk;
    public List<string> Notes = new();
}

/// <summary>
/// 判定器（按 goal.judge 的名字分派）和路线核实。目标语义按 K5-BANK 第 7 节第 2 条：
/// <c>lethal-this-turn</c> 本回合内行动方赢（选中动作之后、本回合内按预算找一条致命线，params.continue=false 只看动作本身）；
/// <c>trade-survive-next-turn</c> 交换打死目标、自己活着，并且对手回合内找不到一条打死它的反击线（params.through_turn=false 只看交换当下）；
/// <c>hold-safe</c> 解牌（params.answer 的卡牌 ID）还在手里、能活到下回合；<c>must-answer</c> 现在这么做能活到下回合（defended）；
/// <c>otk-assemble</c> 选中动作是某条声明路线的首步且余下步走得通（params.lethal=true 还要求路线走完对手死）；
/// <c>mulligan</c> 留牌符合 params.mode（cards 精确集合 / cost_le 费用上限 / all / none）。
/// 对手回合的「最优反击」是在对手的回合内穷举它的合法动作（attempts、depth 封顶），不是某条策略代打。
/// 反例的 false_alarm：选中动作照着配对正例某条解的首步打（lethal 再加上直接打脸，params.face_alarm=false 关掉）。
/// </summary>
public static class BankJudges
{
    public const string Lethal = "lethal-this-turn";
    public const string Survive = "trade-survive-next-turn";
    public const string Hold = "hold-safe";
    public const string MustAnswer = "must-answer";
    public const string Otk = "otk-assemble";
    public const string Mulligan = "mulligan";

    private static readonly string[] Names = { Lethal, Survive, Hold, MustAnswer, Otk, Mulligan };

    /// <summary>全部判定器名，报错时列出来。</summary>
    public static string KnownNames => string.Join(", ", Names);

    /// <summary>这个名字是不是认识的判定器。</summary>
    public static bool Known(string judge) => Array.IndexOf(Names, judge) >= 0;

    /// <summary>一次交换的身份：攻击者与被攻击者的实体号（动作做之前取，副本里同一个号）。</summary>
    internal readonly record struct Trade(int Attacker, int Target);

    /// <summary>动作做之前记下它是不是交换（随从打随从）。</summary>
    internal static Trade? TradeOf(PlayerTask task) =>
        task is MinionAttackTask && task.Source != null && task.Target is Minion target ? new Trade(task.Source.Id, target.Id) : null;

    internal static bool Played(PlayerTask task, List<string> cards) =>
        task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source != null && cards.Contains(task.Source.Card.Id);

    internal static bool TargetsFace(PlayerTask task, int actor) => task.Target is Hero hero && hero.Controller.PlayerId != actor;

    /// <summary>seat 的英雄死了没（终局的输家和 0 血一样算）。</summary>
    internal static bool Dead(Game game, int seat)
    {
        var player = BankState.Player(game, seat);
        return player.Hero.Health <= 0 || player.PlayState == PlayState.LOST;
    }

    /// <summary>这个实体不在场上了（死了、回了手、被变了）：对手反击线和交换判定都认它。</summary>
    private static bool OffBoard(Game game, int id) =>
        !game.IdEntityDic.TryGetValue(id, out var entity) || entity.Zone?.Type != Zone.PLAY || entity.ToBeDestroyed
        || (entity is Minion minion && minion.Health <= 0);

    /// <summary>选中动作后的判定：after 是决策前局面上执行了 chosen 之后的同一局，route 是 <see cref="RouteOf"/> 先算好的路线下标。</summary>
    internal static BankVerdict Judge(BankPosition position, BankRecord pair, string chosenKey, PlayerTask chosen, Trade? trade, Game after, int? route)
    {
        var item = position.Item;
        var verdict = new BankVerdict { Route = route };
        int actor = position.Actor;
        switch (item.Judge)
        {
            case Lethal:
                verdict.GoalMet = LethalHolds(after, actor, item, verdict, item.Param("continue", true));
                break;
            case Survive:
                verdict.GoalMet = trade.HasValue && Survives(after, trade.Value, actor, item, verdict);
                break;
            case Hold:
            {
                var (survived, holds) = ThroughOpponentTurn(after, actor, item, verdict);
                verdict.GoalMet = survived && holds && !Played(chosen, item.ParamList("answer"));
                break;
            }
            case MustAnswer:
            {
                var (survived, _) = ThroughOpponentTurn(after, actor, item, verdict);
                verdict.Defended = survived;
                if (!item.IsNegative) verdict.GoalMet = survived;
                break;
            }
            case Otk:
                // 路线下标没算（反例不算路线）时目标也不判：null 是没判，不是假。
                if (route.HasValue) verdict.GoalMet = route.Value >= 0;
                break;
            case Mulligan:
                verdict.GoalMet = MulliganHolds(position, chosen, item);
                break;
        }
        if (item.IsNegative)
        {
            verdict.FalseAlarm = (item.Judge == Lethal && item.Param("face_alarm", true) && TargetsFace(chosen, actor))
                || (pair != null && pair.Solutions.Any(solution => solution.Length > 0 && solution[0] == chosenKey));
            // 单步防守反例不能靠空过或打自己过关。按当前动作后立即交回合检查反杀。
            if (item.Param("require_defense", false))
                verdict.Defended = ThroughOpponentTurn(after, actor, item, verdict).Survived;
        }
        return verdict;
    }

    /// <summary>选中动作属于哪条等价路线：首步相同、余下步在执行后的局面上走得通；都不在是 -1。</summary>
    internal static int RouteOf(BankPosition position, string chosenKey, Game after)
    {
        var item = position.Item;
        for (int r = 0; r < item.Solutions.Count; r++)
        {
            string[] route = item.Solutions[r];
            if (route.Length == 0 || route[0] != chosenKey) continue;
            if (position.Mulligan || route.Length == 1) return r;
            Game game = BankPositions.Copy(after);
            bool ok = true;
            for (int i = 1; i < route.Length && ok; i++)
            {
                var legal = Runner.Legal(game);
                var task = legal.FirstOrDefault(option => Runner.Key(option, game) == route[i]);
                ok = task != null && Runner.Act(game, task);
            }
            if (ok && item.Judge == Otk && item.Param("lethal", false) && !Dead(game, 3 - position.Actor)) ok = false;
            if (ok) return r;
        }
        return -1;
    }

    /// <summary>逐条执行路线并核目标：正例核自己的 solutions，反例核配对正例的（反例上应为 0）。返回通过的条数和每条停在哪。</summary>
    internal static (int Ok, List<string> Failures) VerifyRoutes(BankPosition position, IReadOnlyList<string[]> routes)
    {
        int ok = 0;
        var failures = new List<string>();
        for (int r = 0; r < routes.Count; r++)
        {
            string[] route = routes[r];
            string text = string.Join(" > ", route);
            if (position.Mulligan)
            {
                int index = route.Length == 1 ? Array.IndexOf(position.Keys, route[0]) : -1;
                if (index < 0) failures.Add($"route {r} ({text}): not a legal keep");
                else if (!MulliganHolds(position, position.Legal[index], position.Item))
                    failures.Add($"route {r} ({text}): the keep misses the mulligan goal");
                else ok++;
                continue;
            }
            var (end, stopped, trade) = Execute(position, route);
            if (stopped >= 0) { failures.Add($"route {r} ({text}): step {stopped} is not legal there"); continue; }
            var verdict = new BankVerdict();
            if (GoalAfterRoute(position, end, trade, verdict)) ok++;
            else failures.Add($"route {r} ({text}): executes but the goal does not hold" + (verdict.Notes.Count == 0 ? "" : " (" + string.Join("; ", verdict.Notes) + ")"));
        }
        return (ok, failures);
    }

    // 路线是给定的：每步按键在副本的合法清单里取（TacticalProbe 一样按键，不按下标）；停在第一步走不通的步号上。
    private static (Game End, int StoppedAt, Trade? Trade) Execute(BankPosition position, string[] route)
    {
        Game game = BankPositions.Copy(position.Game);
        Trade? trade = null;
        for (int i = 0; i < route.Length; i++)
        {
            var legal = Runner.Legal(game);
            var task = legal.FirstOrDefault(option => Runner.Key(option, game) == route[i]);
            if (task == null) return (game, i, trade);
            if (TradeOf(task) is Trade struck) trade = struck;
            if (!Runner.Act(game, task)) return (game, i, trade);
        }
        return (game, -1, trade);
    }

    // 路线走完之后目标成不成立：路线是整条线，lethal 默认不再往后找。
    private static bool GoalAfterRoute(BankPosition position, Game end, Trade? trade, BankVerdict verdict)
    {
        var item = position.Item;
        int actor = position.Actor;
        switch (item.Judge)
        {
            case Lethal: return LethalHolds(end, actor, item, verdict, item.Param("continue", false));
            case Survive: return trade.HasValue && Survives(end, trade.Value, actor, item, verdict);
            case Hold:
            {
                var (survived, holds) = ThroughOpponentTurn(end, actor, item, verdict);
                return survived && holds;
            }
            case MustAnswer: return ThroughOpponentTurn(end, actor, item, verdict).Survived;
            case Otk: return !item.Param("lethal", false) || Dead(end, 3 - actor);
            default: return true;
        }
    }

    // 本回合内行动方赢：对手已经死，或（允许续走时）行动方本回合内按预算找得到一条致命线。
    private static bool LethalHolds(Game at, int actor, BankRecord item, BankVerdict verdict, bool allowContinue)
    {
        int other = 3 - actor;
        if (Dead(at, other)) return true;
        if (!allowContinue || at.State != State.RUNNING || at.CurrentPlayer.PlayerId != actor) return false;
        var (found, used, exhausted) = BankLines.Exists(at, actor, game => Dead(game, other), item.Param("attempts", 400), item.Param("depth", 6));
        if (exhausted && !found) verdict.Notes.Add($"the lethal search used its budget ({used} actions)");
        return found;
    }

    // 交换之后：目标没了、攻击者还在场上活着；through_turn 时再结束本回合，对手回合内找不到一条把它打死的线才算站得住。
    private static bool Survives(Game after, Trade trade, int actor, BankRecord item, BankVerdict verdict)
    {
        if (OffBoard(after, trade.Attacker) || !OffBoard(after, trade.Target)) return false;
        if (!item.Param("through_turn", true)) return true;
        Game game = BankPositions.Copy(after);
        if (game.State != State.RUNNING) return !Dead(game, actor);
        if (!BankLines.EndTurn(game, actor)) { verdict.Notes.Add("the actor's turn could not be ended after the trade"); return false; }
        if (game.State != State.RUNNING) return !Dead(game, actor);
        var (found, used, exhausted) = BankLines.Exists(game, 3 - actor, g => OffBoard(g, trade.Attacker), item.Param("attempts", 400), item.Param("depth", 6));
        if (exhausted && !found) verdict.Notes.Add($"the opponent's counter-attack search used its budget ({used} actions)");
        return !found;
    }

    // 过对手的回合：先结束行动方的回合，再在对手回合内找一条打死行动方英雄的线；找不到就是活到了下回合。解牌在不在手里一起读。
    private static (bool Survived, bool Holds) ThroughOpponentTurn(Game after, int actor, BankRecord item, BankVerdict verdict)
    {
        Game game = BankPositions.Copy(after);
        var answers = item.ParamList("answer");
        var hand = BankState.Player(game, actor).HandZone;
        bool holds = answers.All(id => hand.Any(card => card.Card.Id == id));
        if (game.State != State.RUNNING) return (!Dead(game, actor), holds);
        if (game.CurrentPlayer.PlayerId == actor && !BankLines.EndTurn(game, actor))
        {
            verdict.Notes.Add("the actor's turn could not be ended");
            return (false, holds);
        }
        if (game.State != State.RUNNING) return (!Dead(game, actor), holds);
        var (found, used, exhausted) = BankLines.Exists(game, 3 - actor, g => Dead(g, actor), item.Param("attempts", 400), item.Param("depth", 6));
        if (exhausted && !found) verdict.Notes.Add($"the opponent's lethal search used its budget ({used} actions)");
        return (!found, holds);
    }

    // 留牌判据：手牌里每一张（硬币不算）该留的和实际留的一致。
    private static bool MulliganHolds(BankPosition position, PlayerTask chosen, BankRecord item)
    {
        var hand = BankState.Player(position.Game, item.Seat).HandZone.Where(card => !ReplayCapture.IsCoin(card.Card.Id)).ToList();
        var kept = BankLegal.Kept(position.Game, chosen);
        Func<IPlayable, bool> shouldKeep;
        switch (item.Param("mode") ?? "cards")
        {
            case "all": shouldKeep = _ => true; break;
            case "none": shouldKeep = _ => false; break;
            case "cards":
            {
                var want = new HashSet<string>(item.ParamList("cards"), StringComparer.Ordinal);
                shouldKeep = card => want.Contains(card.Card.Id);
                break;
            }
            case "cost_le":
            {
                int max = item.Param("max_cost", 0);
                shouldKeep = card => card.Cost <= max;
                break;
            }
            default: throw new ArgumentException($"mulligan judge: unknown mode '{item.Param("mode")}'", nameof(item));
        }
        // 同名牌可以只留一张，逐张比较才能发现少留的副本。
        return hand.Where(shouldKeep).Select(card => card.Card.Id).OrderBy(id => id, StringComparer.Ordinal).SequenceEqual(kept);
    }
}
