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
using System.Text.Json;
using System.Text.RegularExpressions;
using SabberStoneCore.Tasks.PlayerTasks;
using static LeagueSim.ReplayCommon;
using static LeagueSim.ReplayState;
using static LeagueSim.ReplayRetry;
using static LeagueSim.ReplayMatch;
using static LeagueSim.ReplaySubstitute;

namespace LeagueSim;

internal static class ReplayExecute
{
    /// <summary>只有能从发现后的手牌末格连续追踪到打出，且新随从的圣盾和风怒唯一标识赠礼时才恢复。</summary>
    internal static bool HasShieldGiftEvidence(ReplayRecord record, int s)
    {
        var start = record.Steps[s];
        int actor = start.Actor;
        if (start.Source is not { Zone: "HAND", Card: "EDR_856" } || IsEngineRecord(record)
            || record.Decks != null || actor == record.LocalPlayer || start.Block != "PLAY"
            || start.PickedCard != "TID_714" || s + 1 >= record.Steps.Count
            || !start.DrawsOf(actor).Select(d => d.Card).SequenceEqual(new[] { start.PickedCard })) return false;
        var held = record.Steps[s + 1].State?.Player(actor);
        if (held?.Hand == null || held.Hand.Count == 0 || start.State?.Player(actor)?.Deck != held.Deck + 1) return false;
        int pos = held.Hand.Count;
        for (int i = s + 1; i + 1 < record.Steps.Count; i++)
        {
            var step = record.Steps[i];
            var before = step.State?.Player(actor);
            var after = record.Steps[i + 1].State?.Player(actor);
            if (before?.Hand == null || after?.Hand == null || before.Hand.Count < pos
                || before.Hand[pos - 1] is { } named && named != start.PickedCard) return false;
            int played = 0;
            if (step.Actor == actor && step.Source?.Zone == "HAND")
            {
                if (step.Block != "PLAY" || step.Source.Pos <= 0) return false;
                if (step.Source.Pos == pos)
                    return step.Source.Card == start.PickedCard && step.Source.Kind == "MINION"
                        && before.Board != null && after.Board?.Count == before.Board.Count + 1
                        && before.Board.All(m => m.Card != start.PickedCard)
                        && after.Board.Count(m => m.Card == start.PickedCard) == 1
                        && after.Board.Any(m => m.Card == start.PickedCard && m.Attack == 3 && m.Health == 5
                            && m.Shield && m.Windfury);
                if (step.Source.Pos < pos) pos--;
                played = 1;
            }
            int drawn = step.DrawsOf(actor).Count();
            if (after.Hand.Count != before.Hand.Count - played + drawn || after.Deck != before.Deck - drawn) return false;
        }
        return false;
    }

    private static void RetryShieldGift(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        var step = record.Steps[s];
        var next = record.Steps[s + 1].State;
        for (int burn = 0; burn < 64; burn++)
        {
            var trial = game.CloneExact();
            BurnRandom(trial, burn);
            if (ExecuteStep(trial, record, s, null, null) != null || HasPendingChoice(trial)) continue;
            var picked = Player(trial, step.Actor).HandZone.LastOrDefault();
            if (picked?.Card.Id != step.PickedCard || !DarkGifts.GiftsOf(picked).Any(e =>
                    e.Card.Id == "EDR_100t13e" && e.Creator?.Card.Id == "EDR_100t13"
                    && trial.IdEntityDic.TryGetValue(DarkGifts.RecipeSource(trial, e.Creator[GameTag.CREATOR]), out var source)
                    && source.Card.Id == "EDR_856" && source.Controller == picked.Controller)) continue;
            if (CompareState(trial, next, record.LocalPlayer, null, true).Count != 0) continue;
            if (burn == 0) return;
            BurnRandom(game, burn);
            report.RetriedSteps.Add(s + 1);
            report.Retries.Add($"step {s + 1}: matched shield and windfury gift on {picked.Card.Id}, {burn} random draws burned");
            return;
        }
    }

    // 洞见之子在发现续接时先读所选牌的符文，再将它加入手牌。答完才换牌会给错关键词。
    private static bool PrepareRuneOffer(Game game, ReplayRecord record, int s, int id, string want, ReplayReport report)
    {
        if (IsEngineRecord(record) || id == 0 || want == null) return false;
        var actor = Player(game, record.Steps[s].Actor);
        var choice = actor.Choice;
        if (choice is not { ChoiceType: ChoiceType.GENERAL, ChoiceAction: ChoiceAction.STACK }
            || !choice.Choices.Contains(id) || !game.IdEntityDic.TryGetValue(choice.SourceId, out var source)
            || source.Card.Id != "BE_298" || !game.IdEntityDic.TryGetValue(id, out var offer)
            || offer.Zone != actor.SetasideZone || offer[Generic.PrivateDecisionOfferTag] != actor.PlayerId
            || offer[DiscoverRealRules.BoundEntity] != 0) return false;
        var card = ReplayCapture.CardOf(want);
        if (card == null || !card.Collectible || card.Class != CardClass.DEATHKNIGHT
            || card.Type is not (CardType.MINION or CardType.SPELL or CardType.WEAPON or CardType.HERO)) return false;
        int runes = card[GameTag.COST_BLOOD] + card[GameTag.COST_FROST] + card[GameTag.COST_UNHOLY];
        if (runes is < 1 or > 2) return false;
        // 跨类型换牌会重建实体。暂存区必须接回新对象，选择仍按原实体号结算。
        actor.SetasideZone.Remove(offer);
        var chosen = Generic.ChangeEntityBlock(actor, offer, card, true);
        actor.SetasideZone.Add(chosen);
        report?.RetriedSteps.Add(s + 1);
        report?.Retries.Add($"step {s + 1}: restored rune discover offer {want} before the battlecry resolved");
        return true;
    }

    /// <summary>匿名对手从牌库发现后立即打出同一手牌格，且右侧出现此前没有的同名 2/2 副本时才试算赠礼。</summary>
    internal static bool HasNightmareEvidence(ReplayRecord record, int s)
    {
        var step = record.Steps[s];
        if (step.Source is not { Zone: "HAND", Card: "EDR_856" } || IsEngineRecord(record)
            || step.Actor == record.LocalPlayer || step.Block != "PLAY" || step.PickedCard == null
            || s + 1 >= record.Steps.Count) return false;
        var play = record.Steps[s + 1];
        if (play.Actor != step.Actor || play.Turn != step.Turn || play.Block != "PLAY"
            || play.Source is not { Zone: "HAND", Kind: "MINION", Pos: > 0 } src
            || src.Player != step.Actor || src.Card != step.PickedCard) return false;
        var before = play.State?.Player(step.Actor);
        var next = s + 2 < record.Steps.Count ? record.Steps[s + 2].State : record.Final;
        var board = next?.Player(step.Actor)?.Board;
        if (next?.Turn != step.Turn || before?.Hand?.Count != src.Pos || before.Board == null
            || before.Hand[^1] != null && before.Hand[^1] != src.Card
            || step.State?.Player(step.Actor)?.Deck != before.Deck + 1
            || before.Board.Any(m => m.Card == src.Card) || board?.Count != before.Board.Count + 2) return false;
        int slot = board.FindIndex(m => m.Card == src.Card);
        return slot >= 0 && slot + 1 < board.Count && board[slot + 1] is { Attack: 2, Health: 2 } copy
            && copy.Card == src.Card && board.Count(m => m.Card == src.Card) == 2;
    }

