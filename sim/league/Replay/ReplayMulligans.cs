using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using System.Reflection;
using System.Text.RegularExpressions;
using SabberStoneCore.Tasks.PlayerTasks;
using static LeagueSim.ReplayCommon;
using static LeagueSim.ReplayState;
using static LeagueSim.ReplayRetry;

namespace LeagueSim;

internal static class ReplayMulligans
{
    // 换牌重来时最多取走多少个随机数
    private const int MaxMulliganBurns = 255;
    // 手牌清单里没揭晓的牌（null）计数时用的名字
    private const string Unknown = "(unknown)";

    // —— 换牌 ——

    // 一方的换牌：留下哪几张、换牌时牌库顶从上往下依次要抽到哪几张（null = 那一深随便）。
    private sealed class MulliganPlan
    {
        internal int Player;
        internal bool NoRecord;            // 记录里没有这一方 = 全留
        internal bool Inferred;            // 有记录里没记下的抽牌，是从第一步之前的手牌里推出来的
        internal List<string> Keep = new();
        internal List<string> Top = new();
        // 照手牌重推时留牌占的手牌位置（1 起，硬币不在内）。开局手里有同名的两份时，MatchKeepTask 按它挑
        // 留下的是哪一份——实体号的次序和发牌次序相反，按数量挑会挑错副本（换牌对不上实录坐实）。
        internal List<int> KeepSlots = new();
    }

    // 引擎的换牌：每换掉一张，先从牌库顶抽一张补上（补上的牌占被换那张的手牌位置），再把换掉的牌洗回牌库的
    // 随机位置。真实对局里洗回到哪儿日志不记；顶上摆好要抽的牌以后，洗回的牌要是落在还没抽的牌上面，
    // 抽出来的就不是记录里的那张。所以整段换牌连着重来：先按写记录那一局的随机流（k = 0，引擎自己写的
    // 记录这样才分毫不差），不对再取走 k 个随机数重来，取第一条“换完之后的状态和记录第一步之前一样”的流。
    internal static string ReplayMulligan(Game game, ReplayRecord record, ReplayReport report, out Game adopted, Action<ReplayDecision> onDecision = null, bool allowHiddenConflict = false)
    {
        adopted = game;
        string planError = PlanMulligans(game, record, report, out var plans, allowHiddenConflict);
        if (planError != null) return planError;
        StateInfo after = record.StartState;
        string firstError = null;
        for (int k = 0; k <= MaxMulliganBurns; k++)
        {
            Game clone = game.CloneExact();
            BurnRandom(clone, k);
            string error = AnswerMulligans(clone, plans, onDecision);
            if (error == null && after != null)
            {
                // 日志生成的记录里，牌库张数、英雄的血量和护甲取决于整副牌表，这一刻的差随后照记录定下来
                // （AdoptStart），这里不比；引擎自己写的记录都比。
                var diffs = CompareState(clone, after, record.LocalPlayer, report, logRecord: !IsEngineRecord(record),
                    skipHiddenStart: !IsEngineRecord(record));
                // 隐藏换牌已标为失败。首步有独立的法力快照，留给主循环报告并校正，不能因此丢掉整局。
                if (diffs.Count != 0 && !(allowHiddenConflict && report.OpeningFailure != null
                    && record.Steps.Count > 0 && diffs.All(d => d.StartsWith($"p{record.FirstPlayer}.mana_left ", StringComparison.Ordinal))))
                    error = "after the mulligan the engine's state differs from the record's first state: " + string.Join("; ", diffs);
            }
            if (error == null)
            {
                if (k > 0) report.Retries.Add($"mulligan: matched on retry ({k} random draws burned)");
                foreach (var plan in plans)
                    if (plan.Inferred)
                        // 抽牌没记全：少记的是换回去又被抽回来的开局牌，本地玩家的从第一步之前的手牌里读出来，对手的随便。
                        report.Notes.Add($"mulligan of p{plan.Player}: {string.Join(", ", plan.Top.Select(id => id ?? "any"))} on top;"
                            + " the record lists fewer draws than were made (a returned opening card drawn again is left out of the log),"
                            + " the rest was read off the first state's hand or left to whatever is on top");
                adopted = clone;
                AdoptStart(clone, record, report);
                return null;
            }
            if (k == 0) firstError = error;
        }
        return firstError;
    }

