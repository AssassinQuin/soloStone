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
using static LeagueSim.ReplayRetry;

namespace LeagueSim;

internal static class ReplayMatch
{
    // —— E5：合法动作清单（发现，不算对不上） ——

    internal static void CompareLegal(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        var step = record.Steps[s];
        if (step.Legal == null || step.Kind is not ("option" or "end_turn") || step.Actor != record.LocalPlayer) return;
        // 英雄和英雄技能只按类型比（记录里可能是皮肤的 ID）；幸运币的几种 ID 算同一张。
        string Normalize(string[] entry) => entry == null || entry.Length < 1 ? ""
            : entry[0] is "HERO" or "HERO_POWER" ? entry[0]
            : $"{entry[0]} {(entry.Length > 1 && entry[1] != null ? ReplayCapture.EngineId(entry[1]) : "-")}";
        var want = step.Legal.Select(Normalize).OrderBy(id => id, StringComparer.Ordinal).ToList();
        // 日志按来源列选项，目标和站位是子选项。引擎录制则每个完整任务占一行。
        var tasks = Runner.Legal(game);
        var have = ReplayCapture.LegalSignature(IsEngineRecord(record) ? tasks
            : tasks.DistinctBy(t => (t.PlayerTaskType, t.Source?.Id)).ToList()).Select(Normalize).OrderBy(id => id, StringComparer.Ordinal).ToList();
        // 同名卡有多份时仍需逐份抵消。
        var engineOnly = new List<string>();
        var recordOnly = new List<string>();
        int i = 0, j = 0;
        while (i < have.Count || j < want.Count)
        {
            int order = i == have.Count ? 1 : j == want.Count ? -1 : string.CompareOrdinal(have[i], want[j]);
            if (order < 0) engineOnly.Add(have[i++]);
            else if (order > 0) recordOnly.Add(want[j++]);
            else { i++; j++; }
        }
        if (engineOnly.Count == 0 && recordOnly.Count == 0) return;
        report.LegalFindings.Add($"step {s + 1}: legal actions differ: engine has [{string.Join(", ", engineOnly)}]"
            + $" not in the record; record has [{string.Join(", ", recordOnly)}] the engine does not offer");
    }

    // —— E3：把记录里的一步对到引擎的合法决定 ——

    internal static string FindTask(Game game, IReadOnlyList<PlayerTask> legal, ReplayRecord record, int s,
        out PlayerTask found, out int? adoptEntity, out string adoptWant, int altAnswer)
    {
        found = null;
        adoptEntity = null;
        adoptWant = null;
        var step = record.Steps[s];
        int number = s + 1;
        switch (step.Kind)
        {
            case "end_turn":
            {
                int current = NumberOf(game, game.CurrentPlayer);
                if (current != step.Actor)
                    return $"cannot replay step {number} (turn {step.Turn}): it is p{current}'s turn in the engine";
                found = legal.OfType<EndTurnTask>().FirstOrDefault(t => NumberOf(game, t.Controller) == step.Actor);
                if (found == null)
                    return $"cannot replay step {number} (turn {step.Turn}): p{step.Actor} cannot end the turn now; legal were: {DescribeLegal(game, legal)}";
                return null;
            }
            case "choice":
            {
                // 挂着的选择有两种：GENERAL（发现、样本）和 TARGET（效果接着问目标），都按同一份记录答。
                string error = FindPick(game, legal, record, s, out found, out adoptEntity, out adoptWant, altAnswer);
                return error == null ? null : $"cannot replay step {number} (turn {step.Turn}): {error}";
            }
            default:
                return MatchAction(game, legal, record, s, out found);
        }
    }