    // 只调整发现前的随机流。牌库抽取、赠礼附魔、打出与复制都由引擎执行，试算不提交决定样本。
    private static void RetryNightmare(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        var play = record.Steps[s + 1];
        var after = s + 2 < record.Steps.Count ? record.Steps[s + 2].State : record.Final;
        var comparison = new ReplayReport();
        comparison.Ignored.UnionWith(report.Ignored.Where(field => field == $"p{play.Actor}.secrets"));
        for (int burn = 0; burn < 64; burn++)
        {
            var trial = game.CloneExact();
            BurnRandom(trial, burn);
            if (ExecuteStep(trial, record, s, null, null) != null || HasPendingChoice(trial)) continue;
            var hand = Player(trial, play.Actor).HandZone;
            if (hand.Count != play.Source.Pos) continue;
            var picked = hand[hand.Count - 1];
            if (picked.Card.Id != play.Source.Card || !DarkGifts.GiftsOf(picked).Any(e =>
                    e.Card.Id == "EDR_100t5e" && e.Creator?.Card.Id == "EDR_100t5"
                    && trial.IdEntityDic.TryGetValue(DarkGifts.RecipeSource(trial, e.Creator[GameTag.CREATOR]), out var source)
                    && source.Card.Id == "EDR_856" && source.Controller == picked.Controller)) continue;
            if (CompareState(trial, play.State, record.LocalPlayer, comparison, true).Count != 0
                || ExecuteStep(trial, record, s + 1, null, null) != null || HasPendingChoice(trial)
                || CompareState(trial, after, record.LocalPlayer, comparison, true).Count != 0) continue;
            if (burn == 0) return;
            BurnRandom(game, burn);
            report.RetriedSteps.Add(s + 1);
            report.Retries.Add($"step {s + 1}: inferred Living Nightmare on {picked.Card.Id}, {burn} random draws burned");
            return;
        }
    }

