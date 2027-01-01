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
using static LeagueSim.ReplayResync;
using static LeagueSim.ReplayExecute;

namespace LeagueSim;

internal static class ReplayRetry
{
    // 一步执行不了或状态对不上时：回到那一步之前的快照，把这一段重做一遍，第一条比过去的流算赢。两类：
    //  - 带着随机的效果（抽样本、发现、洗回）：先试“如数取走 k 个随机数”，再试换一条独立种子的流
    //    （CloneForSimulation，作用等于先取走一大把随机数）；
    //  - 记录里没有牌表，牌库里少了一张该有的牌：从牌库里发现（pick 点名的牌是 deck 里挑走的，见 DeckPick）、
    //    或者自己从牌库里跳出来的牌（见 DeckOuts）。把它补种进牌库，先照原流重做（第一次一个随机数也不取：
    //    这样的牌多是确定性地被带出来的），不对再换流。
    // 重做这一段时每一步之前都重新拍快照：后面各步再要对不上，回到的是这条流上的快照。
    // 返回重做出来的那一局；没有一条流比得过返回 null，调用方手里的那一局不动。
    internal static Game TryRetry(ReplayRecord record, ReplayReport report, List<Snapshot> snapshots,
        int baseStep, int failedStep, (int Player, List<string> Cards)? plant, Action<ReplayDecision> onDecision = null)
    {
        if (baseStep < 0) return null;
        var snapshot = snapshots.FirstOrDefault(snap => snap.StepIndex == baseStep);
        if (snapshot == null) return null;
        if (plant.HasValue && plant.Value.Cards.Any(card => ReplayCapture.CardOf(card) == null)) return null;
        // 校正后仍有不可重建的状态时，补牌只允许保留已经报告的相同差异，不能引入新差异。
        List<string> residual = null;
        if (!IsEngineRecord(record) && plant.HasValue && failedStep == baseStep + 1
            && report.ResyncedSteps.Contains(baseStep + 1) && record.Steps[failedStep].Kind == "choice"
            && DeckPick(record, failedStep).HasValue)
            residual = CompareState(snapshot.Game.CloneExact(), record.Steps[baseStep].State, record.LocalPlayer, null, true);
        var unchanged = WeaponResidual(snapshot.Game, record, report, baseStep, failedStep);
        for (int k = 1; k <= 128; k++)
        {
            Game clone;
            string how;
            if (plant.HasValue)
            {
                var seeded = plant.Value;
                clone = snapshot.Game.CloneExact();
                if (!DeckScripting.PlantBottom(clone, seeded.Player, seeded.Cards,
                    DeckScripting.DemandProfile(record, seeded.Player))) return null;
                BurnRandom(clone, k - 1);
                how = $"{k - 1} random draws burned, [{string.Join(", ", seeded.Cards)}] planted in p{seeded.Player}'s deck";
            }
            else if (k <= 64)
            {
                clone = snapshot.Game.CloneExact();
                BurnRandom(clone, k);
                how = $"{k} random draws burned";
            }
            else
            {
                clone = snapshot.Game.CloneForSimulation(k - 63);
                how = $"reseeded ({k - 63})";
            }
            var taken = new List<Snapshot>();
            // 这一遍试走的决定先收着：只有真被采用的那一遍（换流成功、局面已对上）才发给采样钩子，
            // 试错路上那些没被采纳的克隆局面不该进样本。
            var walked = onDecision == null ? null : new List<ReplayDecision>();
            bool ok = true;
            for (int i = baseStep; ok && i <= failedStep; i++)
            {
                taken.Add(new Snapshot { StepIndex = i, Game = clone.CloneExact() });
                ok = ReplayOneOnClone(ref clone, record, i, walked, acceptedTargets: i == failedStep ? report.BoundTargetSteps : null,
                    residual: i == baseStep ? residual : null, unchanged: unchanged, branchReport: i == failedStep ? report : null);
            }
            if (!ok) continue;
            snapshots.RemoveAll(snap => snap.StepIndex >= baseStep);   // 换了流，后面的快照都是旧局的了
            snapshots.AddRange(taken);
            report.StepsCompared = report.StepsMatched = failedStep + 1;
            report.Retries.Add($"step {failedStep + 1}: matched on retry ({how})");
            if (residual?.Count > 0)
                report.Notes.Add($"step {failedStep + 1}: deck choice replayed from corrected step {baseStep + 1}, its earlier mismatch remains");
            if (walked != null) foreach (var decision in walked) onDecision(decision);
            return clone;
        }
        return null;
    }