    // 在挂着的选择里找记录选中的那一张：pick 是选中的牌的卡牌 ID，没揭晓（null）时随便哪一张都行。
    // 在 ExecuteStep 传进来的同一份 legal 里找：选项任务每次 Runner.Legal 都新造，再生成一遍就换成
    // 另一批实例了，答案要和摆观察用的那份合法清单是同一批（采样按引用在里面找位次）。
    // 点名的牌不在选项里而引擎有这张卡：照占位的那份答（adoptEntity 把答掉的那张实体号带给 ExecuteStep，
    // 答完换成点名的牌）；引擎没有这张卡才照旧报——那是真对不上。
    internal static bool BronzeReplacedCard(ReplayRecord record, int s)
    {
        if (IsEngineRecord(record) || s < 1 || s + 1 >= record.Steps.Count) return false;
        var power = record.Steps[s - 1];
        var step = record.Steps[s];
        var after = record.Steps[s + 1];
        int actor = step.Actor;
        if (actor != record.LocalPlayer || step.Kind != "choice" || step.Choice != "GENERAL"
            || power.Source is not { Kind: "HERO_POWER", Card: "END_000p" } || power.Kind != "option"
            || power.Actor != actor || after.Actor != actor || power.Turn != step.Turn || after.Turn != step.Turn
            || step.PickedCard is "TIME_000ta" or "TIME_000tb" || step.DrawsOf(actor).Any()) return false;
        var before = power.State?.Player(actor)?.Hand;
        var shown = step.State?.Player(actor)?.Hand;
        var final = after.State?.Player(actor)?.Hand;
        return before != null && shown != null && final != null && shown.Count == before.Count + 1
            && final.Count == shown.Count && !before.Any(string.IsNullOrEmpty)
            && before.SequenceEqual(shown.Take(before.Count)) && before.SequenceEqual(final.Take(before.Count))
            && ReplayCapture.CardOf(shown[^1])?.Type == CardType.MINION
            && ReplayCapture.CardOf(final[^1])?.Type == CardType.MINION
            && !ReplayCapture.SameCard(shown[^1], final[^1]);
    }

    private static string FindPick(Game game, IReadOnlyList<PlayerTask> legal, ReplayRecord record, int s,
        out PlayerTask found, out int? adoptEntity, out string adoptWant, int altAnswer)
    {
        found = null;
        adoptEntity = null;
        adoptWant = null;
        var step = record.Steps[s];
        var offers = legal.OfType<ChooseTask>()
            .Where(t => t.Controller.Choice?.ChoiceType is ChoiceType.GENERAL or ChoiceType.TARGET)
            .Where(t => NumberOf(game, t.Controller) == step.Actor).ToList();
        if (offers.Count == 0)
            return $"no choice is pending for p{step.Actor} in the engine";
        string want = step.PickedCard;
        string CardOf(ChooseTask offer) => offer.Choices.Count != 0 && game.IdEntityDic.ContainsKey(offer.Choices[0])
            ? game.IdEntityDic[offer.Choices[0]].Card.Id : "?";
        if (offers[0].Controller.Choice?.ChoiceAction == ChoiceAction.REWIND)
        {
            string button = BronzeReplacedCard(record, s) ? "TIME_000tb" : want;
            found = offers.FirstOrDefault(o => CardOf(o) == button);
            return found != null ? null : $"pick {want ?? "unknown"} is not among the engine's offers [{string.Join(", ", offers.Select(CardOf))}] (rewind)";
        }
        if (want == null)
        {
            // 记录有选择步骤但没揭晓答案时，允许撤销重走验证另一项。
            int index = IsEngineRecord(record) ? 0 : Math.Min(altAnswer, offers.Count - 1);
            found = offers[index];
            return null;
        }
        found = offers.FirstOrDefault(offer => ReplayCapture.SameCard(CardOf(offer), want));
        if (found != null && MapSecondPick(record, s) is string second
            && !offers.Any(o => ReplayCapture.SameCard(CardOf(o), second)))
            return $"the subsequent deck pick {second} is missing from the map offers [{string.Join(", ", offers.Select(CardOf))}]";
        if (found != null) return null;
        if (step.Choice == "TARGET" && offers.Any(o => o.Choices.Count != 0
            && game.IdEntityDic.TryGetValue(o.Choices[0], out var entity) && entity.Zone?.Type == Zone.PLAY))
            return $"target {want} is not among the board entities [{string.Join(", ", offers.Select(CardOf))}]";
        // 从牌库里挑走的（DeckPick）：不换——效果读的是牌库内容，占位牌库喂不出过滤的候选，后面的选择
        // 就开不出来。照旧报出去，重试的路上补种进牌库重做（TryRetry 的 plant）。
        var deckPick = DeckPick(record, s);
        if (deckPick.HasValue && ReplayCapture.SameCard(deckPick.Value.Card, want))
            return $"pick {want} is not among the engine's offers [{string.Join(", ", offers.Select(CardOf))}]"
                + " (the record draws it out of the deck; it is planted into the deck and this step is redone)";
        if (ReplayCapture.CardOf(want) == null)
            return $"pick {want} is not among the engine's offers [{string.Join(", ", offers.Select(CardOf))}]"
                + " and the engine does not have this card";
        found = PickOfferAt(game, offers, null) ?? offers[0];
        var chosen = found as ChooseTask;
        adoptEntity = chosen != null && chosen.Choices.Count != 0 ? chosen.Choices[0] : 0;
        adoptWant = want;
        return null;
    }