    // 执行一步（状态已经比过、快照已经拍过）：摆牌库、补手牌、找到合法的决定、执行、答这一步里带着的选择。
    // 返回 null 表示走通了；report 为 null 时不记发现。
    internal static string ExecuteStep(Game game, ReplayRecord record, int s, ReplayReport report, Action<ReplayDecision> onDecision,
        int altAnswer = 0, SortedSet<int> acceptedTargets = null, Func<bool> projectDeck = null, Action<string> inferredBranch = null)
    {
        var step = record.Steps[s];
        int number = s + 1;
        try
        {
            if (report != null && HasNightmareEvidence(record, s)) RetryNightmare(game, record, s, report);
            if (report != null && HasShieldGiftEvidence(record, s)) RetryShieldGift(game, record, s, report);
            string scriptError = ScriptDecks(record, s, game, report);
            if (scriptError != null) return $"cannot script step {number} (turn {step.Turn}): {scriptError}";
            // 记录点名的牌引擎没有、或者有这张卡没有行为：先记一笔，这一步之后对不上时就看得出是哪儿的事。
            // 英雄攻击和英雄技能不记：这两项按玩家认，不按卡牌 ID（皮肤英雄、皮肤技能的 ID 引擎里没有）。
            var src = step.Source;
            if (report != null && step.Kind != "choice" && src?.Card != null && src.Kind != "HERO" && src.Kind != "HERO_POWER")
            {
                Card played = ReplayCapture.CardOf(src.Card);
                if (played == null)
                {
                    report.MissingCards.Add(src.Card);
                    report.Notes.Add($"step {number}: the engine does not have card {src.Card} that p{step.Actor} plays");
                }
                else if (!played.Implemented)
                {
                    report.BlankCards.Add(src.Card);
                    report.Notes.Add($"step {number}: the engine has card {src.Card} but no behaviour for it (p{step.Actor} plays a blank)");
                }
            }
            string handError = EnsureHandCard(game, record, s, report);
            if (handError != null) return handError;

            var legal = Runner.Legal(game);
            string error = FindTask(game, legal, record, s, out var task, out var adoptEntity, out var adoptWant, altAnswer);
            if (error != null) return error;
            bool inferredMagnetic = false;
            if (task is PlayCardTask playTask && playTask.Source.Card.Modular)
            {
                int? slot = step.Position is > 0 ? step.Position.Value - 1 : MagneticPosition(record, s);
                if (slot.HasValue)
                {
                    var placed = legal.OfType<PlayCardTask>().FirstOrDefault(t => t.Source == playTask.Source
                        && t.ZonePosition == slot.Value && t.ActionTarget == playTask.ActionTarget && t.ChooseOne == playTask.ChooseOne);
                    if (placed == null) return $"cannot replay step {number}: illegal magnetic position {slot.Value + 1}";
                    task = placed;
                    inferredMagnetic = !step.Position.HasValue;
                }
            }
            // 泰坦激活的分支没有记录（旧格式记录不带 branch、对手的块步也带不上）：老口径按首个可用的技能猜，
            // 猜错耗一串。改成从记录的后续状态反推：每个候选技能在克隆上走一遍，能走到记录下一段状态的算它
            // （证据 game-2026_12_11_08_46_21-07 第 50 步、12_08_18_56_32-13 第 53 步：引擎的技能和记录差一截）。
            // 记录的 pick 若正是其中一个技能号（旧口径把技能答在 pick 上），那 pick 就是技能答案本身，不验证；
            // 别的 pick（「用了泰坦技能之后」的发现结果）不挡验证——技能号和第一目标照记录的下一段状态反推。
            if (task is TitanTask guessed && step.Branch == null
                && src?.Zone == "PLAY" && src.Kind == "MINION")
            {
                var candidates = legal.OfType<TitanTask>()
                    .Where(t => t.Controller == Player(game, step.Actor) && t.Source == guessed.Source
                        && (step.Target == null || t.ActionTarget == guessed.ActionTarget)).ToList();
                bool pickIsAbility = step.PickedCard != null
                    && candidates.Any(t => ReplayCapture.SameCard(t.Ability.Id, step.PickedCard));
                if (candidates.Count > 1 && !pickIsAbility)
                {
                    var verified = VerifiedTitan(game, record, s, candidates);
                    if (verified != null)
                    {
                        task = verified;
                        NoteOnce(report, $"titan ability {verified.Ability.Id}@{s}", $"step {number}: p{step.Actor}'s titan"
                            + $" {guessed.Source?.Card?.Id} uses {verified.Ability.Id} — the record does not name the"
                            + " ability, it was verified against the record's next state");
                    }
                    else if (ShowsHeroesSummon(record, s)
                        && candidates.FirstOrDefault(t => t.Ability.Id == "TTN_429t3" && t.ActionTarget == null) is TitanTask summon)
                    {
                        // 只确定技能。召唤结果仍由正常重演和随机重试验证，不能把复制技能当成随机召唤消耗掉。
                        task = summon;
                        report?.RetriedSteps.Add(number);
                        report?.Retries.Add($"step {number}: inferred {summon.Ability.Id} from a new six-cost Taunt minion");
                    }
                }
            }
            // 日志将技能和第一个目标拆开，TitanTask 要求一次提交。仅绑定紧邻、同回合、同玩家的真实目标。
            bool boundTarget = false;
            if (!IsEngineRecord(record) && task is TitanTask titan && step.Branch != null)
            {
                var named = legal.OfType<TitanTask>().Where(t => t.Source == titan.Source
                    && ReplayCapture.SameCard(t.Ability.Id, step.Branch)).ToArray();
                if (named.Length == 0)
                    return $"cannot replay step {number}: unavailable titan ability {step.Branch}";
                if (step.Target == null && named.Any(t => t.ActionTarget != null)
                    && s + 1 < record.Steps.Count && record.Steps[s + 1] is { Kind: "choice", Choice: "TARGET" } next
                    && next.Actor == step.Actor && next.Turn == step.Turn && next.PickedCard != null)
                {
                    task = named.FirstOrDefault(t => t.ActionTarget != null
                        && ReplayCapture.SameCard(t.ActionTarget.Card.Id, next.PickedCard));
                    if (task == null)
                        return $"cannot replay step {number}: {next.PickedCard} is not a legal target for {step.Branch}";
                    boundTarget = true;
                }
                else if (!named.Contains(titan))
                    return $"cannot replay step {number}: invalid target for titan ability {step.Branch}";
            }
            // 采样钩子：这一步的决定已经对上（局面已校齐、动作已找到），观察和答案都从这一刻取。
            // 决定带局面快照、Act 成功之后才发：引擎拒绝的动作不留样——先发后执行会让第一次被拒的
            // 答案留在样本里，重试成功的好样本反被按步去重丢弃（外审指出的漏样口）；重试路径的
            // walked 收集（成功才发）是同一条语义。快照只在真有采样钩子时付（重放转换/建议报告）。
            ReplayDecision decision = onDecision == null ? null
                : new ReplayDecision(game.CloneExact(), step.Actor, task, legal, false, step, s)
                    { BlankPlay = Runner.BlankId(task) != null };
            // 挖底这类「选项替身绑着牌库真身」：答案落下那一刻效果就读真身，先把真身换成点名的牌。
            if (adoptEntity.HasValue && PrepareRuneOffer(game, record, s, adoptEntity.Value, adoptWant, report))
                adoptEntity = null;
            if (adoptEntity.HasValue)
                PrepareBoundEntity(game, Player(game, step.Actor), adoptEntity.Value, adoptWant);
            var before = BoardIds(game);
            bool inferredRewind = task is ChooseTask && task.Controller.Choice?.ChoiceAction == ChoiceAction.REWIND
                && BronzeReplacedCard(record, s);
            // 重放的匿名牌库推断只供效果结算。采样快照与合法动作必须取自推断前的真实决策点。
            if (projectDeck != null && !projectDeck()) return $"step {number}: anonymous deck projection failed";
            if (!Runner.Act(game, task))
                return $"cannot replay step {number} (turn {step.Turn}): the engine rejected the action"
                    + $" ({ReplayCapture.DescribeTask(task, game)}); legal were: {DescribeLegal(game, legal)}";
            if (decision != null) onDecision(decision);
            NoteSummons(game, before);
            // 单独的 choice 步上记录点名的牌不在选项里：照占位的那份答完（FindPick 给出），把被答掉的那张
            // 实体换成点名的牌，记一笔发现（负责人定的口径：记录揭晓的牌就是那一张唯一的牌；占位答一下、
            // 再换成它，不算对不上）。引擎根本没有这张卡时 FindPick 已经照旧报了。
            if (adoptEntity.HasValue)
            {
                string adoptError = AdoptPickedEntity(game, Player(game, step.Actor), adoptEntity.Value, adoptWant, report, number);
                if (adoptError != null) return $"cannot replay step {number} (turn {step.Turn}): {adoptError}";
                NoteOnce(report, $"pick {adoptWant}", $"step {number}: the record's pick {adoptWant} was not among the engine's offers"
                    + " (the replay's stand-in answered); answered with a stand-in offer and put"
                    + $" {adoptWant} in its place");
            }

            // 对手做的选择日志里和他自己的动作在同一个动作块里，记在这一步的 pick 上：动作执行完选择还挂着，接着答。
            // 一次动作可能连着几轮选择（发现两张的那类），生成器一步只存得下第一笔：第一轮照记录的 pick 答，
            // 后面的轮次照第一项答（对手选了什么日志多半也没揭晓）。pick 点名的牌不在引擎的选项里时：选项是
            // 重演方的占位（牌库、手牌没揭晓的槽位、随机池）——照占位的那份答，答完把那张实体换成点名的牌
            // （在哪个区就换哪里），记一笔发现；引擎根本没有这张卡、或者记录自己点名的那一格写着别的牌，才照旧报。
            // 目标是行动方自己手里一张牌的打出也走这里（日志把「选一张手牌」的目标记在打出的那一块上；引擎是打出之后
            // 开选择来问）：不论是谁打的，打出之后挂着的那个选择照这个目标答。本地玩家别的选择各有自己的一步，答完这一轮就停。
            // 引擎自己写的记录不走这条路：它的每个选择都单成一步，记录本身就是完整的。
            bool ownHand = TargetsOwnHand(step);
            string legacyBranch = task is ActivateOldGodTask
                ? step.Actor == record.LocalPlayer ? LegacyNzothBranch(record, s, game)
                    : BranchBeforeAttack(game, record, s)
                : null;
            // altAnswer > 0 时本地玩家的挂起分支选择也照换答答（TryForcedSummon 的换答合流）：真实对局的
            // 分支选择如果没成步（选中的分支本身不开发现，古神的军团那类），记录里就没有 choice 步，
            // 本地玩家也照常答——这一路只在换答重试的克隆上走（alt 0 的主流程照旧不动本地玩家的选择）。
            if (!IsEngineRecord(record) && step.Kind != "choice"
                && !(task is TitanTask && step.Actor == record.LocalPlayer && step.Branch != null
                    && s + 1 < record.Steps.Count && record.Steps[s + 1].Kind == "choice"
                    && record.Steps[s + 1].Actor == step.Actor && record.Steps[s + 1].Turn == step.Turn)
                && (step.Actor != record.LocalPlayer || ownHand || altAnswer > 0 || step.Branch != null
                    || legacyBranch != null))
            {
                for (int round = 0; round < 4 && HasPendingChoice(game); round++)
                {
                    var offers = Runner.Legal(game).OfType<ChooseTask>()
                        .Where(t => t.Controller.Choice?.ChoiceType is ChoiceType.GENERAL or ChoiceType.TARGET)
                        .Where(t => NumberOf(game, t.Controller) == step.Actor).ToList();
                    if (offers.Count == 0)
                    {
                        // 分支激活挂着的续接选择没有任何合法目标（无敌方随从的空放那类）：引擎里谁也答不了它，
                        // 挂着会卡住后面每一步的动作匹配。摘掉它——放空本来就什么都没做；可答的选择不受影响。
                        var stuck = Player(game, step.Actor).Choice;
                        if (stuck != null)
                        {
                            Player(game, step.Actor).Choice = null;
                            NoteOnce(report, $"no-offer choice {s}", $"step {number}: the pending choice of p{step.Actor}"
                                + " has no legal offers (the activation had nothing to target); it was cleared so the"
                                + " replay could go on");
                        }
                        break;
                    }
                    string CardOfOffer(ChooseTask offer) => offer.Choices.Count != 0 && game.IdEntityDic.ContainsKey(offer.Choices[0])
                        ? game.IdEntityDic[offer.Choices[0]].Card.Id : "?";
                    // 第一轮照记录答：分支激活用 branch（日志 SendOption 的 selectedSubOption），普通选择用
                    // pick。后续轮（分支带的目标选择那一段）：本地玩家只答 TARGET 型里记录点名的目标牌
                    // （B2/B3），答不了留给它自己的 choice 步；对手照记录的目标牌挑，没有目标就 blind 答重试
                    // 那一项——对手的选择日志里多半没揭晓，也没有自己的 choice 步。
                    string want = round == 0
                        ? (ownHand ? step.Target.Card : (step.Branch ?? step.PickedCard))
                        : step.Target?.Card;
                    if (round == 0 && legacyBranch != null)
                    {
                        if (!offers.Any(o => CardOfOffer(o) == legacyBranch)) break;
                        want = legacyBranch;
                        inferredBranch?.Invoke(legacyBranch);
                        report?.RetriedSteps.Add(number);
                        report?.Retries.Add($"step {number}: inferred {legacyBranch} from the activation target and board transition");
                    }
                    bool swapped = false;
                    int offerEntity = 0;
                    ChooseTask chosen;
                    if (round > 0 && step.Actor == record.LocalPlayer)
                    {
                        // 本地玩家的后续轮（恩佐斯那类分支激活：分支选择答完还挂着第二轮）：TARGET 型只答
                        // 记录的目标牌就在选项里的；GENERAL 型（分支激活里还开着的发现）记录若有自己的
                        // choice 步就留着不动——blind 答第一项会把那一步偷走。没有自己的 choice 步（日志
                        // 在对局结束前来不及记这次回答）时照记录的下一段状态/终局反推，答中了才算——
                        // 反推不出照旧留白（那一步之后的比较会把差的报出来）。
                        string targetCard = step.Target?.Card;
                        bool isTarget = Player(game, step.Actor).Choice?.ChoiceType == ChoiceType.TARGET;
                        if (isTarget)
                        {
                            if (targetCard == null
                                || offers.All(offer => !ReplayCapture.SameCard(CardOfOffer(offer), targetCard)))
                            {
                                NoteOnce(report, $"fold round {round} p{step.Actor}@{number}",
                                    $"step {number}: round {round + 1} of the choices this action opened is left pending;"
                                    + " the record's own choice step answers it");
                                break;
                            }
                            chosen = offers.First(offer => ReplayCapture.SameCard(CardOfOffer(offer), targetCard));
                        }
                        else
                        {
                            bool hasOwnStep = s + 1 < record.Steps.Count && record.Steps[s + 1].Kind == "choice"
                                && record.Steps[s + 1].Actor == step.Actor;
                            ChooseTask verified = !hasOwnStep && offers.Count > 1
                                ? VerifiedOffer(game, record, s, offers, step.Actor) : null;
                            if (verified == null)
                            {
                                NoteOnce(report, $"fold round {round} p{step.Actor}@{number}",
                                    $"step {number}: round {round + 1} of the choices this action opened is left pending;"
                                    + (hasOwnStep ? " the record's own choice step answers it" : " no answer can be verified"));
                                break;
                            }
                            chosen = verified;
                            NoteOnce(report, $"inner answer {s}", $"step {number}: round {round + 1} of the choices this"
                                + " action opened was verified against the record's next state (p" + step.Actor
                                + $" answered {CardOfOffer(chosen)})");
                        }
                    }
                    else if (want == null)
                    {
                        // altAnswer：TryAlternateAnswer 的换答重试。记录没有这一下的答案（对手的私有选择，
                        // 感知宝珠那类），默认照第一项答；真实对局答的是别的项——重试路上换一项再走。
                        // 对手没有自己的 choice 步（日志里选择都记在动作块上）：后续轮记录多半没揭晓，
                        // blind 答是唯一往前走的路。
                        chosen = offers[Math.Min(altAnswer, offers.Count - 1)];
                        // 主流程（不是换答路）且选项多于一项：先照记录的后续状态反推——每个候选在克隆上
                        // 答一遍、把这一步的结算走完，能走到记录下一段状态的算它（克苏恩之眼 BE_013 的技能
                        // 选择、自动施放的火球目标、凝视的目标都是对手的私有选择，记录不揭晓，落点在
                        // 下一段状态里看得见）。
                        if (altAnswer == 0 && offers.Count > 1)
                        {
                            var verified = VerifiedOffer(game, record, s, offers, step.Actor);
                            if (verified != null)
                            {
                                chosen = verified;
                                NoteOnce(report, $"private answer {s}", $"step {number}: the choice the record does not"
                                    + $" answer was verified against its next state (p{step.Actor} answered"
                                    + $" {CardOfOffer(chosen)})");
                            }
                        }
                    }
                    else
                    {
                        chosen = offers.FirstOrDefault(offer => ReplayCapture.SameCard(CardOfOffer(offer), want));
                        if (round == 0 && task is TitanTask { Ability.Id: "TTN_429t2" }
                            && s + 1 < record.Steps.Count && offers.Count(o => CardOfOffer(o) == want) > 1)
                        {
                            var after = record.Steps[s + 1].State;
                            var unique = UniqueRemoval(game, step.Actor, offers, want, after);
                            var inferred = unique ?? UniqueRemoval(game, step.Actor, offers, want, after, step.State);
                            if (unique == null && inferred != null)
                            {
                                report?.RetriedSteps.Add(number);
                                report?.Retries.Add($"step {number}: inferred second removal of {want} by preserving the unchanged prefix");
                            }
                            chosen = inferred ?? chosen;
                        }
                        if (chosen == null)
                        {
                            // 记录的 branch 不是这轮挂起的选择的答案（泰坦激活那类：branch 是技能号，技能的
                            // 效果随后自己开选择）：不占位、不换牌——blind 答第一项再把技能牌换上去只会污染
                            // 局面（技能牌不是任何区里的实体），记录自己的 choice 步会来答，留着不动。
                            if (round == 0 && !ownHand && step.Branch != null)
                            {
                                // 同卡古神复制体在记录里不可分辨，认回时掩码可能配错格：分支在这只身上已用、
                                // 在同卡兄弟身上未用时交换掩码，重枚举选项再答（12_30 第 174 步那类）。
                                var pending = Player(game, step.Actor).Choice;
                                if (pending != null && game.IdEntityDic.TryGetValue(pending.SourceId, out var srcE)
                                    && srcE is Minion body && OldGodRules.SwapUsedMask(body, want))
                                {
                                    offers = Runner.Legal(game).OfType<ChooseTask>()
                                        .Where(t => t.Controller.Choice?.ChoiceType is ChoiceType.GENERAL or ChoiceType.TARGET)
                                        .Where(t => NumberOf(game, t.Controller) == step.Actor).ToList();
                                    chosen = offers.FirstOrDefault(offer => ReplayCapture.SameCard(CardOfOffer(offer), want));
                                    if (chosen != null)
                                    {
                                        NoteOnce(report, $"used-mask swap {s}", $"step {number}: the record's branch {want}"
                                            + $" was not available on the paired copy; the used-ability masks of the two"
                                            + $" same-card copies were swapped and the branch answered");
                                    }
                                }
                            }
                            if (chosen == null && round == 0 && !ownHand && step.Branch != null)
                            {
                                NoteOnce(report, $"branch {want}", $"step {number}: the record's branch {want} is not among"
                                    + $" the engine's offers [{string.Join(", ", offers.Select(CardOfOffer))}]; the pending"
                                    + " choice is left for the record's own choice step to answer");
                                break;
                            }
                            // 掩码交换已让分支可答（chosen 非空）时不走占位路：直接拿着答。
                            if (chosen == null)
                            {
                                // 这一步的抽牌记录说是从牌库里挑走的（DeckPick）：不换——这一步的效果读的是牌库
                                // 内容（从牌库里发现、从牌库里施放那类），占位牌库喂不出过滤的候选，后面的选择
                                // 就开不出来（三连从牌库里发现的那局坐实）。照旧
                                // 报出去，重试的路上把点名的牌补种进牌库重做（TryRetry 的 plant）。
                                var deckPick = DeckPick(record, s);
                                // 混合策略（整库重演的账）：挂起的选择在，就现场采用（-03/-10/-04 的链
                                // 比梯子植牌多拿 60 步）；挂起的不在（-11 的三连卡组发现，下一发选择开不出来），
                                // 才报出去走梯子的植牌重做。
                                if (deckPick.HasValue && !HasPendingChoice(game) && ReplayCapture.SameCard(deckPick.Value.Card, want))
                                    return $"cannot replay step {number} (turn {step.Turn}): pick {want} is not among the engine's"
                                        + $" offers [{string.Join(", ", offers.Select(CardOfOffer))}] (the record draws it out of"
                                        + " the deck; it is planted into the deck and this step is redone)";
                                // 引擎没有这张卡：真对不上，照旧报（真差异不许占位）。
                                if (ReplayCapture.CardOf(want) == null)
                                    return $"cannot replay step {number} (turn {step.Turn}): pick {want} is not among the engine's"
                                        + $" offers [{string.Join(", ", offers.Select(CardOfOffer))}] and the engine does not have this card";
                                // 手牌目标那一格记录自己点名了别的牌：记录自相矛盾，照旧报。
                                if (ownHand && step.State?.Player(step.Actor)?.Hand is List<string> namedHand
                                    && step.Target.Pos - 1 >= 0 && step.Target.Pos - 1 < namedHand.Count
                                    && namedHand[step.Target.Pos - 1] != null
                                    && !ReplayCapture.SameCard(namedHand[step.Target.Pos - 1], want))
                                    return $"cannot replay step {number} (turn {step.Turn}): pick {want} is not among the engine's"
                                        + $" offers [{string.Join(", ", offers.Select(CardOfOffer))}] (the record's hand names that slot"
                                        + $" {namedHand[step.Target.Pos - 1]})";
                                chosen = PickOfferAt(game, offers, ownHand ? step.Target?.Pos : null) ?? offers[0];
                                offerEntity = chosen.Choices.Count != 0 ? chosen.Choices[0] : 0;
                                swapped = true;
                            }
                        }
                    }
                    if (swapped && PrepareRuneOffer(game, record, s, offerEntity, want, report))
                        swapped = false;
                    if (swapped)
                        PrepareBoundEntity(game, Player(game, step.Actor), offerEntity, want);
                    var beforeAnswer = BoardIds(game);
                    if (!Runner.Act(game, chosen))
                        return $"cannot replay step {number} (turn {step.Turn}): the engine rejected the answer to the choice";
                    NoteSummons(game, beforeAnswer);
                    if (swapped)
                    {
                        string swapError = AdoptPickedEntity(game, Player(game, step.Actor), offerEntity, want, report, number);
                        if (swapError != null) return $"cannot replay step {number} (turn {step.Turn}): {swapError}";
                        NoteOnce(report, $"pick {want}", $"step {number}: the record's pick {want} was not among the engine's offers"
                            + " (the replay's stand-in answered); answered with a stand-in offer and put"
                            + $" {want} in its place");
                    }
                }
            }
            if (inferredMagnetic) report?.InferredMagneticSteps.Add(number);
            if (inferredRewind) report?.InferredRewindSteps.Add(number);
            if (boundTarget) (report?.BoundTargetSteps ?? acceptedTargets)?.Add(number + 1);
            return null;
        }
        catch (Exception caught) when (caught is InvalidOperationException or ArgumentException or NullReferenceException
            or InvalidCastException)
        {
            // InvalidCastException 也收：重演照记录种下的手牌（记录点名的牌就该是那张）落进引擎里某个
            // 假定 Character 的路径时，引擎的类型假定不当就在这里炸（商店对局里坐实：魔眼秘术师
            // 弃掉种进去的法术）。照旧按「这一步做不了」报出，不炸整局。
            return $"the engine threw {caught.GetType().Name} at step {number} (turn {step.Turn}): {caught.Message}";
        }
    }

