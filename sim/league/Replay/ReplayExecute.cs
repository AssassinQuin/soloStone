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
using static LeagueSim.ReplayMatch;
using static LeagueSim.ReplaySubstitute;

namespace LeagueSim;

internal static class ReplayExecute
{
    // 执行一步（状态已经比过、快照已经拍过）：摆牌库、补手牌、找到合法的决定、执行、答这一步里带着的选择。
    // 返回 null 表示走通了；report 为 null 时不记发现。
    internal static string ExecuteStep(Game game, ReplayRecord record, int s, ReplayReport report, Action<ReplayDecision> onDecision,
        int altAnswer = 0)
    {
        var step = record.Steps[s];
        int number = s + 1;
        try
        {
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
            // 泰坦激活的分支没有记录（旧格式记录不带 branch、对手的块步也带不上）：老口径按首个可用的技能猜，
            // 猜错耗一串。改成从记录的后续状态反推：每个候选技能在克隆上走一遍，能走到记录下一段状态的算它
            // （证据 game-2026_12_11_08_46_21-07 第 50 步、12_08_18_56_32-13 第 53 步：引擎的技能和记录差一截）。
            if (task is TitanTask guessed && step.Branch == null && step.PickedCard == null
                && src?.Zone == "PLAY" && src.Kind == "MINION")
            {
                var candidates = legal.OfType<TitanTask>()
                    .Where(t => t.Controller == Player(game, step.Actor) && t.Source == guessed.Source).ToList();
                if (candidates.Count > 1)
                {
                    var verified = VerifiedTitan(game, record, s, candidates);
                    if (verified != null)
                    {
                        task = verified;
                        NoteOnce(report, $"titan ability {verified.Ability.Id}@{s}", $"step {number}: p{step.Actor}'s titan"
                            + $" {guessed.Source?.Card?.Id} uses {verified.Ability.Id} — the record does not name the"
                            + " ability, it was verified against the record's next state");
                    }
                }
            }
            // 采样钩子：这一步的决定已经对上（局面已校齐、动作已找到），观察和答案都从这一刻取。
            // 决定带局面快照、Act 成功之后才发：引擎拒绝的动作不留样——先发后执行会让第一次被拒的
            // 答案留在样本里，重试成功的好样本反被按步去重丢弃（外审指出的漏样口）；重试路径的
            // walked 收集（成功才发）是同一条语义。快照只在真有采样钩子时付（重放转换/建议报告）。
            ReplayDecision decision = onDecision == null ? null
                : new ReplayDecision(game.CloneExact(), step.Actor, task, legal, false, step, s)
                    { BlankPlay = Runner.BlankId(task) != null };
            // 挖底这类「选项替身绑着牌库真身」：答案落下那一刻效果就读真身，先把真身换成点名的牌。
            if (adoptEntity.HasValue)
                PrepareBoundEntity(game, Player(game, step.Actor), adoptEntity.Value, adoptWant);
            var before = BoardIds(game);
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
            // altAnswer > 0 时本地玩家的挂起分支选择也照换答答（TryForcedSummon 的换答合流）：真实对局的
            // 分支选择如果没成步（选中的分支本身不开发现，古神的军团那类），记录里就没有 choice 步，
            // 本地玩家也照常答——这一路只在换答重试的克隆上走（alt 0 的主流程照旧不动本地玩家的选择）。
            if (!IsEngineRecord(record) && step.Kind != "choice"
                && (step.Actor != record.LocalPlayer || ownHand || altAnswer > 0 || step.Branch != null))
            {
                for (int round = 0; round < 4 && HasPendingChoice(game); round++)
                {
                    var offers = Runner.Legal(game).OfType<ChooseTask>()
                        .Where(t => t.Controller.Choice?.ChoiceType is ChoiceType.GENERAL or ChoiceType.TARGET)
                        .Where(t => NumberOf(game, t.Controller) == step.Actor).ToList();
                    if (offers.Count == 0) break;
                    string CardOfOffer(ChooseTask offer) => offer.Choices.Count != 0 && game.IdEntityDic.ContainsKey(offer.Choices[0])
                        ? game.IdEntityDic[offer.Choices[0]].Card.Id : "?";
                    // 第一轮照记录答：分支激活用 branch（日志 SendOption 的 selectedSubOption），普通选择用
                    // pick。后续轮（分支带的目标选择那一段）：本地玩家只答 TARGET 型里记录点名的目标牌
                    // （B2/B3），答不了留给它自己的 choice 步；对手照记录的目标牌挑，没有目标就 blind 答重试
                    // 那一项——对手的选择日志里多半没揭晓，也没有自己的 choice 步。
                    string want = round == 0
                        ? (ownHand ? step.Target.Card : (step.Branch ?? step.PickedCard))
                        : step.Target?.Card;
                    bool swapped = false;
                    int offerEntity = 0;
                    ChooseTask chosen;
                    if (round > 0 && step.Actor == record.LocalPlayer)
                    {
                        // 本地玩家的后续轮（恩佐斯那类分支激活：分支选择答完还挂着第二轮的目标选择）：
                        // 只答 TARGET 型、且记录的目标牌就在选项里的；发现那类的 GENERAL 选择不动——它
                        // 有自己的 choice 步，blind 答第一项会把那一步偷走。答不了就把挂着的选择留给它。
                        string targetCard = step.Target?.Card;
                        if (Player(game, step.Actor).Choice?.ChoiceType != ChoiceType.TARGET || targetCard == null
                            || offers.All(offer => !ReplayCapture.SameCard(CardOfOffer(offer), targetCard)))
                        {
                            NoteOnce(report, $"fold round {round} p{step.Actor}@{number}",
                                $"step {number}: round {round + 1} of the choices this action opened is left pending;"
                                + " the record's own choice step answers it");
                            break;
                        }
                        chosen = offers.First(offer => ReplayCapture.SameCard(CardOfOffer(offer), targetCard));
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
                        if (chosen == null)
                        {
                            // 记录的 branch 不是这轮挂起的选择的答案（泰坦激活那类：branch 是技能号，技能的
                            // 效果随后自己开选择）：不占位、不换牌——blind 答第一项再把技能牌换上去只会污染
                            // 局面（技能牌不是任何区里的实体），记录自己的 choice 步会来答，留着不动。
                            if (round == 0 && !ownHand && step.Branch != null)
                            {
                                NoteOnce(report, $"branch {want}", $"step {number}: the record's branch {want} is not among"
                                    + $" the engine's offers [{string.Join(", ", offers.Select(CardOfOffer))}]; the pending"
                                    + " choice is left for the record's own choice step to answer");
                                break;
                            }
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
        return null;
    }

    // 泰坦的技能没有记录（旧格式记录不带 branch）：每个候选在克隆上从这一步之前走一遍，能走到记录
    // 下一段状态的算它。
    private static TitanTask VerifiedTitan(Game game, ReplayRecord record, int s, List<TitanTask> candidates)
    {
        var next = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
        if (next == null || IsEngineRecord(record) || candidates[0].Source == null) return null;
        int actor = record.Steps[s].Actor;
        int sourceId = candidates[0].Source.Id;
        foreach (var candidate in candidates)
        {
            Game clone;
            try { clone = game.CloneExact(); }
            catch (Exception caught) when (caught is NotSupportedException or InvalidOperationException) { return null; }
            try
            {
                // 候选任务绑着原局的实体：克隆上按技能牌的卡牌 ID 对回同一份。
                var cloneTasks = Runner.Legal(clone).OfType<TitanTask>()
                    .Where(t => t.Controller == Player(clone, actor) && t.Source != null && t.Source.Id == sourceId).ToList();
                var pick = cloneTasks.FirstOrDefault(t => ReplayCapture.SameCard(t.Ability.Id, candidate.Ability.Id));
                if (pick == null || !Runner.Act(clone, pick)) continue;
                SettleChoices(clone, actor, record, s);
                if (CompareState(clone, next, record.LocalPlayer, null, true).Count == 0) return candidate;
            }
            catch (Exception caught) when (caught is InvalidOperationException or ArgumentException
                or NullReferenceException or InvalidCastException) { continue; }
        }
        return null;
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

    private static string ScriptDecks(ReplayRecord record, int s, Game game, ReplayReport report)
    {
        var step = record.Steps[s];
        var reserved = new HashSet<int>();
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
                ? DeckScripting.ScriptBottomOffers(game, Player(game, player), segment, reserved)
                : DeckScripting.ScriptBottom(game, Player(game, player), segment, reserved);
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
            if (tops.Count == 0) continue;
            string error = DeckScripting.ScriptTop(game, Player(game, player), tops, reserved);
            if (error != null) return $"p{player}'s deck top: {error}";
        }
        return null;
    }
}