    // 记录点的手牌位置上的那一份选项（选自己手牌的选择，pos 是 1 起）；没有就 null。
    internal static ChooseTask PickOfferAt(Game game, List<ChooseTask> offers, int? pos)
    {
        if (!pos.HasValue || pos.Value <= 0) return null;
        foreach (var offer in offers)
            if (offer.Choices.Count != 0 && game.IdEntityDic.TryGetValue(offer.Choices[0], out var entity)
                && entity.ZonePosition + 1 == pos.Value)
                return offer;
        return null;
    }

    // option（本地玩家的选项）和 block（对手在顶层发起的动作块）都按来源对。
    private static string MatchAction(Game game, IReadOnlyList<PlayerTask> legal, ReplayRecord record, int s, out PlayerTask found)
    {
        found = null;
        var step = record.Steps[s];
        int number = s + 1;
        var src = step.Source;
        if (src == null) return $"cannot replay step {number}: the step has no source";
        var actor = Player(game, step.Actor);
        if (HasPendingChoice(game))
            return $"cannot replay step {number} (turn {step.Turn}): a choice is still pending in the engine but the record's step"
                + $" is not a choice; legal were: {DescribeLegal(game, legal)}";
        int current = NumberOf(game, game.CurrentPlayer);
        if (current != step.Actor)
            return $"cannot replay step {number} (turn {step.Turn}): it is p{current}'s turn in the engine";
        if (src.Card == null)
            return $"cannot replay step {number} (turn {step.Turn}): the record does not name the card p{step.Actor} acts with"
                + " (it was never revealed in the log)";

        string targetError = ResolveTarget(game, step, out var target);
        if (targetError != null) return $"cannot replay step {number} (turn {step.Turn}): {targetError}";
        bool wantsTarget = step.Target != null;

        if (src.Kind == "HERO" && src.Zone != "HAND")
        {
            // 英雄攻击：HeroAttackTask 没有来源实体，攻的就是行动方的英雄。
            var attacks = legal.OfType<HeroAttackTask>().Where(t => t.Controller == actor).ToList();
            found = attacks.FirstOrDefault(t => t.ActionTarget == target)
                ?? (wantsTarget ? null : attacks.FirstOrDefault());
            return found == null ? NoMatch(game, legal, step, number) : null;
        }
        if (src.Kind == "HERO_POWER")
        {
            // 英雄技能只按玩家认（皮肤记录里的技能 ID 和引擎的不同）；目标用来挑。
            var powers = legal.OfType<HeroPowerTask>().Where(t => t.Controller == actor).ToList();
            found = powers.FirstOrDefault(t => t.ActionTarget == target)
                ?? (wantsTarget ? null : powers.FirstOrDefault());
            return found == null ? NoMatch(game, legal, step, number) : null;
        }
        if (src.Kind == "STARSHIP")
        {
            // 发射星舰：等待发射的船不建实体，记录里是造出来的 STARSHIP 来源（RecordedGame.SourceRef）；按玩家认，
            // 船的卡牌 ID 用来挑（哪一艘只看主人的职业，正常只有一种）。
            var launches = legal.OfType<LaunchStarshipTask>().Where(t => t.Controller == actor).ToList();
            found = launches.FirstOrDefault(t => step.PickedCard != null && ReplayCapture.SameCard(t.Ship.Id, step.PickedCard))
                ?? launches.FirstOrDefault();
            return found == null ? NoMatch(game, legal, step, number) : null;
        }
        if (src.Zone == "HAND")
        {
            // 出手牌（引擎把少数手牌当“激活”给，比如 BE_017 这类：来源对上就行）。
            var same = legal.Where(t => t.Controller == actor && t.Source != null && t.Source.Zone != null
                && t.Source.Zone.Type == Zone.HAND && ReplayCapture.SameCard(t.Source.Card.Id, src.Card));
            // 没有动作块的是交易（日志里是 DECK_ACTION 块，目标就是它自己）这类不出牌的动作：先认交易、备战、手牌动作（熔锻），
            // 认不到再当出牌（对局在选项发出后同一刻结束，那一下没有块、也没结算，见 UnresolvedLastOption）。
            // 同名的好几张：先认记录说的手牌位置上的那一张（本地方的手牌次序日志里是确切的，打了另一张，之后的手牌次序就对不上）。
            IOrderedEnumerable<PlayerTask> ordered = step.Block == null
                ? same.OrderByDescending(t => src.Pos >= 1 && t.Source.ZonePosition + 1 == src.Pos)
                    .ThenByDescending(t => t is TradeCardTask).ThenByDescending(t => t is PrepareCardTask).ThenByDescending(t => t is HandActionTask).ThenByDescending(t => t is PlayCardTask)
                : same.OrderByDescending(t => src.Pos >= 1 && t.Source.ZonePosition + 1 == src.Pos).ThenByDescending(t => t is PlayCardTask);
            int? zonePosition = PlayedZonePosition(record, s);
            found = ordered
                .ThenByDescending(t => wantsTarget && t.ActionTarget == target)
                .ThenByDescending(t => t is PlayCardTask play && play.Source is (Minion or BoardObject)
                    && zonePosition is int position && play.ZonePosition == position)
                .FirstOrDefault();
            // 目标是自己手里的一张牌：引擎不在打出的时候指它，打出之后开一个选择来问（Actions/DecisionBattlecry.cs 那一类）。
            // 引擎给得出带目标的打法就用它；给不出就认不带目标的那种，那张牌在 ExecuteStep 里答选择时给出。
            // 抉择打出（CFM_308 这类）：branch 是选中的分支牌（SendOption 的 selectedSubOption），同一张牌
            // 的打出任务按分支各有一份：PlayCardTask.ChooseOne 是分支下标（1 起），对应源实体
            // ChooseOnePlayables[ChooseOne - 1]，不是实体号（2026-12-20 新对局 19_10_50_36-05：CFM_308
            // 选了 CFM_308b 恢复法力，旧代码拿下标去查实体号，落回第一支拿了 10 甲）。分支对得上就照它认；
            // 对不上（branch 不是这张牌的哪一支）就不动，照旧走上面的排序和后面的兜底。
            if (step.Branch != null && ReplayCapture.CardOf(src.Card)?.ChooseOne == true)
            {
                var byBranch = legal.OfType<PlayCardTask>()
                    .Where(t => t.Controller == actor && t.Source != null && ReplayCapture.SameCard(t.Source.Card.Id, src.Card)
                        && t.ChooseOne != 0 && t.Source.ChooseOnePlayables != null
                        && t.ChooseOne <= t.Source.ChooseOnePlayables.Length
                        && ReplayCapture.SameCard(t.Source.ChooseOnePlayables[t.ChooseOne - 1].Card.Id, step.Branch))
                    .ToList();
                var picked = byBranch.FirstOrDefault(t => t.ActionTarget == target) ?? byBranch.FirstOrDefault();
                if (picked != null && (!wantsTarget || picked.ActionTarget == target || picked.ActionTarget == null))
                {
                    found = picked;
                    if (picked.ActionTarget == null) wantsTarget = false;
                }
            }
            if ((found == null || wantsTarget && found.ActionTarget != target) && TargetsOwnHand(step))
            {
                wantsTarget = false;
                found = ordered
                    .ThenByDescending(t => t is PlayCardTask play && play.Source is (Minion or BoardObject)
                        && zonePosition is int position && play.ZonePosition == position)
                    .FirstOrDefault();
            }
            if (found == null || wantsTarget && found.ActionTarget != target) return NoMatch(game, legal, step, number);
            return null;
        }
        if (src.Zone == "PLAY" && src.Kind is "MINION" or "LOCATION")
        {
            var source = BoardAt(actor, src.Pos);
            if (source == null || !ReplayCapture.SameCard(source.Card.Id, src.Card))
                source = actor.BoardZone.Slots.FirstOrDefault(card => ReplayCapture.SameCard(card.Card.Id, src.Card));
            if (source == null)
                return $"cannot replay step {number} (turn {step.Turn}): p{step.Actor} has no {src.Kind} {src.Card} on the board";
            var sameSource = legal.Where(t => t.Controller == actor && t.Source == source).ToList();
            found = sameSource
                // 有目标就是攻击，没有目标才是它自己的激活（古神、地标那类）。泰坦的 pick 说的是哪个技能，
                // 排在最前；日志把技能号记在 branch 上（pick 是空的），两处都看。
                .OrderByDescending(t => wantsTarget ? t.ActionTarget == target : t is not MinionAttackTask)
                .ThenByDescending(t => t is TitanTask titanUse && (step.PickedCard ?? step.Branch) != null
                    && ReplayCapture.SameCard(titanUse.Ability.Id, step.PickedCard ?? step.Branch))
                .FirstOrDefault();
            if (found == null || wantsTarget && found.ActionTarget != target)
            {
                // 分支激活（BE_017 这类）：记录带 branch 和目标，目标其实是激活打开的选择要问的，不是动作
                // 自己的（引擎的激活任务不带目标，照记录的目标找就报 cannot replay）。来源上认得到不带目标
                // 的激活任务就用它，不再要目标——目标由 ExecuteStep 的分支轮答。
                // 不带 branch 的激活也一样（古神在场上、BE_017/BE_013 开 GENERAL 选择那类）：记录把选择
                // 第二轮选中的目标写在了激活步上，branch 是空的。同源的合法任务里没有攻击、只有这种不带
                // 目标的激活（ACTIVATE）时直接认它；有攻击在就照旧——那时目标对不上是真差异，要大声报。
                var activation = sameSource.FirstOrDefault(t => t is not MinionAttackTask && t.ActionTarget == null);
                bool activationOnly = activation != null && !sameSource.Any(t => t is MinionAttackTask)
                    && activation is (ActivateLocationTask or ActivateOldGodTask);
                if (activation != null && (step.Branch != null || activationOnly))
                {
                    found = activation;
                    wantsTarget = false;
                }
            }
            if (found == null || wantsTarget && found.ActionTarget != target) return NoMatch(game, legal, step, number);
            return null;
        }
        // 别的来源（墓地里、牌库里的牌发起的动作）：只按卡牌 ID 对。
        found = legal.FirstOrDefault(t => t.Controller == actor && t.Source != null && ReplayCapture.SameCard(t.Source.Card.Id, src.Card));
        return found == null ? NoMatch(game, legal, step, number) : null;
    }