    // —— 从记录的后续状态反推没有答案的决定 ——

    // 对手的私有选择（记录不揭晓，也没有自己的 choice 步）：把每个候选在克隆上答一遍、把这一步剩下的结算
    // 走完，能走到记录下一段状态的算它。全都不中就返回 null（调用方照旧 blind 答第一项，不比现在差）。
    // 克隆在挂起选择上取（选择是登记过的效果边界，能存）；克隆做不了的、克隆走炸了的（引擎在克隆上的
    // 一个毛病不能把原来走得通的步弄红）都照旧。
    private static ChooseTask VerifiedOffer(Game game, ReplayRecord record, int s, List<ChooseTask> offers, int actor)
    {
        var next = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
        if (next == null || IsEngineRecord(record)) return null;
        int cap = Math.Min(offers.Count, 8);
        for (int i = 0; i < cap; i++)
        {
            if (offers[i].Choices.Count == 0) continue;
            Game clone;
            try { clone = game.CloneExact(); }
            catch (Exception caught) when (caught is NotSupportedException or InvalidOperationException) { return null; }
            try
            {
                // 选项任务每次 Runner.Legal 新造：克隆上按选项里的实体号对回这份候选。
                var cloneOffers = Runner.Legal(clone).OfType<ChooseTask>()
                    .Where(t => t.Controller.Choice?.ChoiceType is ChoiceType.GENERAL or ChoiceType.TARGET)
                    .Where(t => NumberOf(clone, t.Controller) == actor).ToList();
                var pick = cloneOffers.FirstOrDefault(t => t.Choices.Count > 0 && t.Choices[0] == offers[i].Choices[0]);
                if (pick == null || !Runner.Act(clone, pick)) continue;
                SettleChoices(clone, actor, record, s);
                if (CompareState(clone, next, record.LocalPlayer, null, true).Count == 0) return offers[i];
            }
            catch (Exception caught) when (caught is InvalidOperationException or ArgumentException
                or NullReferenceException or InvalidCastException) { continue; }
        }
        // 古神的空放：分支对着不存在的目标放空、记录下一段状态和这一步之前一模一样时，「答了之后引擎
        // 的局面也不动」的候选就是有效答案——再往下的盲答第一项可能答到一支真的动了局面的分支上。
        // 只认激活古神本体的步（分支效果是对着场上随从的那族）；局面动了的记录照旧不认（真差异不许被抹）。
        var src = record.Steps[s].Source;
        if (src == null || src.Zone != "PLAY" || src.Kind != "MINION" || OldGodRules.Catalog(src.Card).Length == 0) return null;
        if (JsonStateOf(record.Steps[s].State) != JsonStateOf(next)) return null;
        var before = ReplayCapture.CaptureState(game);
        for (int i = 0; i < cap; i++)
        {
            if (offers[i].Choices.Count == 0) continue;
            Game clone;
            try { clone = game.CloneExact(); }
            catch (Exception caught) when (caught is NotSupportedException or InvalidOperationException) { return null; }
            try
            {
                var cloneOffers = Runner.Legal(clone).OfType<ChooseTask>()
                    .Where(t => t.Controller.Choice?.ChoiceType is ChoiceType.GENERAL or ChoiceType.TARGET)
                    .Where(t => NumberOf(clone, t.Controller) == actor).ToList();
                var pick = cloneOffers.FirstOrDefault(t => t.Choices.Count > 0 && t.Choices[0] == offers[i].Choices[0]);
                if (pick == null || !Runner.Act(clone, pick)) continue;
                SettleChoices(clone, actor, record, s);
                if (JsonStateOf(before) == JsonStateOf(ReplayCapture.CaptureState(clone))) return offers[i];
            }
            catch (Exception caught) when (caught is InvalidOperationException or ArgumentException
                or NullReferenceException or InvalidCastException) { continue; }
        }
        return null;
    }