    // 记录里没有答案的挂起选择（对手回合开始的「感知宝珠」SCH_259 那类：选择是私有的，日志里没有
    // CHOICE 块，记录就没有这一步），重演照第一项答（「留住牌」），真实对局答的是别的项——下一步
    // 之前武器耐久就对不上（诊断 b 的 game-2026_12_14_19_14_53-17）。把上一步重走一遍，无记录答案的
    // 选择照第 alt+1 项答（ExecuteStep 的 altAnswer），这一步之前能对上就收。只有日志记录走
    // （引擎记录的每个选择记录里都有答案）；至多五遍试走，比随机重试便宜，排在梯子最前面。
    internal static Game TryAlternateAnswer(ReplayRecord record, ReplayReport report, List<Snapshot> snapshots,
        int failedStep, Action<ReplayDecision> onDecision = null)
    {
        if (IsEngineRecord(record) || failedStep <= 0) return null;
        var snapshot = snapshots.FirstOrDefault(snap => snap.StepIndex == failedStep - 1);
        if (snapshot == null) return null;
        // alt 上限 4：克苏恩之眼那类四选（BE_013t1..t5 里 t5 在第 5 项）也盖得住，五遍试走封顶。
        for (int alt = 1; alt <= 4; alt++)
        {
            Game clone = snapshot.Game.CloneExact();
            var walked = onDecision == null ? null : new List<ReplayDecision>();
            if (!ReplayOneOnClone(ref clone, record, failedStep - 1, walked, alt)) continue;
            // 选择要是那一步末尾还挂着（开在回合滚动里），照 alt 答掉再比。
            bool answered = true;
            for (int i = 0; i < 4 && HasPendingChoice(clone); i++)
            {
                var legal = Runner.Legal(clone).OfType<ChooseTask>().ToList();
                var offer = legal.Count > alt ? legal[alt] : legal.FirstOrDefault();
                if (offer == null || !Runner.Act(clone, offer)) { answered = false; break; }
            }
            if (!answered) continue;
            // 古神激活的落位采纳（换答路上）：换答执行完，召唤/亡语级联的落位可能是纯次序差——军团分支
            // （BE_017t5）引擎把死了的亡语随从召在场尾，零售（patch 37.2 修过「Army of N'Zoth 的随从召唤
            // 在错误的位置」，记录是修复后的行为）落在恩佐斯身旁：先照记录把棋盘次序对齐再比，不然换对了
            // 分支也过不了比较（老格式记录的分支没记，就是靠这一路找到军团的）。只认上一步是古神本体的
            // 激活（OldGodRules.Catalog），别的步不碰；试走阶段不记发现，没采纳的流不在报告里留话。
            var activation = record.Steps[failedStep - 1].Source;
            bool reordered = false;
            if (activation != null && activation.Zone == "PLAY" && activation.Kind == "MINION"
                && OldGodRules.Catalog(activation.Card).Length != 0)
                foreach (int p in new[] { 1, 2 })
                    reordered |= AdoptBoardOrder(Player(clone, p), p,
                        record.Steps[failedStep].State?.Player(p)?.Board, null, $"step {failedStep + 1}");
            var taken = new List<Snapshot> { new Snapshot { StepIndex = failedStep - 1, Game = snapshot.Game.CloneExact() } };
            // 这一步开始之前的快照也存住（TryRetry 的 taken 同款）：老格式记录一连串激活、每步的分支都要
            // 换答试，下一段梯子拿它作底。
            taken.Add(new Snapshot { StepIndex = failedStep, Game = clone.CloneExact() });
            // 后继若也是独立选择，先照它自己的默认答案走，不连带改答。
            int nextAnswer = record.Steps[failedStep].Kind == "choice" ? 0 : alt;
            if (!ReplayOneOnClone(ref clone, record, failedStep, walked, nextAnswer, report.BoundTargetSteps,
                finalReport: report, branchReport: report)) continue;
            snapshots.RemoveAll(snap => snap.StepIndex >= failedStep - 1);
            snapshots.AddRange(taken);
            report.StepsCompared = report.StepsMatched = failedStep + 1;
            report.Retries.Add($"step {failedStep + 1}: matched on retry (a choice the record has no answer for was answered"
                + $" with option {alt + 1})"
                + (reordered ? "; the activation's board landing was re-ordered to the record's" : ""));
            if (walked != null) foreach (var decision in walked) onDecision(decision);
            return clone;
        }
        return null;
    }