    private static string NoMatch(Game game, IReadOnlyList<PlayerTask> legal, StepInfo step, int number)
    {
        string verb = step.Source?.Zone == "HAND" ? "plays"
            : step.Source?.Kind is "MINION" or "HERO" ? "attacks"
            : step.Source?.Kind == "HERO_POWER" ? "uses"
            : step.Source?.Kind == "LOCATION" ? "activates" : "acts with";
        string target = step.Target == null ? "-" : $"p{step.Target.Player} {step.Target.Card ?? step.Target.Kind}";
        return $"cannot replay step {number} (turn {step.Turn}): p{step.Actor} {verb} {step.Source?.Card ?? "-"} -> {target};"
            + $" legal were: {DescribeLegal(game, legal)}";
    }

    internal static string DescribeLegal(Game game, IReadOnlyList<PlayerTask> legal)
    {
        var items = legal.Select(t => ReplayCapture.DescribeTask(t, game)).ToList();
        return "[" + string.Join("; ", items.Take(20)) + (items.Count > 20 ? "; ..." : "") + "]";
    }

    /// <summary>匿名记录没有落位时，只从原顺序不变且唯一合格宿主攻血同时上升的战场推断磁力位置。</summary>
    internal static int? MagneticPosition(ReplayRecord record, int s)
    {
        var step = record.Steps[s];
        if (step.Position.HasValue || step.Source?.Zone != "HAND" || step.Source.Card == null
            || ReplayCapture.CardOf(step.Source.Card)?.Modular != true || IsEngineRecord(record)) return null;
        var before = step.State?.Player(step.Actor)?.Board;
        var state = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
        var after = state?.Player(step.Actor)?.Board;
        if (before == null || after == null || before.Count != after.Count || state.Turn != step.Turn) return null;
        int? found = null;
        for (int i = 0; i < before.Count; i++)
        {
            var old = before[i];
            var current = after[i];
            if (old.Card != current.Card || old.Kind != current.Kind) return null;
            if (old.Attack == current.Attack && old.Health == current.Health) continue;
            if (found.HasValue || old.Kind != "MINION" || old.Card == null || current.Attack <= old.Attack
                || current.Health <= old.Health || !MagneticRules.Accepts(ReplayCapture.CardOf(step.Source.Card), ReplayCapture.CardOf(old.Card))) return null;
            found = i;
        }
        return found;
    }