    private static string PlanMulligans(Game game, ReplayRecord record, ReplayReport report, out List<MulliganPlan> plans, bool allowHiddenConflict)
    {
        plans = new List<MulliganPlan>();
        foreach (int player in new[] { 2, 1 })       // 引擎里后手先答（Runner.Legal 的次序），照这个次序答
        {
            var controller = Player(game, player);
            if (controller.Choice?.ChoiceType != ChoiceType.MULLIGAN) continue;
            var info = record.MulliganOf(player);
            var plan = new MulliganPlan { Player = player };
            plans.Add(plan);
            if (info == null)
            {
                plan.NoRecord = true;                // 没有记录 = 全留
                continue;
            }
            // 留下的清单里没揭晓的（null）、引擎里没有的卡：引擎手里那张是填充卡（后者开局发牌时占的位），照填充卡留。
            plan.Keep.AddRange((info.Keep ?? new List<string>()).Select(id => id == null || ReplayCapture.CardOf(id) == null
                ? DeckScripting.FillerCard().Id : id));
            var opening = info.Opening;
            // 记录的留牌和第一步之前的手牌对不上（实录坐实：日志里换牌的回答比
            // 换牌的结算先记下来，换掉那张在回答里还是旧牌，烧随机数永远对不上）：看得见的手牌才是一局的实情
            // （负责人定的口径：记录揭晓的状态是权威），照手牌重推留牌和抽牌，记一笔矛盾。
            var hand = record.StartState?.Player(player)?.Hand;
            if (player == record.LocalPlayer && hand != null && hand.All(id => id != null)
                && !PlanMatchesHand(opening, plan.Keep, info, player, record.FirstPlayer, hand))
            {
                ReplanFromHand(opening, hand, plan, record.FirstPlayer, player);
                report?.Notes.Add($"mulligan of p{player}: the record's keep [{string.Join(", ", info.Keep ?? new List<string>())}]"
                    + " contradicts the first state's hand; the plan follows the hand");
                continue;
            }
            int returned = Returned(opening, plan.Keep);
            int slots = returned + (player == record.FirstPlayer ? 1 : 0);   // 先手第一回合开局还抽 1 张
            var listed = (info.Draws ?? new List<DrawEntry>()).Where(draw => draw.Player == player).Select(draw => draw.Card).ToList();
            if (listed.Count > slots)
            {
                string error = $"mulligan of p{player} does not add up: {listed.Count} draws listed but only {slots} cards were drawn";
                if (!allowHiddenConflict || IsEngineRecord(record) || player == record.LocalPlayer
                    || hand == null || hand.Count != opening.Count + 1 || hand.Any(id => id != null)
                    || player != record.FirstPlayer || record.DeckOf(player) != null) return error;
                // 先手对方的手牌全部隐藏，不能假定多列的是哪一次抽牌。保留失败，按未知槽继续诊断。
                report.OpeningFailure = error;
                report.Stage = "mulligan";
                report.FirstMismatchStep = 0;
                report.Details.Add(error);
                report.Notes.Add(error + "; continued with unknown replacements");
                plan.Top.AddRange(Enumerable.Repeat<string>(null, slots));
                continue;
            }
            plan.Top.AddRange(listed);
            if (listed.Count == slots) continue;
            plan.Inferred = true;
            // 记录里的 draws 只记了“不是开局发到的”抽牌：换回去的开局牌要是又被抽回来，日志分不出它和留下的牌，
            // 就没记。本地玩家的手牌看得见：补上的牌占被换那张的手牌位置，第一步之前手牌上那个位置的就是那一次
            // 抽到的牌；先手第一回合抽的那张从手牌里去掉留下的和补上的，剩的正好一张就是它。
            if (player == record.LocalPlayer && hand != null)
            {
                plan.Top.Clear();
                foreach (int position in ReturnedPositions(opening, plan.Keep))
                    plan.Top.Add(position <= hand.Count ? hand[position - 1] : null);
                if (player == record.FirstPlayer)
                {
                    var left = Multiset(hand.Where(id => id != null));
                    foreach (string id in plan.Keep.Concat(plan.Top))
                        if (id != null && left.TryGetValue(id, out int count) && count > 0) left[id] = count - 1;
                    var remaining = left.Where(pair => pair.Value > 0).ToList();
                    plan.Top.Add(remaining.Count == 1 && remaining[0].Value == 1 ? remaining[0].Key : null);
                }
            }
            else
            {
                while (plan.Top.Count < slots) plan.Top.Add(null);   // 对手的牌没揭晓：那一深随便
            }
        }
        return null;
    }