    // 随机召唤的烧随机数搜索撞不中大池：记录与重演同一副卡表，记录里被召出的那张必然在池里，只是
    // 64 次烧加 65 次重播种的样本量在几百张的池里碰不到它（恩佐斯批次 25 张可收集卡进池后
    // league-replay 的 seed 103 第 81 步就是这一类）。走强制：把上一步执行出来，对「上一步之前不在场上、
    // 这一步才出现」的位置，把随从按记录换成记录里那张（ChangeEntity，新到的随从没有附着 enchantment），
    // 再照常比这一步。只有「全部差异都落在这样的新位置上」才收——每个出的位置先要有 card 一行，同位置
    // 其余属性行当它跟着卡走；换完这一步仍对不上（记录里还有附着加成之类）就放弃，照常报差异。
    internal static Game TryForcedSummon(ReplayRecord record, ReplayReport report, List<Snapshot> snapshots, int s,
        Action<ReplayDecision> onDecision = null)
    {
        if (s <= 0) return null;
        var snapshot = snapshots.FirstOrDefault(snap => snap.StepIndex == s - 1);
        if (snapshot == null) return null;
        var unchanged = WeaponResidual(snapshot.Game, record, report, s - 1, s);
        // 上一步是随机召唤（池大了以后烧随机数撞不中记录那张）：同 TryRetry 的搜索，只是判定放宽到
        // 「这一步执行完，与记录的差异全部落在「这一步新到的位置」上」——每个出的位置先要有 card 一行
        // （diff 文本里棋盘下标是 1 基），同位置其余属性行当它跟着卡走；新到 = 上一步之前的位置上没有随从。
        // 找到一条这样的流就把新到的随从按记录换卡（ChangeEntity，新到的随从没有附着 enchantment），再照常
        // 比这一步；换完仍对不上（记录里还有附着加成之类）就试下一条流，全部不行就照常报差异。
        string declined = null;   // 第一条流的拒绝原因：全败时记一笔（这些形状的差异为什么不收，要能查）
        // 换答与强制合流（ game-2026_12_16_19_43_12-28 第 25 步）：上一步要是一次记录没有
        // 答案的分支选择（古神激活那类），只换卡不换答时下一步的技能序列还是错位的——恩佐斯的军团分支
        // 没答对，后面的激活就对不上。alt 0 是照旧的「不换答」，1..4 照 TryAlternateAnswer 的次序换一项。
        // 每档 alt 只试 16 条流：换过答之后召唤的结果本来就要被强制成记录的候选，烧随机数只为别的
        // 随机（伤害掷点那类）留一点余地。
        for (int alt = 0; alt <= 4; alt++)
        for (int k = 0; k < (alt == 0 ? 128 : 16); k++)
        {
            Game clone;
            if (k <= 64)
            {
                clone = snapshot.Game.CloneExact();
                BurnRandom(clone, k);
            }
            else
            {
                clone = snapshot.Game.CloneForSimulation(k - 64);
            }
            // 试走先收下 ExecuteStep 拍好的动作前快照，采纳后才发。
            var walked = onDecision == null ? null : new List<ReplayDecision>();
            Action<ReplayDecision> collect = walked == null ? null : walked.Add;
            string error;
            try { error = ExecuteStep(clone, record, s - 1, null, collect, alt); } catch { continue; }
            if (error != null) { declined ??= $"re-executing the previous step failed: {error}"; continue; }
            if (!IsEngineRecord(record))
            {
                int actor = record.Steps[s - 1].Actor;
                AlignSummonSurvivors(Player(snapshot.Game, actor), Player(clone, actor),
                    record.Steps[s].State?.Player(actor)?.Board);
            }
            var diffs = CompareState(clone, record.Steps[s].State, record.LocalPlayer, null, !IsEngineRecord(record));
            if (unchanged != null) diffs.RemoveAll(unchanged.Contains);
            var countShort = new Dictionary<int, int>();
            var recorded = new Dictionary<(int Player, int Slot), string>();
            var statSlots = new HashSet<(int Player, int Slot)>();
            var mana = new List<string>();
            bool shaped = true;
            foreach (string diff in diffs)
            {
                // 「战场少了几只」记下来（补进来的格数要对得上）；手牌/牌库/费用的张数行留给换完卡之后的
                // SettleCounts（召唤吃掉的牌库张数照记录凑上）；其余非战场的行照旧放弃——真引擎差异不抹。
                var count = Regex.Match(diff, @"^p([12])\.board engine (\d+) minions vs record (\d+)$");
                if (count.Success)
                {
                    int have = int.Parse(count.Groups[2].Value);
                    int want = int.Parse(count.Groups[3].Value);
                    if (want > have) countShort[int.Parse(count.Groups[1].Value)] = want - have;
                    else shaped = false;
                    if (!shaped) declined ??= "the engine's board has extra minions the record does not have: " + diff;
                    continue;
                }
                // 法力行不挡强制召唤：对手的付价常是重演看不见的效果给的（含蓄价格那一族），召唤格的采纳
                // 不该被它挡住（game-2026_12_10_09_03_57-07 第 28 步：肮脏老鼠的战吼召唤，法力行和召唤格
                // 一起来）。收下的法力行在采纳之后单独记一笔，照旧算账。
                // 只放宽日志记录：引擎自己写的记录里付价是确定的，法力行跟着召唤格一起来只能是真差异——
                // 放过它，「少一步」的坏记录（league-replay 删一步）会被这边把记录点名的随从强召出来、
                // 法力差推迟一步才报（三红之一）：引擎记录的法力行照旧大声报。
                if (IsManaRow(diff) && !IsEngineRecord(record)) { mana.Add(diff); continue; }
                if (Reconcilable(diff)) continue;
                var m = Regex.Match(diff, @"^p([12])\.board\[(\d+)\]\.([a-z_]+) engine (.*) vs record (.*)$");
                if (!m.Success)
                {
                    shaped = false;
                    declined ??= "a difference outside the board slots stays loud: " + diff;
                    break;
                }
                var key = (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value) - 1);   // diff 文本是 1 基
                if (m.Groups[3].Value == "card") recorded[key] = m.Groups[5].Value;
                else if (!IsEngineRecord(record)) statSlots.Add(key);   // 卡对得上、只有数字差的格（采纳前先记账）
            }
            if (!shaped) continue;
            // 没有逐格的 card 行、只有「战场少了几只」时（召唤效果在占位牌库里一只都召不出来——TOY_518 这类）：
            // 记录的战场和引擎的战场按卡牌 ID 左对齐抵消，剩下的就是从牌库里出来、该补进的那几格。
            if (recorded.Count == 0 && countShort.Count != 0)
            {
                foreach (int p in countShort.Keys.ToArray())
                {
                    var have = Multiset(Player(clone, p).BoardZone.Slots.Select(slot => slot.Card.Id));
                    var want = record.Steps[s].State?.Player(p)?.Board ?? new List<MinionState>();
                    int found = 0;
                    for (int i = 0; i < want.Count; i++)
                    {
                        if (have.TryGetValue(want[i].Card, out int n) && n > 0) { have[want[i].Card] = n - 1; continue; }
                        if (ReplayCapture.CardOf(want[i].Card) == null) { shaped = false; break; }
                        recorded[(p, i)] = want[i].Card;
                        found++;
                    }
                    if (shaped && found != countShort[p]) shaped = false;
                    if (!shaped) break;
                }
            }
            if (!shaped) continue;
            if (recorded.Count == 0) { declined ??= "no per-slot card rows to replace (the divergence is only count rows)"; continue; }
            if (recorded.Count > 4) { declined ??= $"more than four slots differ ({recorded.Count})"; continue; }
            // 这一位置「换过人」才算召唤落位：上一步之前该位置为空，或原占位者在这张记录状态里已经不在了
            // （亡语召唤填的是死掉那只腾出的位置，AGENTS.md 的坑），两条都允许；补进来的格位置本来就没有，
            // 天然算「换过人」。
            bool replaced = recorded.Keys.All(key =>
                record.Steps[s - 1].State.Player(key.Item1)?.Board is not List<MinionState> before
                    || key.Item2 >= before.Count
                    || record.Steps[s].State.Player(key.Item1)?.Board is not List<MinionState> afterBoard
                    || key.Item2 >= afterBoard.Count
                    || !ReplayCapture.SameCard(before[key.Item2].Card, afterBoard[key.Item2].Card));
            if (!replaced) { declined ??= "the differing slot was not newly occupied (the pre-step board already held that slot's card)"; continue; }
            // 逐格换卡/补卡按位置从左到右：补进来的几格要按次序落位（字典的次序没有保证）。
            foreach (var (key, card) in recorded.OrderBy(pair => pair.Key.Item1).ThenBy(pair => pair.Key.Item2))
            {
                var definition = ReplayCapture.CardOf(card) ?? ReplayCapture.CardOf(card.Replace("CORE_", ""));
                var controller = Player(clone, key.Item1);
                var board = controller.BoardZone;
                // 差异文本里的棋盘下标是物理位（含地标）：地标模式下区域下标器数的是随从、会错位/越界，
                // 必须走 GetSlot（seed 103 第 81 步：地标在场，强制换卡全部被静默拒绝）。
                if (definition == null) { shaped = false; declined ??= "the record's card is not in the engine: " + card; break; }
                var recordBoard = record.Steps[s].State?.Player(key.Item1)?.Board;
                MinionState wantMinion = recordBoard != null && key.Item2 < recordBoard.Count ? recordBoard[key.Item2] : null;
                if (key.Item2 < board.SlotCount)
                {
                    var victim = board.GetSlot(key.Item2);
                    // 强制换卡是「同一召唤事件换候选」，不是真变身；换上的是替身，替身的可见状态照记录摆
                    // （owner 的裁决 #2：攻血、旗标、失调以记录为准，下面的发现行注明）。
                    ReplaceSummonCandidate(controller, victim, definition, wantMinion);
                    WakePlantedMinion(board, record, s, key.Item1, key.Item2, wantMinion);
                }
                else
                {
                    // 引擎一只都没召出来（占位牌库里没有候选）：按记录补进那一格。进场走战场区自己的 Add：
                    // 光环照常生效，召唤和进场触发不跑（ResyncBoard 同一条路）；数字照记录摆。
                    var entity = Entity.FromCard(controller, definition);
                    if (entity is BoardObject location) controller.BoardZone.Add(location, key.Item2);
                    else controller.BoardZone.Add((Minion)entity, key.Item2);
                    if (wantMinion != null && board.GetSlot(key.Item2) != null) Fit(board.GetSlot(key.Item2), wantMinion);
                    WakePlantedMinion(board, record, s, key.Item1, key.Item2, wantMinion);
                }
            }
            if (!shaped) continue;
            // 没有 card 行的属性行（那一格卡牌本来就对得上、只是攻血/旗标差——召唤带进来的在手加成那类，
            // 重演看不见）：两边的棋盘是同一批随从（张数一样、卡牌多重集一样）时照记录贴上——同一批随从，
            // 数字差只能来自重演方补不回的加成；棋盘上有引擎多出来的随从时数字差可能是真引擎差异，不贴，
            // 照旧报出去。只放宽日志记录：引擎自己写的记录数字是确定的，属性行跟着换格走（Fit）就够了。
            if (statSlots.Count != 0 && countShort.Count == 0 && !IsEngineRecord(record))
            {
                bool sameBatch = true;
                foreach (int p in new[] { 1, 2 })
                {
                    var have = Multiset(Player(clone, p).BoardZone.Slots.Select(slot => slot.Card.Id));
                    var want = record.Steps[s].State?.Player(p)?.Board ?? new List<MinionState>();
                    foreach (var pair in Multiset(want.Select(minion => minion.Card)))
                        if (!have.TryGetValue(pair.Key, out int n) || n < pair.Value) { sameBatch = false; break; }
                    if (!sameBatch) break;
                }
                if (!sameBatch) { declined ??= "a stat-only slot stays loud (the boards are not the same batch of minions)"; continue; }
                foreach (var key in statSlots.OrderBy(key => key.Item1).ThenBy(key => key.Item2))
                {
                    var recordBoard = record.Steps[s].State?.Player(key.Item1)?.Board;
                    if (recordBoard == null || key.Item2 >= recordBoard.Count) continue;
                    var entity = Player(clone, key.Item1).BoardZone.GetSlot(key.Item2);
                    if (entity != null) Fit(entity, recordBoard[key.Item2]);
                }
            }
            SettleCounts(clone, record, s, null);   // 召唤吃掉的牌库张数照记录凑上（TOY_518 的 deck −2）
            var after = new Snapshot { StepIndex = s, Game = clone.CloneExact() };
            if (!ReplayOneAllowingMana(ref clone, record, s, walked, mana, report.BoundTargetSteps, unchanged)) { declined ??= "after the forced swap the re-executed step still diverged"; continue; }
            snapshots.RemoveAll(snap => snap.StepIndex >= s - 1);
            snapshots.Add(new Snapshot { StepIndex = s - 1, Game = snapshot.Game.CloneExact() });
            snapshots.Add(after);
            report.StepsCompared = report.StepsMatched = s + 1;
            report.Retries.Add($"step {s + 1}: random summon(s) forced to the record's candidate(s)"
                + $" ({string.Join(", ", recorded.Values.Distinct())})"
                + (alt > 0 ? $"; a choice the record has no answer for was answered with option {alt + 1}" : ""));
            if (mana.Count != 0)
                NoteOnce(report, $"forced mana {s}", $"step {s + 1}: the mana row(s) ({string.Join("; ", mana)}) stay as"
                    + " the engine has them (the price came from an effect the replay cannot see); the random"
                    + " summon(s) were still forced to the record's candidate(s)");
            if (statSlots.Count != 0 && countShort.Count == 0 && !IsEngineRecord(record))
                NoteOnce(report, $"forced stats {s}", $"step {s + 1}: the bodies of the same batch of minions were fitted"
                    + " to the record's numbers (the summon carried hand-time buffs the replay cannot see)");
            if (walked != null) foreach (var decision in walked) onDecision(decision);
            return clone;
        }
        if (declined != null)
            NoteOnce(report, $"forced declined {s}", $"step {s + 1}: the forced-summon ladder declined every stream;"
                + " the first stream's reason: " + declined);
        return null;
    }

    /// <summary>换掉随机召唤的占位候选时，保留召唤效果已设定且记录确认的身材与伤势。</summary>
    internal static void ReplaceSummonCandidate(Controller owner, IPlayable victim, Card definition, MinionState want)
    {
        // 真变形会清除身材。只有攻血都经效果改写、且与当前记录一致时才沿用旧的伤害值。
        int? damage = victim is Minion m && want is { Silenced: false } && !m.IsSilenced
            && m.AttackDamage == want.Attack && m.Health == want.Health && m.Health > 0
            && m.BaseHealth != m.Card.Health && m.AttackDamage != m.Card.ATK
            && DeckScripting.IsFillerId(m.Card.Id) ? m.Damage : null;
        var replacement = Generic.ChangeEntityBlock(owner, victim, definition, true);
        if (replacement == null || want == null) return;
        if (damage.HasValue && replacement is Minion copy)
        {
            int maximum = want.Health + damage.Value;
            copy.BaseHealth = maximum;
            int aura = copy.BaseHealth - maximum;
            if (aura != 0) copy.BaseHealth = maximum - aura;
            copy.Damage = damage.Value;
        }
        Fit(replacement, want);
    }

    /// <summary>补随机召唤前按原实体顺序对齐留场随从，避免把挪位误判为换卡。</summary>
    internal static void AlignSummonSurvivors(Controller before, Controller after, List<MinionState> want)
    {
        var board = after.BoardZone;
        if (want == null || board.SlotCount != want.Count || board.SlotCount != board.Count
            || before.BoardZone.SlotCount != before.BoardZone.Count || before.BoardZone.Count >= board.Count) return;
        var old = before.BoardZone.ToArray();
        if (!old.Any(m => OldGodRules.HasAbilities(m) || m.HasUsedTitanAbility
            || m.IsRush && !m.AttackableByRush && want.Count(w => w.Card == m.Card.Id) > old.Count(o => o.Card.Id == m.Card.Id)))
            return;
        var survivors = board.Where(m => old.Any(o => o.Id == m.Id)).ToArray();
        if (!survivors.Select(m => m.Id).SequenceEqual(old.Select(m => m.Id))) return;

        // 从左和从右匹配得到相同的格位，才有唯一的保序映射。先验完全部位置再交换。
        bool Matches(int i, int slot) => want[slot].Kind == "MINION" && survivors[i].Card.Id == old[i].Card.Id
            && want[slot].Card == old[i].Card.Id && want[slot].Health == survivors[i].Health
            && want[slot].Attack == survivors[i].AttackDamage
            && (!OldGodRules.HasAbilities(survivors[i]) || want[slot].Exhausted == survivors[i].IsExhausted);
        var slots = new int[old.Length];
        int pos = 0;
        for (int i = 0; i < old.Length; i++)
        {
            while (pos < want.Count && !Matches(i, pos)) pos++;
            if (pos == want.Count) return;
            slots[i] = pos++;
        }
        pos = want.Count - 1;
        for (int i = old.Length - 1; i >= 0; i--)
        {
            while (pos >= 0 && !Matches(i, pos)) pos--;
            if (pos-- != slots[i]) return;
        }
        for (int i = 0; i < old.Length; i++)
            if (board[slots[i]] != survivors[i]) board.Swap(board[slots[i]], survivors[i]);
    }

    /// <summary>在克隆上验证匿名药水配方，只接受原手牌格、目标和下一可见状态都一致的打法。</summary>
    internal static Game FitPotion(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        var step = record.Steps[s];
        if (step.Source is not { Zone: "HAND", Card: "JAIL_504t3p", Pos: > 0 } src
            || src.Player != step.Actor || src.Kind != "SPELL" || step.Kind is not ("option" or "block")
            || step.Block != "PLAY" || step.Actor != record.LocalPlayer || IsEngineRecord(record)) return null;
        var next = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
        var hand = Player(game, step.Actor).HandZone;
        int slot = src.Pos - 1;
        if (next?.Turn != step.Turn || next.P1?.Hero == null || next.P2?.Hero == null
            || slot >= hand.Count || hand[slot].Card.Id != src.Card
            || step.State?.Player(step.Actor)?.Hand?.ElementAtOrDefault(slot) != src.Card) return null;

        // 同一模板的各瓶成分独立。先验证原配方，避免把能正常重演的动作改成推断。
        bool Matches(Game trial)
        {
            var held = Player(trial, step.Actor).HandZone[slot];
            var legal = Runner.Legal(trial);
            if (ReplayMatch.FindTask(trial, legal, record, s, out var task, out _, out _, 0) != null
                || task is not PlayCardTask play || play.Source != held
                || (play.ActionTarget == null) != (step.Target == null)) return false;
            return ExecuteStep(trial, record, s, null, null) == null
                && !HasPendingChoice(trial) && CompareState(trial, next, record.LocalPlayer, null, true).Count == 0;
        }
        if (Matches(game.CloneExact())) return null;
        var parts = Cards.FromId(src.Card).Entourage.Select(Cards.FromId).ToArray();
        var recipes = (from first in parts from second in parts
                       where first != null && second != null && first != second
                       let potion = GeneratedDefinitionRules.Potion(first, second)
                       where potion.MustHaveTargetToPlay == (step.Target != null)
                       select (first, second, potion)).ToList();
        // 配方可能含随机复活。优先尝试实际随机流，所有配方共享重试上限。
        int attempts = 0;
        for (int burn = 0; burn < 8; burn++)
            foreach (var (first, second, potion) in recipes)
            {
                if (++attempts > 128) return null;
                var candidate = game.CloneExact();
                var owner = Player(candidate, step.Actor);
                Generic.ChangeEntityBlock(owner, owner.HandZone[slot], potion, false);
                BurnRandom(candidate, burn);
                if (!Matches(candidate.CloneExact())) continue;
                report.InferredPotionSteps.Add(s + 1);
                report.RetriedSteps.Add(s + 1);
                report.Retries.Add($"step {s + 1}: inferred potion at hand position {src.Pos}, "
                    + $"compatible ingredients {first.Id} + {second.Id}, {burn} random draws burned");
                return candidate;
            }
        return null;
    }

    /// <summary>末步没有后继比较点，匿名局只重试随机流，完整终态与胜者都吻合才采纳。</summary>
    internal static Game RetryFinal(ReplayRecord record, ReplayReport report, List<Snapshot> snapshots, int winner)
    {
        int n = record.Steps.Count;
        if (n == 0 || record.Final == null || IsEngineRecord(record) || record.Decks != null
            || report.SkippedSteps.Contains(n) || report.ResyncedSteps.Contains(n)
            || report.RetriedSteps.Contains(n) || report.DeferredSteps.Contains(n)
            || report.BoundTargetSteps.Contains(n) || record.Steps[^1].State == null) return null;
        var snapshot = snapshots.LastOrDefault(t => t.StepIndex == n - 1);
        if (snapshot == null || CompareState(snapshot.Game, record.Steps[^1].State,
            record.LocalPlayer, null, true).Count != 0) return null;

        // 从动作前快照重算，不再提交已经记录过的决定。不补牌、不改目标、不校正终局字段。
        for (int burn = 1; burn <= 64; burn++)
        {
            var trial = snapshot.Game.CloneExact();
            BurnRandom(trial, burn);
            if (ExecuteStep(trial, record, n - 1, null, null) != null || HasPendingChoice(trial)) continue;
            int result = trial.Player1.PlayState == PlayState.WON ? 1 : trial.Player2.PlayState == PlayState.WON ? 2 : 0;
            if (result != winner || result != 0 && result != record.Result?.Winner
                || CompareState(trial, record.Final, record.LocalPlayer, null, true).Count != 0) continue;
            report.RetriedSteps.Add(n);
            report.Retries.Add($"step {n}: verified final state after burning {burn} random draws");
            report.RedoneSteps++;
            report.StepsClean--;
            if (!report.InferredRewindSteps.Contains(n) && !report.InferredMagneticSteps.Contains(n)
                && !report.InferredPotionSteps.Contains(n)) report.FirstPassActions--;
            return trial;
        }
        return null;
    }

    // 取走 k 个随机数。Game.Random 是引擎内部属性，这里用一处受控的反射拿到；引擎更新时这里会显式抛错，不会悄悄算错。
    internal static void BurnRandom(Game game, int draws)
    {
        if (draws <= 0) return;
        var random = RandomSource(game);
        for (int i = 0; i < draws; i++) random.Next();
    }

    internal static Util.DeepCloneableRandom RandomSource(Game game)
    {
        var property = typeof(Game).GetProperty("Random", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("the engine no longer exposes its random source (Game.Random)");
        if (property.GetValue(game) is not Util.DeepCloneableRandom random)
            throw new InvalidOperationException("the engine's random source is not Util.DeepCloneableRandom");
        return random;
    }

    // 日志只记录武器已用耐久。跨一步重试只沿用校正后仍存在、且武器与读数均未变化的原差异。
    internal static HashSet<string> WeaponResidual(Game game, ReplayRecord record, ReplayReport report, int start, int end)
    {
        if (IsEngineRecord(record) || end != start + 1 || report.Ignored.Count == 0) return null;
        var before = record.Steps[start].State;
        var after = record.Steps[end].State;
        HashSet<string> residual = null;
        foreach (int p in new[] { 1, 2 })
        {
            string field = $"p{p}.weapon.durability";
            if (!report.Ignored.Contains(field) || before?.Player(p)?.Weapon is not { Durability: < 0 } old
                || after?.Player(p)?.Weapon is not { } next || old.Card != next.Card || old.Durability != next.Durability
                || old.Attack != next.Attack || Player(game, p).Hero.Weapon?.Card.Id != old.Card) continue;
            foreach (string diff in CompareState(game, before, record.LocalPlayer, null, true))
                if (diff.StartsWith(field + " engine ", StringComparison.Ordinal))
                    (residual ??= new HashSet<string>()).Add(diff);
        }
        return residual;
    }

    // 在克隆上把一步完整走一遍（比状态、摆牌库、执行）。克隆上不写报告，行不行只看结果。
    // sample 非空时这一步的决定收进它（TryRetry 的试走：采纳与否定了才知道，先收后发）。
    private static bool ReplayOneOnClone(ref Game clone, ReplayRecord record, int s, List<ReplayDecision> sample = null, int altAnswer = 0,
        SortedSet<int> acceptedTargets = null, List<string> residual = null, HashSet<string> unchanged = null,
        ReplayReport finalReport = null, ReplayReport branchReport = null)
    {
        // 正常执行延后比较挂起的选择，重试也必须使用相同的快照边界。
        var diffs = new List<string>();
        if (IsEngineRecord(record) || record.Steps[s].Kind != "choice" || !HasPendingChoice(clone))
            clone = CompareBefore(clone, record, s, null, out diffs) ?? clone;
        if (unchanged != null) diffs.RemoveAll(unchanged.Contains);
        // 决定自带动作前快照，后续试走会继续修改当前局面。
        Action<ReplayDecision> collect = sample == null ? null : sample.Add;
        if (diffs.Count != 0 && (residual == null || !diffs.SequenceEqual(residual))) return false;
        // 换答成功时已经执行了下一步，主循环不会再进该步。只在最后一段核对成功后登记回复。
        if (finalReport != null && ReplayHealing.TrySingletonHeal(clone, record, s, finalReport, collect) is { } healed)
        {
            clone = healed;
            return true;
        }
        // 失败的随机流不写报告。最后一步成功后调用方直接接收克隆，补记这一步反推的技能。
        string branch = null;
        if (ExecuteStep(clone, record, s, null, collect, altAnswer, acceptedTargets,
            inferredBranch: branchReport == null ? null : id => branch = id) != null) return false;
        if (branch != null)
        {
            branchReport.RetriedSteps.Add(s + 1);
            branchReport.Retries.Add($"step {s + 1}: inferred {branch} from the activation target and board transition");
        }
        return true;
    }

    // 同上，但状态差允许法力行留下（收进 mana）：强制召唤之后对手的付价对不上时，召唤格的采纳照样生效
    // （TryForcedSummon；法力是重演看不见的付价那一族，张数行本来就在容忍名单里）。只放宽日志记录：引擎
    // 自己写的记录里法力是真差异，不许收（同 TryForcedSummon 的门槛）。
    private static bool ReplayOneAllowingMana(ref Game clone, ReplayRecord record, int s, List<ReplayDecision> sample, List<string> mana, SortedSet<int> acceptedTargets, HashSet<string> unchanged)
    {
        clone = CompareBefore(clone, record, s, null, out var diffs) ?? clone;
        if (unchanged != null) diffs.RemoveAll(unchanged.Contains);
        Action<ReplayDecision> collect = sample == null ? null : sample.Add;
        bool log = !IsEngineRecord(record);
        foreach (string diff in diffs)
            if (!Reconcilable(diff) && !(IsManaRow(diff) && log)) return false;
        mana.AddRange(diffs.Where(diff => IsManaRow(diff) && log));
        return ExecuteStep(clone, record, s, null, collect, acceptedTargets: acceptedTargets) == null;
    }

    // 这一步的选择点名的牌是从牌库里挑走的：选项取自牌库内容，而记录里没有牌表；pick 证明那张卡本来就在
    // 写记录那方的牌库里，牌库里没有就把它补种进去（TryRetry）。单独的 choice 步上生成器给这种抽牌带 "deck"
    // （没带的不算：粘液虚空之室是从手牌里选一张弃掉，恰好又抽到同名的牌）；动作里带着的选择（对手的 block 步）
    // 没有标记，看这一步里这一方是不是从牌库进了这一张，牌库底的（"bottom"）不算。
    internal static (int Player, string Card)? DeckPick(ReplayRecord record, int s)
    {
        var step = record.Steps[s];
        string pick = step.PickedCard;
        if (pick == null) return null;
        // 暗影视界复制的是牌库法术，不产生抽牌事件。只用日志中同一玩家紧邻的答案补未知牌库。
        if (!IsEngineRecord(record) && step.Kind == "choice" && s > 0 && record.DeckOf(step.Actor) == null
            && record.Steps[s - 1] is { Source.Card: "UNG_029" } previous
            && previous.Actor == step.Actor && previous.Turn == step.Turn
            && ReplayCapture.CardOf(pick)?.Type == CardType.SPELL)
            return (step.Actor, pick);
        foreach (var draw in step.DrawsOf(step.Actor))
        {
            // 发现时仍是原卡，抽到手后可立即因刚打出的高费牌而腐蚀。按声明回填原卡，交由引擎变形。
            if (!IsEngineRecord(record) && record.DeckOf(step.Actor) == null && step.Kind == "choice"
                && draw.Tag == DrawEntry.Deck && draw.Card != null && s > 0
                && record.Steps[s - 1] is { Kind: "option", Source.Zone: "HAND" } played
                && played.Actor == step.Actor && played.Turn == step.Turn
                && ReplayCapture.CardOf(pick)?.HandProgress is { Mode: HandProgressMode.HigherCostPlayed } progress
                && progress.TargetId == draw.Card)
                return (step.Actor, pick);
            if (draw.Card == null || !ReplayCapture.SameCard(draw.Card, pick)) continue;
            if (draw.Tag == DrawEntry.Deck || step.Kind != "choice" && draw.Tag == null) return (step.Actor, pick);
        }
        return null;
    }

    /// <summary>异教地图立即打出首选时，后续从剩余选项抽出的牌也必须在第一次发现里。</summary>
    internal static string MapSecondPick(ReplayRecord record, int s)
    {
        if (IsEngineRecord(record) || s < 1 || s + 2 >= record.Steps.Count) return null;
        var first = record.Steps[s];
        var map = record.Steps[s - 1];
        bool SameTurn(StepInfo step) => step.Actor == first.Actor && step.Turn == first.Turn;
        bool General(StepInfo step) => SameTurn(step) && step.Kind == "choice"
            && step.Choice == "GENERAL" && step.PickedCard != null;
        bool DeckAnswer(StepInfo step) => General(step)
            && step.DrawsOf(first.Actor).Any(d => d.Tag == DrawEntry.Deck && d.Card == step.PickedCard);
        if (map.Source?.Card != "TLC_515" || map.Kind != "option" || !SameTurn(map)
            || first.Actor != record.LocalPlayer || record.DeckOf(first.Actor) != null || !DeckAnswer(first)) return null;

        int i = s + 1;
        // 连用两张地图时，内层先发现，外层再补选。两次抽牌都可能插入一次不从牌库取牌的选择。
        bool nested = first.PickedCard == "TLC_515";
        void SkipExtraChoice()
        {
            if (i < record.Steps.Count && General(record.Steps[i])
                && !record.Steps[i].DrawsOf(first.Actor).Any()) i++;
        }
        if (nested) SkipExtraChoice();
        if (i >= record.Steps.Count) return null;
        var play = record.Steps[i++];
        if (!SameTurn(play) || play.Kind != "option" || play.Source?.Zone != "HAND"
            || play.Source.Card != first.PickedCard) return null;
        if (nested)
        {
            if (i >= record.Steps.Count || !DeckAnswer(record.Steps[i++])) return null;
            SkipExtraChoice();
        }
        if (i >= record.Steps.Count || !DeckAnswer(record.Steps[i])) return null;
        string second = record.Steps[i].PickedCard;
        return ReplayCapture.SameCard(first.PickedCard, second) ? null : second;
    }

    // 上一步之后有牌自己从牌库里出来了（打出海盗以后 CFM_637 自己从牌库跳出来这类）：它不进手牌，不算抽牌，
    // 记录里没有它，只看得出牌库少了几张、战场上多了几张。记录里没有牌表，重演的牌库里没揭晓过的都是填充卡；
    // 结果里多出来的那张就是从牌库里出来的，补种进牌库再重做这一步（TryDeckOuts）。
    // 没揭晓的抽牌（对手抽的牌）按这几类条件候选取试：暗影法术（堕落，1 费）、机械（安娜·特隆?? 安诺伊隆，
    // 1 费机械）、低费法术（奥术飞弹，1 费）、武器（战斧 CS2_106，乐器技师 ETC_418 抽武器那类）。都在引擎里有行为。
    private static readonly string[] HiddenDrawCandidates = { "CS2_063", "GVG_075", "CS2_013", "CS2_106" };

    internal static Game TryDeckOuts(Game game, ReplayRecord record, ReplayReport report, List<Snapshot> snapshots, int s,
        Action<ReplayDecision> onDecision = null)
    {
        foreach (var plant in DeckOuts(game, record, s))
        {
            Game retry = TryRetry(record, report, snapshots, s - 1, s, plant, onDecision);
            if (retry == null) continue;
            report.Notes.Add($"step {s}: p{plant.Player}'s deck gained [{string.Join(", ", plant.Cards)}]"
                + " (it came out of the deck by itself; the record has no deck list)");
            return retry;
        }
        return null;
    }

    private static List<(int Player, List<string> Cards)> DeckOuts(Game game, ReplayRecord record, int s)
    {
        var plants = new List<(int Player, List<string> Cards)>();
        if (s == 0 || IsEngineRecord(record)) return plants;
        var step = record.Steps[s - 1];
        // 这一步里自己从牌库离开的牌（记录认得的：被施放的、被销毁的——TLC_438 从牌库里施放法术就是这一类，
        // 后来记录带 deck_out），和同一步里带着 ID 的普通抽牌一起沉到牌库底（有的效果读的是牌库底那几
        // 张，摆在顶上没用）；PlantBottom 一张换一张填充卡，牌库张数不动。
        foreach (int player in new[] { 1, 2 })
        {
            var plan = (step.DeckOutOf(player) ?? new List<string>())
                .Concat(step.DrawsOf(player).Where(draw => draw.Card != null && draw.Tag == null).Select(draw => draw.Card))
                .ToList();
            if (plan.Count != 0) plants.Add((player, plan));
        }
        // 记录里没揭晓的那几张抽牌（对手抽的牌日志没亮出来）：抽到它们的效果多半按条件挑（暗影法术、机械、
        // 低费法术——SW_444 的「抽一张暗影法术牌」就是这样），重演方的牌库全是填充卡，条件挑不出来。
        // 每张按几类常见的候选取试（TryRetry 先在副本上验，哪一张让这一步对上了用哪一张）。
        foreach (int player in new[] { 1, 2 })
        {
            int hidden = step.DrawsOf(player).Count(draw => draw.Card == null && draw.Tag == null);
            if (hidden == 0) continue;
            foreach (string candidate in HiddenDrawCandidates)
                plants.Add((player, Enumerable.Repeat(candidate, hidden).ToList()));
        }
        var actual = ReplayCapture.CaptureState(game);
        foreach (int player in new[] { 1, 2 })
        {
            var before = step.State?.Player(player);
            var after = record.Steps[s].State?.Player(player);
            var have = actual.Player(player);
            if (before == null || after == null || have == null) continue;
            // 牌库少掉的张数里，抽牌解释不了的那几张。
            int extra = before.Deck - after.Deck - step.DrawsOf(player).Count();
            if (extra <= 0) continue;
            var pairs = new[] {
                (after.Board.Select(minion => minion.Card).ToList(), have.Board.Select(minion => minion.Card).ToList()),
                (after.Hand.Where(card => card != null).ToList(), have.Hand.ToList()) };
            foreach (var (theirs, mine) in pairs)
            {
                var engineHas = Multiset(mine);
                // 按张数比（同一张牌记录里可能来了两份）：引擎少的那些补种，补到记录里来了几份。
                foreach (var gained in Multiset(theirs))
                {
                    engineHas.TryGetValue(gained.Key, out int count);
                    if (count >= gained.Value) continue;
                    if (ReplayCapture.CardOf(gained.Key) != null)
                        plants.Add((player, Enumerable.Repeat(gained.Key, gained.Value - count).ToList()));
                }
            }
        }
        return plants;
    }
}