    // 摆的位置：记录的 position 是客户端的 selectedPosition，战场从左数第几个（1 起），引擎的 ZonePosition 从 0 数。
    // 对手打出随从、地标时日志没有这一项：看这一步之后的战场。它插在原来的随从之间，原来的随从次序不变、只是
    // 往后挪。之后的战场只多它一张时，去掉它正好是之前的战场，去掉的那一位就是；多出来好几张时（战吼召唤的排在
    // 它后面），它在从左往右第一个和原来不一样的位置上，扣掉它和后面召唤出来的，剩下的和原来一样。
    // 两种都认不出来就不管（引擎按默认位置摆），对不上就报。
    /// <summary>优先采用记录落位，同名插入有歧义时优先保留旧随从的攻击状态和攻血。</summary>
    internal static int? PlayedZonePosition(ReplayRecord record, int s)
    {
        var step = record.Steps[s];
        if (step.Source == null || step.Source.Card == null) return null;
        if (step.Position is int position) return position > 0 ? position - 1 : null;
        var before = step.State?.Player(step.Actor)?.Board;
        var after = (s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final)?.Player(step.Actor)?.Board;
        if (before == null || after == null || after.Count <= before.Count) return null;
        bool Same(MinionState left, MinionState right) =>
            ReplayCapture.SameCard(left.Card, right.Card) && left.Kind == right.Kind;
        bool IsThePlayed(MinionState minion) =>
            ReplayCapture.SameCard(minion.Card, step.Source.Card) && minion.Kind == step.Source.Kind;
        if (after.Count == before.Count + 1)
        {
            int? first = null, sameReadiness = null;
            var nextState = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
            bool sameTurn = nextState?.Turn == step.Turn && !IsEngineRecord(record);
            for (int i = 0; i < after.Count; i++)
            {
                if (!IsThePlayed(after[i])) continue;
                bool same = true, unchanged = true, sameBody = true;
                for (int j = 0; j < after.Count && same; j++)
                {
                    if (j == i) continue;
                    int rest = j < i ? j : j - 1;
                    same = Same(after[j], before[rest]);
                    if (!IsThePlayed(after[j])) continue;
                    if (after[j].Exhausted != before[rest].Exhausted) unchanged = false;
                    if (after[j].Attack != before[rest].Attack || after[j].Health != before[rest].Health) sameBody = false;
                }
                if (!same) continue;
                first ??= i;
                if (!sameTurn) return i;
                if (!unchanged) continue;
                // 两只突袭随从都可出手时，用未变化的攻血识别旧随从，保留其攻击英雄的资格。
                sameReadiness ??= i;
                if (sameBody) return i;
            }
            if (first.HasValue) return sameReadiness ?? first;
        }
        int extra = after.Count - before.Count - 1;
        for (int i = 0; i <= before.Count; i++)
        {
            if (i < before.Count && Same(after[i], before[i])) continue;
            if (!IsThePlayed(after[i])) return null;
            for (int j = i; j < before.Count; j++)
                if (!Same(after[j + 1 + extra], before[j])) return null;
            return i;
        }
        return null;
    }