    // 留牌清单套回开局上，推出的手牌，和记录第一步之前的手牌逐格比（推不出的 null 不比）。
    // 换牌补上的牌占被换那张的手牌位置；先手回合 1 的抽牌排在手牌最后。
    private static bool PlanMatchesHand(List<string> opening, List<string> keep, MulliganInfo info, int player, int firstPlayer, List<string> hand)
    {
        int returned = Returned(opening, keep);
        int slots = returned + (player == firstPlayer ? 1 : 0);   // 先手第一回合开局还抽 1 张
        var top = (info.Draws ?? new List<DrawEntry>()).Where(draw => draw.Player == player).Select(draw => draw.Card).ToList();
        while (top.Count < slots) top.Add(null);
        var returnedPositions = new HashSet<int>(ReturnedPositions(opening, keep));
        var implied = new List<string>();
        int drawIndex = 0;
        for (int i = 0; i < opening.Count; i++)
        {
            if (ReplayCapture.IsCoin(opening[i])) { implied.Add(opening[i]); continue; }
            implied.Add(returnedPositions.Contains(i + 1) && drawIndex < top.Count ? top[drawIndex++] : opening[i]);
        }
        if (player == firstPlayer && drawIndex < top.Count) implied.Add(top[drawIndex]);
        for (int i = 0; i < Math.Max(implied.Count, hand.Count); i++)
        {
            string want = i < implied.Count ? implied[i] : null;
            string have = i < hand.Count ? hand[i] : null;
            if (want == null || have == null) continue;
            if (!ReplayCapture.SameCard(want, have)) return false;
        }
        return true;
    }

    // 照第一步之前的手牌重推换牌方案：开局每一格，手上还是原牌的算留（硬币不是牌），换了的位置算换掉，
    // 抽到的就是手上现在的那张；先手回合 1 抽的那张是手里多出来的最后一张（不是正好一张就那一深随便）。
    private static void ReplanFromHand(List<string> opening, List<string> hand, MulliganPlan plan, int firstPlayer, int player)
    {
        plan.Keep.Clear();
        plan.Top.Clear();
        plan.KeepSlots.Clear();
        plan.Inferred = false;
        var left = Multiset(hand.Where(id => id != null && !ReplayCapture.IsCoin(id)));
        for (int i = 0; i < opening.Count && i < hand.Count; i++)
        {
            if (ReplayCapture.IsCoin(opening[i])) continue;
            if (ReplayCapture.SameCard(hand[i], opening[i])) { plan.Keep.Add(opening[i]); plan.KeepSlots.Add(i + 1); }
            else plan.Top.Add(hand[i]);
        }
        if (player == firstPlayer)
        {
            foreach (string id in plan.Keep.Concat(plan.Top))
                if (id != null && left.TryGetValue(id, out int count) && count > 0) left[id] = count - 1;
            var remaining = left.Where(pair => pair.Value > 0).ToList();
            plan.Top.Add(remaining.Count == 1 && remaining[0].Value == 1 ? remaining[0].Key : null);
        }
    }

    // 开局手牌里被换掉的是第几张（1 起）：开局发到的牌去掉留下的那几张，剩下的位置。没揭晓的牌（null）也是
    // 一张牌：留下的清单里的 null 留下一张没揭晓的，其余没揭晓的都算换掉了。
    private static IEnumerable<int> ReturnedPositions(List<string> opening, List<string> keep)
    {
        var pool = Multiset(opening.Where(id => !ReplayCapture.IsCoin(id)).Select(id => id ?? Unknown));
        foreach (string id in keep)
        {
            string key = id ?? Unknown;
            if (pool.TryGetValue(key, out int count) && count > 0) pool[key] = count - 1;
        }
        for (int i = 0; i < opening.Count; i++)
        {
            string id = opening[i];
            if (ReplayCapture.IsCoin(id)) continue;
            string key = id ?? Unknown;
            if (pool.TryGetValue(key, out int count) && count > 0)
            {
                pool[key] = count - 1;
                yield return i + 1;
            }
        }
    }

    private static int Returned(List<string> opening, List<string> keep) => ReturnedPositions(opening, keep).Count();

    private static string AnswerMulligans(Game game, IReadOnlyList<MulliganPlan> plans, Action<ReplayDecision> onDecision = null)
    {
        foreach (var plan in plans)
        {
            var legal = Runner.Legal(game);
            var keepTask = legal.OfType<ChooseTask>()
                .FirstOrDefault(t => t.Controller.Choice?.ChoiceType == ChoiceType.MULLIGAN);
            if (keepTask == null) return $"the engine did not ask p{plan.Player} for a mulligan";
            var offers = legal.OfType<ChooseTask>().Where(t => t.Controller == keepTask.Controller).ToList();
            string error = DeckScripting.ScriptTop(game, keepTask.Controller, plan.Top, new HashSet<int>());
            if (error != null) return $"cannot replay mulligan of p{plan.Player}: {error}";
            ChooseTask chosen = plan.NoRecord
                ? offers.OrderByDescending(t => t.Choices.Count).First()   // 没有记录 = 全留
                : MatchKeepTask(game, offers, plan.Keep, plan.KeepSlots);
            if (chosen == null)
                return $"cannot replay mulligan of p{plan.Player}: keep [{string.Join(", ", plan.Keep)}] is not among the engine's keep choices";
            // 采样钩子：只取记录里真有的换牌决定（NoRecord 是默认全留，不是负责人做过的决定）。
            // 同普通步一条语义：决定带局面快照、Act 成功之后才发——引擎拒绝了就不留样。
            ReplayDecision decision = onDecision == null || plan.NoRecord ? null
                : new ReplayDecision(game.CloneExact(), plan.Player, chosen, offers, true, null, -1);
            if (!Runner.Act(game, chosen)) return "the engine rejected the mulligan answer";
            if (decision != null) onDecision(decision);
        }
        return null;
    }