    // 两份状态的字节级相等（记录对记录、快照对快照）：模型就是记录文件用的那一份，序列化是稳定的。
    private static string JsonStateOf(StateInfo state) => state == null ? null : JsonSerializer.Serialize(state, ReplayJson.Options);

    /// <summary>无目标的匿名泰坦技能仅在原战场未变、末尾新增另一张六费嘲讽随从时推断随机召唤。</summary>
    internal static bool ShowsHeroesSummon(ReplayRecord record, int s)
    {
        var step = record.Steps[s];
        if (IsEngineRecord(record) || step.Target != null || step.Branch != null || step.Source?.Card != "TTN_429") return false;
        var next = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
        var before = step.State?.Player(step.Actor)?.Board;
        var after = next?.Player(step.Actor)?.Board;
        if (next?.Turn != step.Turn || before == null || after == null || after.Count != before.Count + 1) return false;
        var added = after[^1];
        if (added is not { Kind: "MINION", Taunt: true, Card: not null } || ReplayCapture.CardOf(added.Card)?.Cost != 6)
            return false;
        foreach (int p in new[] { 1, 2 })
        {
            var old = step.State.Player(p)?.Board;
            var current = next.Player(p)?.Board;
            if (old == null || current == null || old.Any(m => m.Card == added.Card)
                || old.Count != current.Count - (p == step.Actor ? 1 : 0)) return false;
            for (int i = 0; i < old.Count; i++)
                if (old[i].Card != current[i].Card || old[i].Attack != current[i].Attack || old[i].Health != current[i].Health)
                    return false;
        }
        return true;
    }

    // 授予亡语时战场可以完全不动。旧记录若紧接着用受赠者攻击，连同攻击及死亡队列一起验证。
    internal static string BranchBeforeAttack(Game game, ReplayRecord record, int s)
    {
        var step = record.Steps[s];
        if (IsEngineRecord(record) || step.Source is not { Card: "BE_017", Zone: "PLAY" }
            || step.Branch != null || step.PickedCard != null || s + 1 >= record.Steps.Count
            || step.Target is not { Zone: "PLAY", Kind: "MINION", Pos: > 0 } target
            || target.Player != step.Actor) return null;
        var attack = record.Steps[s + 1];
        var after = s + 2 < record.Steps.Count ? record.Steps[s + 2].State : record.Final;
        if (attack.Block != "ATTACK" || attack.Actor != step.Actor || attack.Turn != step.Turn
            || attack.Source?.Zone != "PLAY" || attack.Source.Pos != target.Pos || attack.Source.Card != target.Card
            || attack.State == null || after == null) return null;
        var board = Player(game, step.Actor).BoardZone;
        if (target.Pos > board.SlotCount || board.GetSlot(target.Pos - 1) is not Minion recipient
            || recipient.Card.Id != target.Card || board.Count(m => m.Card.Id == target.Card) != 1) return null;

        string verified = null;
        foreach (var branch in new[] { "BE_017t6", "BE_017t4" })
        {
            try
            {
                var trial = game.CloneExact();
                var option = Runner.Legal(trial).OfType<ChooseTask>().FirstOrDefault(t => t.Choices.Count == 1 && trial.IdEntityDic[t.Choices[0]].Card.Id == branch);
                if (option == null || !Runner.Act(trial, option)) continue;
                var pick = Runner.Legal(trial).OfType<ChooseTask>().FirstOrDefault(t =>
                    t.Choices.Count == 1 && t.Choices[0] == recipient.Id);
                if (pick == null || !Runner.Act(trial, pick) || HasPendingChoice(trial)
                    || CompareState(trial, attack.State, record.LocalPlayer, null, true).Count != 0
                    || ExecuteStep(trial, record, s + 1, null, null) != null || HasPendingChoice(trial)
                    || CompareState(trial, after, record.LocalPlayer, null, true).Count != 0) continue;
                if (verified != null) return null;
                verified = branch;
            }
            catch (Exception e) when (e is InvalidOperationException or NotSupportedException or ArgumentException)
            {
                return null;
            }
        }
        return verified;
    }