    // 目标参照落到引擎实体：kind HERO 就是那方的英雄（卡牌 ID 忽略，皮肤）；PLAY 上的 MINION/LOCATION
    // 是那方战场第 pos 个；HAND 是那方手牌第 pos 张；SECRET 是那方第 pos 个奥秘。记录给出非 null 的卡牌 ID 时
    // 必须对得上：那个位置上的不是它，就按卡牌 ID 再找一次（日志不记对手手牌里的位置变动，位置可能是旧的）。
    private static string ResolveTarget(Game game, StepInfo step, out IPlayable target)
    {
        target = null;
        var t = step.Target;
        if (t == null) return null;
        var player = t.Player is int owner ? Player(game, owner) : Player(game, step.Actor);
        IPlayable entity;
        if (t.Kind == "HERO") entity = player.Hero;
        else if (t.Zone == "HAND") entity = t.Pos >= 1 && t.Pos <= player.HandZone.Count ? player.HandZone[t.Pos - 1] : null;
        else if (t.Zone == "PLAY") entity = t.Pos >= 1 && t.Pos <= player.BoardZone.Slots.Count ? player.BoardZone.Slots[t.Pos - 1] : null;
        else if (t.Zone == "SECRET") entity = player.SecretZone.FirstOrDefault(secret => secret.ZonePosition + 1 == t.Pos);
        else entity = null;
        if (entity != null && t.Card != null && t.Kind != "HERO" && !ReplayCapture.SameCard(entity.Card.Id, t.Card))
        {
            IPlayable byCard = t.Zone == "HAND"
                ? player.HandZone.FirstOrDefault(card => ReplayCapture.SameCard(card.Card.Id, t.Card))
                : t.Zone == "PLAY" ? player.BoardZone.Slots.FirstOrDefault(card => ReplayCapture.SameCard(card.Card.Id, t.Card)) : null;
            if (byCard == null)
                return $"the record's target does not match the engine (engine {entity.Card.Id} vs record {t.Card} at p{t.Player} {t.Zone}/{t.Kind}@{t.Pos})";
            entity = byCard;
        }
        if (entity == null)
            return $"the record points at a target the engine does not have (p{t.Player} {t.Zone}/{t.Kind}@{t.Pos} {t.Card ?? ""})";
        target = entity;
        return null;
    }

    private static IPlayable BoardAt(Controller player, int pos)
    {
        var slots = player.BoardZone.Slots;
        return pos >= 1 && pos <= slots.Count ? slots[pos - 1] : null;
    }
}