    private static ChooseTask MatchKeepTask(Game game, List<ChooseTask> offers, List<string> keep, List<int> keepSlots)
    {
        string Sort(List<string> ids) => ids == null ? "" : string.Join("|", ids
            .Where(id => !ReplayCapture.IsCoin(id))
            .OrderBy(id => id, StringComparer.Ordinal));
        string wanted = Sort(keep);
        var matching = offers.Where(task => Sort(task.Choices.Select(id => game.IdEntityDic[id].Card.Id).ToList()) == wanted)
            .ToList();
        if (matching.Count > 1 && keepSlots != null && keepSlots.Count > 0)
        {
            // 同一批非硬币留牌对上好几个选项（开局手里有同名的两份）：真实对局留的是记录那些手牌位置上的
            // 实体。Game 建开局时把牌表倒过来建实体（Model/Game.cs），实体号的次序和发牌次序相反——按数量
            // 挑会挑错副本，换掉的格子就错（实录坐实：留第 1 格的
            // VAC_460、换第 4 格，按数量挑成了留第 4 格）。留下的实体正好占着记录那些手牌位置的优先；
            // 没有正好对上的（位置推不出）照旧按数量挑。
            bool PositionsMatch(ChooseTask task) => task.Choices
                .Select(id => game.IdEntityDic[id])
                .Where(e => e.Zone?.Type == Zone.HAND && !ReplayCapture.IsCoin(e.Card.Id))
                .Select(e => e.ZonePosition + 1)
                .OrderBy(p => p)
                .SequenceEqual(keepSlots.OrderBy(p => p));
            var positioned = matching.Where(PositionsMatch).ToList();
            if (positioned.Count > 0) return positioned.OrderByDescending(task => task.Choices.Count).First();
        }
        // 硬币不进记录的留牌清单（记录方剥掉它）：同一批非硬币留牌对上「带硬币」和「不带」两个选项，
        // 两个走出来的局面一样，采样的留牌掩码不一样——取带硬币的那个大的（和上面 NoRecord 全留一个倾向）。
        return matching.OrderByDescending(task => task.Choices.Count).FirstOrDefault();
    }

    // 开局的隐藏信息照日志生成的记录第一步之前的状态定。记录里没有牌表：对手的牌库全是填充卡，本地玩家没揭晓过的
    // 牌也是。牌库有多少张、英雄开局多少血、多少护甲，取决于整副牌表（比如里面有 REV_018 就是 40 张牌、40 点血），
    // 引擎推不出来，只能照记录摆成一样；之后每一步里牌库、血量的增减才是引擎自己的事。
    // 引擎自己写的记录不走这一步：它的开局重演得出来，差了就是对不上（LeagueReplayProof 弄坏第一步的血量来验这一点）。
    private static void AdoptStart(Game game, ReplayRecord record, ReplayReport report)
    {
        var after = record.StartState;
        if (after == null || IsEngineRecord(record)) return;
        foreach (int player in new[] { 1, 2 })
        {
            var controller = Player(game, player);
            var expected = after.Player(player);
            if (expected == null) continue;
            if (controller.DeckZone.Count != expected.Deck)
            {
                int had = controller.DeckZone.Count;
                if (DeckScripting.Resize(game, controller, expected.Deck))
                    report.Notes.Add($"p{player}: deck sized to {expected.Deck} cards as the record's first state says (the engine had {had}; the record has no deck list)");
            }
            var hero = controller.Hero;
            if (expected.Hero != null && hero.Health != expected.Hero.Health)
            {
                int had = hero.Health;
                hero.BaseHealth += expected.Hero.Health - had;
                report.Notes.Add($"p{player}: hero health set to {expected.Hero.Health} as the record's first state says (the engine had {had})");
            }
            if (expected.Hero != null && hero.Armor != expected.Hero.Armor)
            {
                int had = hero.Armor;
                hero.Armor = expected.Hero.Armor;
                report.Notes.Add($"p{player}: hero armor set to {expected.Hero.Armor} as the record's first state says (the engine had {had})");
            }
        }
    }
}