    /// <summary>从旧记录的连续动作、目标与战场变化推断缺失的恩佐斯分支。</summary>
    internal static string LegacyNzothBranch(ReplayRecord record, int s, Game game)
    {
        var step = record.Steps[s];
        if (IsEngineRecord(record) || step.Block != "PLAY" || step.Source is not { Zone: "PLAY", Card: "BE_017" }
            || step.Branch != null || step.PickedCard != null || s + 1 >= record.Steps.Count) return null;
        var next = record.Steps[s + 1];
        var board = step.State?.Player(step.Actor)?.Board;
        var after = next.State?.Player(step.Actor)?.Board;
        if (next.Turn != step.Turn || board == null || after == null) return null;
        if (step.Target == null)
        {
            if (next.Kind == "choice" && next.Actor == step.Actor && next.PickedCard != null
                && ReplayCapture.CardOf(next.PickedCard) is { Deathrattle: true, Cost: >= 5 }) return "BE_017t3";
            if (after.Count <= board.Count || after.Count > board.Count + 4 || next.Kind == "choice") return null;
            var added = after.Select(m => m.Card).ToList();
            if (board.Any(m => !added.Remove(m.Card)) || added.Distinct().Count() != added.Count
                || !added.All(id => ReplayCapture.CardOf(id)?.Deathrattle == true)) return null;
            return "BE_017t5";
        }
        if (step.Target.Player != step.Actor || step.Target.Kind != "MINION" || step.Target.Zone != "PLAY") return null;
        if (after.Count > board.Count) return "BE_017t4";
        // 指定友方的分支只有两个。已用过触发亡语，或目标没有亡语时，只能授予亡语。
        var owner = Player(game, step.Actor);
        int pos = step.Target.Pos - 1;
        if (pos < 0 || pos >= owner.BoardZone.SlotCount
            || owner.BoardZone.GetSlot(pos) is not Minion target || target.Card.Id != step.Target.Card) return null;
        bool mastery = owner.Choice?.Choices.Any(id => game.IdEntityDic[id].Card.Id == "BE_017t4") == true;
        if (!mastery || !target.HasDeathrattle) return "BE_017t6";
        int enemy = LeagueInvariants.Other(step.Actor);
        // 本步自己的过渡就动了对方场面：目标带着授予的亡语（上一步领域的）和自己的亡语一起触发——定向的
        // 分支里只有操纵会触发亡语，对方场面变了就是它（12_11_08_46_21-06 第 44 步：另一只复制体操纵
        // 德拉克萨顿猎犬，虚触侍从被双份亡语打死；留白让重演照第一项答成了召唤）。
        if (step.State?.Player(enemy)?.Board is List<MinionState> foe && next.State?.Player(enemy)?.Board is List<MinionState> later
            && !SameBoard(foe, later)) return "BE_017t4";
        // 过渡不可见、领域和操纵都可用：看下一步——同一方对同一目标再激活（可以是同卡的另一只复制体）、
        // 且那一步动了对方场面，则这一步是领域（BE_017t6）、操纵留给下一步（12_11_08_46_21-06 第 43/44 步：
        // 两只复制体先后领域、操纵，双份触发杀死虚触侍从；顺序反了目标身上就少一次触发）。
        return DomainBeforeMastery(record, s) ? "BE_017t6" : null;
    }

    // 目标型分支的领域/操纵都可用且本步过渡不可见时，才向前看一步定顺序（见 LegacyNzothBranch 尾注）。
    // 本步的对方场面必须没动过（领域只是授予亡语，不动场面）；下一步必须是同一方的古神对同一目标的激活
    // （哪一只复制体不限：两只复制体先后对同一目标领域、操纵也是这个形状），且它的过渡改动了对方场面——
    // 那正是「授予的亡语跟着目标自己的亡语一起触发」的操纵。
    private static bool DomainBeforeMastery(ReplayRecord record, int s)
    {
        var step = record.Steps[s];
        var next = record.Steps[s + 1];
        var afterNext = s + 2 < record.Steps.Count ? record.Steps[s + 2].State : record.Final;
        if (next.Turn != step.Turn || next.Branch != null || next.PickedCard != null || afterNext == null) return false;
        if (next.Source is not { Zone: "PLAY", Kind: "MINION", Card: "BE_017" } sameSource
            || sameSource.Player != step.Actor) return false;
        if (next.Target is not { Zone: "PLAY", Kind: "MINION" } sameTarget
            || sameTarget.Player != step.Target.Player || sameTarget.Pos != step.Target.Pos
            || !ReplayCapture.SameCard(sameTarget.Card, step.Target.Card)) return false;
        int enemy = LeagueInvariants.Other(step.Actor);
        return SameBoard(step.State?.Player(enemy)?.Board, next.State?.Player(enemy)?.Board)
            && !SameBoard(next.State?.Player(enemy)?.Board, afterNext.Player(enemy)?.Board);
    }

    // 两份棋盘行逐项一致（卡、攻、血、嘲讽、圣盾、沉默）。
    private static bool SameBoard(List<MinionState> one, List<MinionState> other)
    {
        if (one == null || other == null || one.Count != other.Count) return false;
        for (int i = 0; i < one.Count; i++)
            if (one[i].Card != other[i].Card || one[i].Attack != other[i].Attack || one[i].Health != other[i].Health
                || one[i].Taunt != other[i].Taunt || one[i].Shield != other[i].Shield || one[i].Silenced != other[i].Silenced)
                return false;
        return true;
    }

    // 泰坦的技能没有记录（旧格式记录不带 branch，技能激活后的第一目标也常没揭晓）：每个候选在克隆上从
    // 这一步之前走一遍，能走到记录下一段状态的算它。候选激活之后挂着的续接选择（选一个随从复制、
    // 点名一个敌方随从移走那类）不再盲答第一项：记录点名的发现结果优先，其余照记录下一状态的棋盘差
    // 反推——被移走的随从（移走类的技能）、或带 +2/+2 复制出现的随从（塑星那类）就是该答的目标。
    private static TitanTask VerifiedTitan(Game game, ReplayRecord record, int s, List<TitanTask> candidates)
    {
        var next = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
        if (next == null || IsEngineRecord(record) || candidates[0].Source == null) return null;
        int actor = record.Steps[s].Actor;
        int sourceId = candidates[0].Source.Id;
        var removed = RemovedFromBoard(record.Steps[s].State, next);
        var sources = CopySourceCards(record.Steps[s].State, next);
        // 历史冲击（TTN_429t2）遇上同卡的复制体时过的候选不止一个，先都留下，循环完再按记录后文挑。
        var passing = new List<(TitanTask Task, Game Clone)>();
        foreach (var candidate in candidates)
        {
            // 移除的第二目标已点名，试算与实走都要为它留出一份，不能在第一击提前消耗。
            if (candidate.Ability.Id == "TTN_429t2" && record.Steps[s].Target == null
                && record.Steps[s].PickedCard is string second
                && candidate.ActionTarget?.Card.Id == second
                && removed.GetValueOrDefault((LeagueInvariants.Other(actor), second)) == 1) continue;
            Game clone;
            try { clone = game.CloneExact(); }
            catch (Exception caught) when (caught is NotSupportedException or InvalidOperationException) { return null; }
            try
            {
                // 候选任务绑着原局的实体：克隆上按技能牌的卡牌 ID 对回同一份。
                var cloneTasks = Runner.Legal(clone).OfType<TitanTask>()
                    .Where(t => t.Controller == Player(clone, actor) && t.Source != null && t.Source.Id == sourceId).ToList();
                var pick = cloneTasks.FirstOrDefault(t => ReplayCapture.SameCard(t.Ability.Id, candidate.Ability.Id)
                    && t.ActionTarget?.Id == candidate.ActionTarget?.Id);
                if (pick == null || !Runner.Act(clone, pick)) continue;
                AnswerFollowUps(clone, actor, record.Steps[s].PickedCard, removed, sources,
                    candidate.Ability.Id == "TTN_429t2" ? next : null, record.Steps[s].State);
                if (CompareState(clone, next, record.LocalPlayer, null, true).Count == 0)
                {
                    if (candidate.Ability.Id != "TTN_429t2") return candidate;
                    passing.Add((candidate, clone));
                }
            }
            catch (Exception caught) when (caught is InvalidOperationException or ArgumentException
                or NullReferenceException or InvalidCastException) { continue; }
        }
        if (passing.Count < 2) return passing.FirstOrDefault().Task;
        // 同卡的古神复制体移走一只，记录的下一段状态分不出移走的是哪只（卡名序列一样）；之后记录里这张卡的
        // 激活落在幸存的那只身上，用过的技能就认不回去（12_30_18_59_51-03 第 166 步：三只 2/2 恩佐斯复制体，
        // 按卡名验证三只候选都过，先到的那只把记录留下的那只移走了，第 172 步的召唤分支不在幸存体的技能里，
        // 后面一路错位）。按记录后文挑：幸存体的已用掩码要走得通后面的移走和激活。
        foreach (var entry in passing)
            if (SurvivorsFitRecord(entry.Clone, record, s)) return entry.Task;
        return passing[0].Task;
    }

    // 同卡的古神复制体在场时，记录后文里这张卡的每次激活都要有一只幸存体还没用那个分支、每次移走都划得掉一只：
    // 存在这样的划法就算相容。只看这只卡在对方场上的几只（移走类的技能动的是对方场面）；新复制体一进场，
    // 后文就不再只由这几只决定，到此为止。旧格式记录没有 branch，没有约束，自然相容。
    internal static bool SurvivorsFitRecord(Game clone, ReplayRecord record, int s)
    {
        int owner = LeagueInvariants.Other(record.Steps[s].Actor);
        foreach (var group in Player(clone, owner).BoardZone.Slots.OfType<Minion>().Where(OldGodRules.HasAbilities)
            .GroupBy(minion => minion.Card.Id).Where(group => group.Count() > 1))
            if (!LineageFits(group.Select(minion => OldGodRules.UsedAbilities(minion)).ToList(), group.Key, owner, record, s))
                return false;
        return true;
    }

    private static bool LineageFits(List<int> masks, string card, int owner, ReplayRecord record, int s)
    {
        for (int j = s + 1; j < record.Steps.Count; j++)
        {
            var step = record.Steps[j];
            var board = step.State?.Player(owner)?.Board;
            int now = board?.Count(minion => minion.Card == card) ?? masks.Count;
            if (now > masks.Count) return true;
            if (now < masks.Count)
            {
                // 少掉的可以是任意几只（少掉的事发生在这一步之前）：枚举留下的那一组，从这一步接着往后看。
                bool fit = false;
                for (int choose = 0; choose < (1 << masks.Count) && !fit; choose++)
                {
                    var kept = new List<int>();
                    for (int i = 0; i < masks.Count; i++) if ((choose & (1 << i)) != 0) kept.Add(masks[i]);
                    if (kept.Count == now) fit = LineageFits(kept, card, owner, record, j);
                }
                return fit;
            }
            if (step.Source is not { Zone: "PLAY", Kind: "MINION" } source || source.Player != owner
                || source.Card != card || step.Branch == null) continue;
            int index = Array.IndexOf(OldGodRules.Catalog(card), step.Branch);
            if (index < 0) continue;
            int bit = 1 << index;
            if (masks.All(mask => (mask & bit) != 0)) return false;
            masks = masks.Select(mask => (mask & bit) == 0 ? mask | bit : mask).ToList();
        }
        return true;
    }

    /// <summary>按移除后的队列和首击前的站位区分同名实体，无法区分时返回空。</summary>
    internal static ChooseTask UniqueRemoval(Game game, int actor, List<ChooseTask> choices, string pick, StateInfo next, StateInfo before = null)
    {
        if (pick == null || next == null) return null;
        int enemy = LeagueInvariants.Other(actor);
        var board = Player(game, enemy).BoardZone.Slots;
        var expected = next.Player(enemy)?.Board;
        if (expected == null || board.Count != expected.Count + 1) return null;
        ChooseTask result = null;
        int best = -1;
        bool tied = false;
        foreach (var offer in choices)
        {
            if (offer.Choices.Count != 1) continue;
            int id = offer.Choices[0];
            if (!board.Any(m => m.Id == id && m.Card.Id == pick)) continue;
            if (!board.Where(m => m.Id != id).Select(m => m.Card.Id).SequenceEqual(expected.Select(m => m.Card))) continue;
            // 连续两次移除后同名体可能挨在一起。优先保留原来就在同一格的实体，平分不作推断。
            int stable = 0;
            var original = before?.Player(enemy)?.Board;
            if (original != null && original.Count == board.Count + 1)
            {
                int first = 0;
                while (first < board.Count && board[first].Card.Id == original[first].Card) first++;
                if (first < board.Count && board.Skip(first).Select(m => m.Card.Id).SequenceEqual(original.Skip(first + 1).Select(m => m.Card)))
                    stable = board.Take(first).TakeWhile(m => m.Id != id).Count();
            }
            if (stable < best) continue;
            tied = stable == best;
            best = stable;
            result = offer;
        }
        return tied ? null : result;
    }

    // 记录里这一步移走的随从：之前状态里有、之后状态里没有的（卡牌 ID 多重集的差，按玩家）。
    internal static Dictionary<(int Player, string Card), int> RemovedFromBoard(StateInfo before, StateInfo after)
    {
        var removed = new Dictionary<(int Player, string Card), int>();
        if (before == null || after == null) return removed;
        foreach (int p in new[] { 1, 2 })
        {
            var was = Multiset(before.Player(p)?.Board?.Select(minion => minion.Card) ?? Enumerable.Empty<string>());
            foreach (var pair in Multiset(after.Player(p)?.Board?.Select(minion => minion.Card) ?? Enumerable.Empty<string>()))
                if (was.TryGetValue(pair.Key, out int count) && count > 0) was[pair.Key] = count - pair.Value;
            foreach (var pair in was)
                if (pair.Value > 0 && pair.Key != null) removed[(p, pair.Key)] = pair.Value;
        }
        return removed;
    }

    // 塑星那类的复制源：下一状态里出现了「之前那只 +2/+2」的同卡随从时，之前那只的卡就是复制源
    // （召唤并 +2/+2 的技能要选中的目标）。可能匹配出好几张时都收进候选，验证自己会分对错。
    internal static HashSet<string> CopySourceCards(StateInfo before, StateInfo after)
    {
        var sources = new HashSet<string>();
        if (before == null || after == null) return sources;
        foreach (int p in new[] { 1, 2 })
        {
            var was = before.Player(p)?.Board;
            var now = after.Player(p)?.Board;
            if (was == null || now == null) continue;
            foreach (var added in now)
                foreach (var origin in was)
                    if (ReplayCapture.SameCard(added.Card, origin.Card)
                        && added.Attack == origin.Attack + 2 && added.Health == origin.Health + 2)
                        sources.Add(origin.Card);
        }
        return sources;
    }

    // 挂着的续接选择照凭据答：记录点名的发现结果优先；其次目标选择照棋盘差反推（被移走的、复制源的）；
    // 都认不出才照第一项答。答不动就停（验证只会因此不中，不会走得更差）。
    private static void AnswerFollowUps(Game clone, int actor, string pick,
        Dictionary<(int Player, string Card), int> removed, HashSet<string> sources, StateInfo afterRemoval, StateInfo before)
    {
        for (int i = 0; i < 4 && HasPendingChoice(clone); i++)
        {
            var pending = Runner.Legal(clone).OfType<ChooseTask>()
                .Where(t => t.Controller.Choice?.ChoiceType is ChoiceType.GENERAL or ChoiceType.TARGET)
                .Where(t => NumberOf(clone, t.Controller) == actor).ToList();
            if (pending.Count == 0) break;
            ChooseTask chosen = null;
            foreach (var offer in pending)
            {
                if (offer.Choices.Count == 0) continue;
                string card = clone.IdEntityDic.TryGetValue(offer.Choices[0], out var entity) ? entity.Card.Id : null;
                if (card == null) continue;
                if (pick != null && ReplayCapture.SameCard(card, pick)) { chosen = offer; break; }
                var owner = clone.IdEntityDic[offer.Choices[0]] is Character figure ? NumberOf(clone, figure.Controller) : actor;
                if (removed.TryGetValue((owner, card), out int left) && left > 0) { chosen = offer; break; }
                if (sources.Contains(card)) { chosen = offer; break; }
            }
            if (i == 0 && afterRemoval != null)
                chosen = UniqueRemoval(clone, actor, pending, pick, afterRemoval, before) ?? chosen;
            if (chosen == null) chosen = pending[0];
            if (!Runner.Act(clone, chosen)) break;
        }
    }

    // 验证走里把这一步剩下的挂起选择答掉：记录的下一步若是同一方的 choice 步，那一段留给它（那一步
    // 的状态就是挂着选择拍的样子，比的是这个）；其余照主流程 blind 答第一项，至多四轮。
    private static void SettleChoices(Game clone, int actor, ReplayRecord record, int s)
    {
        if (s + 1 < record.Steps.Count && record.Steps[s + 1].Kind == "choice" && record.Steps[s + 1].Actor == actor)
            return;
        for (int i = 0; i < 4 && HasPendingChoice(clone); i++)
        {
            var pending = Runner.Legal(clone).OfType<ChooseTask>()
                .Where(t => t.Controller.Choice?.ChoiceType is ChoiceType.GENERAL or ChoiceType.TARGET)
                .Where(t => NumberOf(clone, t.Controller) == actor).ToList();
            if (pending.Count == 0) break;
            if (!Runner.Act(clone, pending[0])) break;
        }
    }

    // —— 牌库摆位：先底段后顶部 ——

    /// <summary>感知宝珠在上一步结束回合时读取牌顶，只有选择与抽牌同时点名才可回填。</summary>
    internal static string SphereTop(ReplayRecord record, int s, int player)
    {
        var step = record.Steps[s];
        if (IsEngineRecord(record) || record.DeckOf(player) != null || step.Kind != "end_turn"
            || step.Actor == player || s + 1 >= record.Steps.Count) return null;
        var next = record.Steps[s + 1];
        if (next.Kind != "choice" || next.Actor != player || next.Turn != step.Turn + 1
            || next.State?.Player(player)?.Weapon?.Card != "SCH_259"
            || next.PickedCard is null or "SCH_259t") return null;
        return next.DrawsOf(player).Any(d => d.Tag == DrawEntry.Deck && d.Card == next.PickedCard)
            ? next.PickedCard : null;
    }

    private static string ScriptDecks(ReplayRecord record, int s, Game game, ReplayReport report)
    {
        var step = record.Steps[s];
        var reserved = new HashSet<int>();
        var notes = new List<string>();
        var demands = new Dictionary<int, IReadOnlyDictionary<string, int>>
        {
            [1] = DeckScripting.DemandProfile(record, 1),
            [2] = DeckScripting.DemandProfile(record, 2)
        };
        // 引擎没有的卡摆不了，记一笔；抽到它时状态会对不上。
        if (report != null)
            foreach (string id in (step.Draws ?? new List<DrawEntry>()).Select(draw => draw.Card)
                .Concat((step.DeckBottom?.Values ?? Enumerable.Empty<List<string>>()).SelectMany(ids => ids).ToList()))
                if (id != null && ReplayCapture.CardOf(id) == null)
                    report.Notes.Add($"step {s + 1}: the engine does not have card {id} that the record names");
        foreach (int player in new[] { 1, 2 })
        {
            var segment = step.DeckBottomOf(player);
            if (segment == null || segment.Count == 0) continue;
            // 挑选（打出 WW_092）那一步的 deck_bottom 是选择提供出来的次序，第一张在最底下；交换（打出 TSC_908）
            // 那一步是从这一段的上面往下面排，最后一张在最底下。按打出的牌分。
            bool offers = ReplayCapture.SameCard(step.Source?.Card, RecordedGame.FrackingCardId);
            string error = offers
                ? DeckScripting.ScriptBottomOffers(game, Player(game, player), segment, reserved, demands[player], notes)
                : DeckScripting.ScriptBottom(game, Player(game, player), segment, reserved, demands[player], notes);
            if (error != null) return $"p{player}'s deck bottom: {error}";
        }
        // 挑选的回答那一步（上一步打出的是 WW_092）：上一步摆在牌库底的选项还在底段等着按次序结算，先占住。
        // 不占的话顶部清单里一张同名的牌会把它挪到顶上（见 DeckScripting.ReserveBottom）。
        if (step.Kind == "choice" && s > 0
            && ReplayCapture.SameCard(record.Steps[s - 1].Source?.Card, RecordedGame.FrackingCardId))
        {
            foreach (int player in new[] { 1, 2 })
            {
                var segment = record.Steps[s - 1].DeckBottomOf(player);
                if (segment != null) DeckScripting.ReserveBottom(Player(game, player), segment, reserved);
            }
        }
        foreach (int player in new[] { 1, 2 })
        {
            // draws 带第三项的不摆到牌库顶："bottom" 已经由 deck_bottom 摆在牌库底，"deck" 是从牌库中间挑走的（见 DeckPick）。
            // 记录方把「牌库→战场」的不经过手的召唤（亡语从牌库召唤、抽到即召唤的复本）也按牌库前后差补记成
            // 抽牌。引擎自己写的记录带牌表、发牌次序确定，这一步的自然执行本来就会送出同一张——把它摆上牌库顶
            // 反而改了牌序，同一步里的随机召唤就抽中别的了（泰坦记录重放坐实：食物大战主菜的亡语）。
            // 认法：这张牌在下一段状态里在这一方战场上而不在这方手里。引擎记录的手牌逐格点名，认得出；
            // 日志记录的对手手牌全是 null 认不出，照旧摆顶（那边的牌库是占位卡，跟着重试梯子走）。
            var after = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
            var tops = new List<string>();
            foreach (var entry in step.DrawsOf(player).Where(entry => entry.Tag == null))
            {
                if (IsEngineRecord(record) && entry.Card != null && after?.Player(player)?.Hand is List<string> nextHand
                    && nextHand.Count > 0 && nextHand.All(id => id != null) && !nextHand.Contains(entry.Card)
                    && after.Player(player)?.Board?.Any(m => ReplayCapture.SameCard(m.Card, entry.Card)) == true)
                    continue;   // 牌库→战场的召唤：不摆，确定的执行自己会送
                tops.Add(entry.Card);
            }
            if (tops.Count == 0 && Player(game, player).Hero.Weapon?.Card.Id == "SCH_259"
                && SphereTop(record, s, player) is string top)
            {
                tops.Add(top);
                notes.Add($"p{player} keeps {top} with Sphere of Sapience on the following draw");
            }
            if (tops.Count == 0) continue;
            string error = DeckScripting.ScriptTop(game, Player(game, player), tops, reserved, demands[player], notes);
            if (error != null) return $"p{player}'s deck top: {error}";
        }
        foreach (string note in notes)
            report?.Notes.Add($"step {s + 1}: {note}");
        return null;
    }
}
