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
using SabberStoneCore.Tasks.SimpleTasks;
using static LeagueSim.ReplayCommon;

namespace LeagueSim;

internal static class ReplayResync
{
    // 死亡事实的写入入口：引擎的 Facts 记录器（HistoryRecorder.Died）是 internal，LeagueSim 对引擎没有
    // InternalsVisibleTo，用反射取（ReplayRetry 取 Game.Random 已是同一写法）。两个入口任一拿不到
    // （引擎改名）就是 null，登记路径自动关掉，移出退回搁置区。
    private static readonly System.Reflection.PropertyInfo EngineFacts = typeof(Game).GetProperty("Facts",
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly System.Reflection.MethodInfo EngineDied = EngineFacts?.PropertyType.GetMethod("Died",
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null,
        new[] { typeof(Minion), typeof(int) }, null);

    /// <summary>按可见余额恢复已花费法力，保留当前锁定的过载水晶。</summary>
    internal static void RestoreSpentMana(Controller player, PlayerState want)
    {
        // RemainingMana 会另扣过载。记录与锁定量冲突时保留差异，不改锁定量。
        player[GameTag.RESOURCES_USED] = Math.Max(0, want.Mana - want.ManaLeft - player.OverloadLocked);
    }

    // 接着比时照记录校正引擎的可见状态，让下一步从记录里的状态出发：之后还对不上，就是那一步自己的事，不是上一处的后遗症。
    // 校正的是英雄（血、护甲、攻击力、冰冻、免疫）、法力、牌库张数、英雄技能用没用过、手牌（张数；本地方逐张点名，
    // 连费用）、战场（哪些随从、攻、血、旗标）和武器。推不出来的只有奥秘是哪几张（记录只有张数）：引擎里多了的拿走，
    // 少了的补不上，那一项这一局里不再比。
    internal static void Resync(Game game, StateInfo expected, ReplayRecord record, ReplayReport report, StepInfo done, int afterStep)
    {
        if (expected == null) return;
        bool logRecord = !IsEngineRecord(record);
        UnscriptDraws(game, done);
        foreach (int p in new[] { 1, 2 })
        {
            var want = expected.Player(p);
            var player = Player(game, p);
            if (want == null) continue;
            var hero = player.Hero;
            if (want.Hero != null)
            {
                // 血量是底血减去已受的伤：降就加伤，升就抬底血（已有的伤不动）。
                if (hero.Health != want.Hero.Health)
                {
                    if (hero.BaseHealth >= want.Hero.Health) hero.Damage = hero.BaseHealth - want.Hero.Health;
                    else hero.BaseHealth = want.Hero.Health + hero.Damage;
                }
                hero.Armor = want.Hero.Armor;
                hero[GameTag.FROZEN] = want.Hero.Frozen ? 1 : 0;
                hero[GameTag.IMMUNE] = want.Hero.Immune ? 1 : 0;
            }
            if (player.DeckZone.Count != want.Deck) DeckScripting.Resize(game, player, want.Deck);
            ResyncWeapon(player, want.Weapon, logRecord, report);
            if (want.Hero != null)
            {
                // 英雄的攻击力读出来是自己的一路加上武器的（轮到他时）：先照记录写一次，读出来多出的就是武器那一路，
                // 再从写进去的数里把它减掉，读出来才是记录的数。
                hero.AttackDamage = want.Hero.Attack;
                int excess = hero.AttackDamage - want.Hero.Attack;
                if (excess != 0) hero.AttackDamage = want.Hero.Attack - excess;
            }
            ResyncHand(player, want, p == record.LocalPlayer, report);
            ResyncBoard(player, p, want.Board, report, record, afterStep, want.Hand);
            ResyncSecrets(player, want.Secrets, $"p{p}.secrets", report);
            if (want.Power != null && hero.HeroPower != null)
            {
                // CompareState 读的是 IsExhausted 字段，不是 EXHAUSTED 标签。
                hero.HeroPower.IsExhausted = want.Power.Used;
                hero.HeroPower[GameTag.EXHAUSTED] = want.Power.Used ? 1 : 0;
            }
            player[GameTag.TEMP_RESOURCES] = 0;
            // 水晶可以超过 10（owner 的裁决）：贴记录的法力时把上限也抬到不低于它，不然回合
            // 开始长水晶又把总水晶压回引擎的 10，下一步照旧对不上（AdoptHiddenMana 同一条路）。
            if (want.Mana > player[GameTag.MAXRESOURCES])
                player[GameTag.MAXRESOURCES] = ReplayMana.RestoredCap(record, expected, p, want.Mana, report);
            player[GameTag.RESOURCES] = want.Mana;
            RestoreSpentMana(player, want);
        }
    }

    // 手牌照记录摆，整只手按记录的次序重排。对手的手记录里只有张数（没揭晓）：原来的牌各就各位，多的收到一旁，
    // 少的补填充卡。本地方的手逐张点名：点名的位置放那张牌——这一格已经是它就不动，不然从没点名的位置上挪一张过来
    // （带着自己的费用），再没有就另起一张（引擎没有的卡用填充卡占着，记进 MissingCards）；没点名的位置留原来在那儿的牌，
    // 或者多出来的牌。费用照记录里有的。进出手牌走手牌区自己的 Add / Remove。
    internal static void ResyncHand(Controller player, PlayerState want, bool named, ReplayReport report)
    {
        var names = want.Hand ?? new List<string>();
        var pool = player.HandZone.Select(card => (IPlayable)card).ToList();
        bool Fits(IPlayable slot, string id)
        {
            Card card = ReplayCapture.CardOf(id);
            return card == null ? DeckScripting.IsFillerId(slot.Card.Id) : ReplayCapture.SameCard(slot.Card.Id, id);
        }
        var target = new List<IPlayable>();
        var used = new HashSet<int>();
        for (int i = 0; i < names.Count; i++)
        {
            IPlayable pick = null;
            // 记录点名的牌（哪一方都一样：对手被亮过的手牌日志里也有名字）就种那张——owner 的
            // 规矩：后续出现过的卡就是那一张。named 只在名字解析不出来时决定要不要记 MissingCards。
            if (names[i] != null)
                pick = pool.Where(card => !used.Contains(card.Id) && Fits(card, names[i]))
                    // 这儿本来就有的先留用；其次是没点名位置上的；最后是放错了位置的（它那一格要的是别的牌）。
                    .OrderBy(card => card.ZonePosition == i ? 0
                        : names.Count > card.ZonePosition && names[card.ZonePosition] != null && Fits(card, names[card.ZonePosition]) ? 2 : 1)
                    .ThenBy(card => card.ZonePosition)
                    .FirstOrDefault();
            // 点名的槽位只收点名的那张（上面没找到就 882 另起一张种进去）；没点名的槽位才从现有的牌里按次序坐。
            if (pick == null && names[i] == null)
                pick = pool.Where(card => !used.Contains(card.Id))
                    .OrderBy(card => card.ZonePosition == i ? 0 : DeckScripting.IsFillerId(card.Card.Id) ? 1 : 2)
                    .ThenBy(card => card.ZonePosition)
                    .FirstOrDefault();
            if (pick == null)
            {
                Card card = names[i] != null ? ReplayCapture.CardOf(names[i]) : null;
                if (card == null)
                {
                    if (names[i] != null) report?.MissingCards.Add(names[i]);
                    card = DeckScripting.FillerCard();
                }
                pick = Entity.FromCard(player, card);
            }
            used.Add(pick.Id);
            target.Add(pick);
        }
        foreach (var card in pool)
            if (!used.Contains(card.Id))
            {
                player.HandZone.Remove(card);
                player.SetasideZone.Add(card);
            }
        foreach (var card in target)
            if (card.Zone != null) player.HandZone.Remove(card);
        // 每摘一张牌都可能触发引擎的延迟动作（任务奖励、补抽队列 DeliverPendingRewards/DeliverBacklog）往手里
        // 补牌；清完一轮再看，直到手里真的空了（ 19_15_50_05-20：清完仍被补进的牌占满，加第 11 张
        // 抛 ZoneException）。补进来的牌收进搁置区，按记录的 target 重排。
        for (int pass = 0; pass < 32 && player.HandZone.Count != 0; pass++)
            foreach (var card in player.HandZone.ToArray())
            {
                player.HandZone.Remove(card);
                if (card.Zone != player.SetasideZone) player.SetasideZone.Add(card);
            }
        int free = player.HandZone.Capacity - player.HandZone.Count;
        if (target.Count > free)
        {
            report?.Notes.Add($"p{player.PlayerId}'s record hand lists {target.Count} cards but only {free} slot(s) are free;"
                + " the extras stay in the setaside zone");
            target = target.Take(free).ToList();
        }
        // 重排手牌是恢复布局，不是真的让这些牌「进手」：压住手牌入场触发和 ZONE 事件（棋盘上的请柬信使
        // REV_377 会在外职业牌进手时复制一张，重排时把每张新放进去的牌再复制一次，手牌瞬间撑满——
        // （19_15_50_05-20）。光环和费用照常生效。
        player.HandZone.SuppressAddTriggers = true;
        try
        {
            for (int i = 0; i < target.Count; i++) player.HandZone.Add(target[i], i);
        }
        finally
        {
            player.HandZone.SuppressAddTriggers = false;
        }
        var costs = want.Costs;
        if (!named || costs == null) return;
        for (int i = 0; i < names.Count && i < costs.Count; i++)
            if (names[i] != null && costs[i] is int cost && ReplayCapture.CardOf(names[i]) != null && player.HandZone[i].Cost != cost)
                player.HandZone[i].Cost = cost;
    }

    /// <summary>校正可见战场，保留可辨认的泰坦技能、休眠进度和跨回合突袭随从的入场状态；记录手里仍点名的牌不算死。</summary>
    internal static void ResyncBoard(Controller player, int playerNumber, List<MinionState> want, ReplayReport report,
        ReplayRecord record, int afterStep, List<string> hand = null)
    {
        want ??= new List<MinionState>();
        var have = player.BoardZone.Slots.ToList();
        bool alike = have.Count == want.Count;
        for (int i = 0; alike && i < want.Count; i++)
            alike = ReplayCapture.SameCard(have[i].Card.Id, want[i].Card) && (have[i] is BoardObject) == (want[i].Kind == "LOCATION");
        // 同名副本插在本体前，卡名序列可能没变。先认回实体，再校正血量和疲惫。
        if (alike && record?.Steps != null && playerNumber == record.LocalPlayer && !IsEngineRecord(record)
            && afterStep >= 0 && afterStep < record.Steps.Count
            && record.Steps[afterStep].State?.Player(playerNumber)?.Board is { } priorSlots
            && priorSlots.Count < have.Count && AdoptBoardOrder(player, playerNumber, want, report, $"step {afterStep + 1}"))
            have = player.BoardZone.Slots.ToList();
        var retained = new HashSet<int>();
        if (!alike)
        {
            // 记录没有实体号。重名或次序冲突时不能把旧实体的私有状态交给另一张牌。
            var pairs = new List<(int Id, int Slot)>();
            foreach (var entity in have)
            {
                if (entity is not Minion minion) continue;
                bool Matches(MinionState slot) => slot.Card == entity.Card.Id && slot.Kind == "MINION";
                // 随机召唤改了别的格子时，保住同槽的技能次数。重名时要求每个同名位置都未变。
                int slot = have.IndexOf(entity);
                if ((minion.HasUsedTitanAbility || OldGodRules.HasAbilities(minion))
                    && record?.Steps != null && !IsEngineRecord(record) && afterStep >= 0 && afterStep < record.Steps.Count
                    && record.Steps[afterStep].State?.Player(playerNumber)?.Board is { } last
                    && slot < last.Count && slot < want.Count && Matches(last[slot]) && Matches(want[slot])
                    && last[slot].Attack == minion.AttackDamage && last[slot].Health == minion.Health
                    && want[slot].Attack == minion.AttackDamage && want[slot].Health == minion.Health
                    && !want[slot].Silenced && !last[slot].Silenced
                    && Enumerable.Range(0, System.Math.Max(last.Count, System.Math.Max(have.Count, want.Count))).All(j =>
                        (j < last.Count && Matches(last[j])) == (j < have.Count && have[j].Card.Id == entity.Card.Id)
                        && (j < last.Count && Matches(last[j])) == (j < want.Count && Matches(want[j]))))
                {
                    pairs.Add((entity.Id, slot));
                    continue;
                }
                // 插入随从会整体挪动格号。技能实体数量不变且三份队列逐个吻合时按相对顺序保留。
                if (OldGodRules.HasAbilities(minion) && record?.Steps != null && !IsEngineRecord(record)
                    && afterStep >= 0 && afterStep < record.Steps.Count
                    && record.Steps[afterStep].State?.Player(playerNumber)?.Board is { } priorBoard)
                {
                    var old = priorBoard.Where(Matches).ToArray();
                    var current = have.OfType<Minion>().Where(m => m.Card.Id == entity.Card.Id).ToArray();
                    var nextSlots = Enumerable.Range(0, want.Count).Where(i => Matches(want[i])).ToArray();
                    if (current.Length == old.Length && current.Length == nextSlots.Length
                        && Enumerable.Range(0, old.Length).All(i => !old[i].Silenced && !want[nextSlots[i]].Silenced
                            && old[i].Attack == current[i].AttackDamage && old[i].Health == current[i].Health
                            && want[nextSlots[i]].Attack == current[i].AttackDamage && want[nextSlots[i]].Health == current[i].Health))
                    {
                        pairs.Add((entity.Id, nextSlots[Array.IndexOf(current, minion)]));
                        continue;
                    }
                }
                if (want.Count(Matches) != 1) continue;
                bool rush = SurvivingRush(minion, record, afterStep, playerNumber);
                if (!minion.HasUsedTitanAbility && !rush)
                {
                    // 休眠进度在原实体的附魔上。只有前后快照都唯一且攻血未变时才能认回原随从。
                    if (!minion.IsDormant || !DormantRules.HasState(minion) || record?.Steps == null
                        || afterStep < 0 || afterStep >= record.Steps.Count) continue;
                    var previous = record.Steps[afterStep].State?.Player(playerNumber)?.Board;
                    if (previous == null || previous.Count(Matches) != 1) continue;
                    var old = previous.First(Matches);
                    var next = want.First(Matches);
                    if (old.Attack != next.Attack || old.Health != next.Health || next.Silenced
                        || minion.Health != next.Health || minion.AttackDamage != next.Attack) continue;
                }
                // 本回合才入场、仍受突袭限制的同名副本不可能是跨回合留场的原随从。
                if (have.Any(other => other != entity && other.Card.Id == entity.Card.Id
                    && (!rush || minion.HasUsedTitanAbility || other is not Minion { AttackableByRush: true }))) continue;
                pairs.Add((entity.Id, want.FindIndex(Matches)));
            }
            if (pairs.SequenceEqual(pairs.OrderBy(pair => pair.Slot)))
                retained.UnionWith(pairs.Select(pair => pair.Id));
            foreach (var entity in have)
            {
                if (retained.Contains(entity.Id)) continue;
                // 记录没有的随从在记录里就是死的（引擎多出来，多半是引擎漏结算的那次死亡留下的——
                // 恩佐斯的大军 BE_017t5 按 HistoryFacts.Query.Deaths() 复活本方亡语随从，少一条事实就
                // 少复活一只）。移出前补一条死亡事实，走引擎 Facts.Died 的同一条路；亡语和死亡触发本身
                // 不补——那些效果已随记录的状态摆进场面，重演再放一遍就是双份。登记进墓地的才是记录的
                // 去处；登记不了的（换体出来的实体没有棋盘入场标注）退回搁置区移出，照旧。
                // 记录这一段状态的手里（hand 是本方手牌的名单）还拿着同一张牌时，多出来的这只是换了身份的
                // 占位，不是死的：肮脏老鼠从占位牌库里拉出来的爆炸绵羊（GVG_076）在记录里一直在对方手里，
                // 从没上过场——登记成死的，大军到后面就把它复活出来（12_10_09_03_57-07 第 28/46 步）。
                // 照旧退回搁置区。
                bool held = hand != null && hand.Any(id => id != null && ReplayCapture.SameCard(id, entity.Card.Id));
                if (entity is Minion dead && EngineDied != null && !held)
                {
                    try
                    {
                        EngineDied.Invoke(EngineFacts.GetValue(player.Game), new object[] { dead, dead.Cost });
                        ((IZone)player.BoardZone).Remove(entity);
                        player.GraveyardZone.Add(dead);
                        NoteOnce(report, $"recorded death p{playerNumber}@{afterStep + 1}",
                            $"p{playerNumber}'s extra minion(s) the record does not have were registered dead"
                            + " (a minion the record's board loses is dead in it) and moved to the graveyard");
                        continue;
                    }
                    // 登记不了的两类：反射调用炸了（棋盘入场标注缺失那类，包在 TargetInvocationException 里）、
                    // 落墓地的区移动被引擎拒了。都退回搁置区移出，照旧。
                    catch (TargetInvocationException) { }
                    catch (InvalidOperationException) { }
                }
                ((IZone)player.BoardZone).Remove(entity);
                player.SetasideZone.Add(entity);
            }
            for (int i = 0; i < want.Count; i++)
            {
                if (retained.Count != 0 && pairs.Any(pair => pair.Slot == i)) continue;
                Card card = ReplayCapture.CardOf(want[i].Card);
                if (card == null)
                {
                    card = DeckScripting.FillerCard();
                    report?.MissingCards.Add(want[i].Card);
                }
                var entity = Entity.FromCard(player, card);
                if (entity is BoardObject location) player.BoardZone.Add(location, i);
                else player.BoardZone.Add((Minion)entity, i);
            }
            have = player.BoardZone.Slots.ToList();
        }
        for (int i = 0; i < want.Count; i++)
        {
            // 隐藏方 EXHAUSTED 不参与状态比较，也不能据此给未换位的随从虚记一次攻击。
            var entity = have[i];
            bool keepAttackState = alike && record != null && !IsEngineRecord(record) && playerNumber != record.LocalPlayer
                && entity is Minion current && current.IsSilenced == want[i].Silenced
                && (current.HasCharge || current.IsExhausted == want[i].Exhausted);
            // 附属物刚随巨型入场，选择快照可能没记录召唤失调。保留引擎已有的攻击限制。
            if (alike && !want[i].Exhausted && entity is Minion { IsExhausted: true, HasCharge: false, IsRush: false } part
                && player.Game.CurrentPlayer == player && part.NumAttacksThisTurn == 0
                && record?.Steps != null && !IsEngineRecord(record) && afterStep >= 0 && afterStep < record.Steps.Count
                && record.Steps[afterStep].Kind == "choice" && record.Steps[afterStep].Turn == player.Game.Turn
                && have.Any(m => m.Card.ColossalAppendageIds?.Contains(part.Card.Id) == true)
                && !RecordShowsAttack(record, afterStep, playerNumber, i + 1, part.Card.Id))
                keepAttackState = true;
            // 同一批随从集体掉血后，仅凭当前生命重建会把受过增益的随从当成未受伤。
            if (!alike && !retained.Contains(entity.Id) && entity is Minion fresh
                && record?.Steps != null && !IsEngineRecord(record) && afterStep >= 0 && afterStep < record.Steps.Count
                && record.Steps[afterStep].State?.Player(playerNumber)?.Board is { Count: >= 2 } prior
                && i < prior.Count && prior.Count <= want.Count && prior[i].Health > fresh.BaseHealth
                && prior.Select((m, j) => m.Card == want[j].Card && m.Kind == "MINION" && m.Attack == want[j].Attack
                    && !m.Silenced && !want[j].Silenced && m.Health == want[j].Health + 1).All(match => match))
                fresh.BaseHealth = prior[i].Health;
            if (!alike && !retained.Contains(entity.Id) && entity is Minion copy && IsRevelerCopy(record, afterStep, playerNumber, i, want[i]))
            {
                copy.BaseHealth = 2;
                copy.Damage = 0;
            }
            Fit(entity, want[i], keepAttackState);
            // 漏记的动作可能重开地标。仅在下一步明确使用同一格且状态已就绪时同步冷却。
            if (entity is BoardObject location && !want[i].Exhausted && location.Durability > 0
                && record?.Steps != null && !IsEngineRecord(record) && afterStep >= 0 && afterStep + 1 < record.Steps.Count)
            {
                var action = record.Steps[afterStep + 1];
                if (action.Actor == playerNumber && action.Turn == player.Game.Turn && action.Block == "PLAY"
                    && action.Source is { Kind: "LOCATION", Zone: "PLAY" } src && src.Player == playerNumber
                    && src.Pos == i + 1 && src.Card == location.Card.Id)
                    LocationRules.Reopen(location);
            }
        }
        if (!alike)
            for (int i = 0; i < want.Count; i++)
                if (!retained.Contains(have[i].Id) && have[i] is Minion planted && planted.IsExhausted && want[i]?.Card != null
                    && RecordShowsAttack(record, afterStep, playerNumber, i + 1, want[i].Card))
                {
                    planted.IsExhausted = false;
                    NoteOnce(report, $"planted awake p{playerNumber} {i + 1} {want[i].Card}",
                        $"p{playerNumber}'s board[{i + 1}] ({want[i].Card}) was planted by the resync and the record shows it"
                        + " attacking this turn, so it was planted awake (the record's exhausted row is not trustworthy there)");
                }
    }

    // 重建战场会把旧突袭随从当成刚入场。只保留上一回合末至今始终唯一、未失去攻击资格的实体。
    private static bool SurvivingRush(Minion minion, ReplayRecord record, int afterStep, int player)
    {
        if (record?.Steps == null || afterStep < 0 || afterStep + 1 >= record.Steps.Count
            || !minion.IsRush || minion.AttackableByRush || minion.HasCharge || minion.IsSilenced
            || minion.Untouchable || minion.Controller != minion.Game.CurrentPlayer) return false;
        int turn = minion.Game.Turn;
        if (record.Steps[afterStep + 1].Turn != turn) return false;
        for (int i = afterStep + 1; i >= 0; i--)
        {
            var step = record.Steps[i];
            var board = step.State?.Player(player)?.Board;
            if (board == null || board.Count(m => m.Card == minion.Card.Id) != 1
                || !board.Any(m => m.Card == minion.Card.Id && m.Kind == "MINION" && !m.Silenced)) return false;
            if (step.Turn != turn) return step.Turn == turn - 1;
        }
        return false;
    }

    // 补插进来的随从醒不醒的硬凭据（F2）：记录在 afterStep 之后、还是同一个回合的步里，p{player} 棋盘第 pos 格
    // （1 基）上那张 card 有没有发起过攻击（来源是那张随从、带目标的动作步）。攻击只打对面：目标属于行动方
    // 自己一方的行不是攻击（古神激活那类——来源 MINION、目标己方，那是激活打开的选择要问的目标）——算成攻击
    // 会把刚补插的随从错误叫醒。没有就不动：失调照记录。
    private static bool RecordShowsAttack(ReplayRecord record, int afterStep, int player, int pos, string card)
    {
        if (record == null || afterStep < 0 || afterStep + 1 >= record.Steps.Count) return false;
        int turn = record.Steps[afterStep + 1].Turn;
        for (int i = afterStep + 1; i < record.Steps.Count && record.Steps[i].Turn == turn; i++)
        {
            var src = record.Steps[i].Source;
            if (record.Steps[i].Actor != player || record.Steps[i].Target == null
                || record.Steps[i].Target.Player is not int owner || owner == player
                || src?.Kind != "MINION" || src.Pos != pos || !ReplayCapture.SameCard(src.Card, card)) continue;
            return true;
        }
        return false;
    }

    // 强制换卡/补插的随从醒来（F2，ResyncBoard 同一条路）：记录里它这一回合还发起过攻击就把召唤失调摘掉
    // （EXHAUSTED 那一行对补插的随从不可信，攻击行才是硬凭据）。记录没有攻击行就不动：失调照记录。
    internal static void WakePlantedMinion(BoardZone board, ReplayRecord record, int afterStep, int player, int slot,
        MinionState wantMinion)
    {
        if (wantMinion == null || board.GetSlot(slot) is not Minion planted || !planted.IsExhausted
            || !RecordShowsAttack(record, afterStep, player, slot + 1, wantMinion.Card)) return;
        planted.IsExhausted = false;
    }

    // 战场次序采纳（古神激活的落位差，owner 裁决 #2「召唤落位以记录为准」的落位版）：
    // 恩佐斯（BE_017）激活之后，引擎的棋盘和记录下一状态是同一批实体、只是次序不同时，把棋盘重排成
    // 记录的次序。形状来自 Army of N'Zoth（BE_017t5）：引擎的军团分支把死了的亡语随从召在场尾
    // （NzothDreamsEnd 的 ctx.Summon 走 DEFAULT 落点），零售落在恩佐斯身旁——patch 37.2 修过「Army of N'Zoth 的随从召唤在错误的位置」，
    // 这批记录都在修复后的客户端上，
    // 落位以记录为准（证据：game-2026_12_18_20_40_04-04 第 42 步：引擎 [SW_075, GVG_076, WON_103,
    // UNG_830] 对记录 [UNG_830, SW_075, GVG_076, WON_103]；game-2026_12_11_22_11_40-03 第 37 步同形）。
    // 随从挪位走 BoardZone.Swap：只换物理格，不写召唤失调、不写 BoardEntryTurn/OrderOfPlay、不记召唤
    // 事实——走了 Remove+Add 会给 BE_017 的自适应费用多记一次召唤、给老随从重新带上失调。地标挪位走
    // Remove+Add（ResyncBoard 的同一条路：不跑召唤/进场触发；地标的冷却在实体自己的 LocationState 里，
    // 随实体走）。挪完不 Fit：数字和旗标的差照旧大声报，这里只管次序。有一格连卡都对不上（多一只、
    // 少一只、卡不同）就不动：那不是落位的事，是召唤数目的事，别处管。
    internal static bool AdoptBoardOrder(Controller player, int playerNumber, List<MinionState> want,
        ReplayReport report, string origin)
    {
        if (player == null || want == null || want.Count == 0) return false;
        var have = player.BoardZone.Slots.ToList();
        if (have.Count != want.Count) return false;
        var used = new HashSet<IPlayable>();
        var plan = new IPlayable[want.Count];
        for (int i = 0; i < want.Count; i++)
        {
            var row = want[i];
            bool Matches(IPlayable e) => e != null && !used.Contains(e)
                && ReplayCapture.SameCard(e.Card.Id, row.Card) && (e is BoardObject) == (row.Kind == "LOCATION");
            var pick = i < have.Count && Matches(have[i]) ? have[i] : have.FirstOrDefault(Matches);
            if (pick == null) return false;
            used.Add(pick);
            plan[i] = pick;
        }
        // 同名的技能实体有各自的已用分支。只有整组可见身材和疲惫都能对上时才改变组内顺序。
        foreach (var group in plan.OfType<Minion>().Where(OldGodRules.HasAbilities).GroupBy(m => m.Card.Id).ToArray())
        {
            var bodies = group.ToList();
            if (bodies.Count < 2 || bodies.All(m => OldGodRules.UsedAbilities(m) == 0)) continue;
            var slots = Enumerable.Range(0, plan.Length).Where(i => plan[i].Card.Id == group.Key).ToArray();
            if (slots.Length != bodies.Count) continue;
            var aligned = new List<Minion>();
            foreach (int slot in slots)
            {
                var row = want[slot];
                var match = bodies.FirstOrDefault(m => !row.Silenced && m.AttackDamage == row.Attack
                    && m.Health == row.Health && m.IsExhausted == row.Exhausted);
                if (match == null) break;
                aligned.Add(match);
                bodies.Remove(match);
            }
            if (bodies.Count == 0)
                for (int j = 0; j < slots.Length; j++) plan[slots[j]] = aligned[j];
        }
        bool moved = false;
        for (int i = 0; i < plan.Length; i++)
            if (have[i] != plan[i]) { moved = true; break; }
        if (!moved) return false;
        // 地标先落位：要挪的全摘下来（摘的时候谁都不在目标格上，顺序无所谓），再按目标格从左到右放回
        // ——插进第 i 格只把第 i 格往右的挤过去，先放好的地标都在更低的格上，动不到。
        var moving = new List<(BoardObject Entity, int Target)>();
        for (int i = 0; i < plan.Length; i++)
            if (plan[i] is BoardObject location && have[i] != location)
                moving.Add((location, i));
        foreach (var (entity, _) in moving)
            player.BoardZone.Remove(entity);
        foreach (var (entity, target) in moving.OrderBy(pair => pair.Target))
            player.BoardZone.Add(entity, target);
        // 随从逐格归位：第 i 格要的那只还停在 j 格，就和第 i 格的换位（Swap 只动物理格）。换一次第 i 格
        // 就对上了，往后只看更右的格；地标已在自己的格上，换位永远是随从换随从。
        for (int i = 0; i < plan.Length; i++)
        {
            if (player.BoardZone.GetSlot(i) == plan[i]) continue;
            int j = -1;
            for (int k = 0; k < player.BoardZone.SlotCount; k++)
                if (player.BoardZone.GetSlot(k) == plan[i]) { j = k; break; }
            if (j < 0 || plan[i] is not Minion movedMinion || player.BoardZone.GetSlot(i) is not Minion displaced)
                return false;
            player.BoardZone.Swap(displaced, movedMinion);
        }
        NoteOnce(report, $"landing p{playerNumber} {origin}", $"p{playerNumber}'s board re-ordered to the record's at"
            + $" {origin} (the same minions; the summons' landing follows the record)");
        return true;
    }

    // 亡语召唤的 2/2 复制没有受伤。仅沿同一格、同一身材回溯到明确的送死攻击。
    private static bool IsRevelerCopy(ReplayRecord record, int afterStep, int owner, int slot, MinionState body)
    {
        if (record?.Steps == null || IsEngineRecord(record) || afterStep >= record.Steps.Count
            || body is not { Attack: 2, Health: 2, Silenced: false } || body.Card == "REV_015") return false;
        for (int j = afterStep; j >= 0; j--)
        {
            var step = record.Steps[j];
            var board = step.State?.Player(owner)?.Board;
            if (board == null || board.Count <= slot) return false;
            var old = board[slot];
            if (old.Card == "REV_015")
                return step.Actor == owner && step.Block == "ATTACK" && step.Source?.Pos == slot + 1
                    && step.Source.Card == old.Card && !old.Silenced && step.Target?.Kind == "MINION";
            if (old.Card != body.Card || old.Attack != 2 || old.Health != 2 || old.Silenced) return false;
        }
        return false;
    }

    // 一个随从的攻血照记录贴：攻击力读出来带着光环（先照记录写一次，读出来多出的就是光环那一路，再从
    // 写进去的数里减掉）；血是底血减伤（降就加伤，升就抬底血）。AdoptPlayedStandIn 也用这一条。
    internal static void FitBody(Minion minion, int attack, int health)
    {
        minion.AttackDamage = attack;
        int excess = minion.AttackDamage - attack;
        if (excess != 0) minion.AttackDamage = attack - excess;
        if (minion.BaseHealth >= health) minion.Damage = minion.BaseHealth - health;
        else minion.BaseHealth = health + minion.Damage;
    }

    // 一个场上实体照记录改：攻、血（降就加伤，升就抬底血）、旗标、这回合还能不能动。
    internal static void Fit(IPlayable entity, MinionState want, bool keepAttackState = false)
    {
        if (entity is BoardObject location)
        {
            location[GameTag.DAMAGE] = location[GameTag.HEALTH] - want.Health;
        }
        else if (entity is Minion minion)
        {
            FitBody(minion, want.Attack, want.Health);
            minion.HasTaunt = want.Taunt;
            minion.HasDivineShield = want.Shield;
            minion.HasStealth = want.Stealth;
            minion.IsFrozen = want.Frozen;
            minion.IsSilenced = want.Silenced;
            minion.IsImmune = want.Immune;
            minion.HasWindfury = want.Windfury;
            minion[GameTag.REBORN] = want.Reborn ? 1 : 0;
            minion.ToBeDestroyed = false;
        }
        if (keepAttackState) return;
        if (entity is Character figure)
            figure.NumAttacksThisTurn = want.Exhausted ? CombatRules.AttackLimit(figure) : 0;
        entity.IsExhausted = want.Exhausted;
    }

    // 重演第一次照记录摆这把武器时的耐久底数：日志生成的记录没有耐久的基数，记的是用掉几点（不大于 0 的差，
    // CompareWeapon），剩余 = 首见底数 + 差。底数记在武器实体自己的内部标签上（克隆带着它走，照
    // DiscoverRealRules 那批内部标签的写法；32420 无人用）——之前拿「现在的底数」加差，每摆一次底数被蚀掉
    // 一层（引擎 1、记录 -3、再 0 那类），首见的底数才是稳定的基数。
    private const GameTag DurabilityBase = (GameTag)32420;

    // 武器照记录摆：记录里没有就卸掉，有就对上卡、攻击力、耐久。换武器走英雄自己的装备和卸下（Hero.AddWeapon /
    // RemoveWeapon）。日志记录的剩余写成 DAMAGE（Durability 读出来是 DURABILITY - DAMAGE），底数不再动。
    /// <summary>补装缺失武器时激活光环和触发，已装备同一把武器时只校正属性。</summary>
    internal static void ResyncWeapon(Controller player, WeaponState want, bool logRecord, ReplayReport report)
    {
        var hero = player.Hero;
        Weapon weapon = hero.Weapon;
        if (want == null)
        {
            if (weapon != null) hero.RemoveWeapon();
            return;
        }
        if (weapon == null || !ReplayCapture.SameCard(weapon.Card.Id, want.Card))
        {
            Card card = ReplayCapture.CardOf(want.Card);
            if (weapon != null) hero.RemoveWeapon();
            if (card == null)
            {
                report?.MissingCards.Add(want.Card);
                return;
            }
            // Hero.AddWeapon 只负责装备，攻击后效果由 WeaponTask 在装备前注册。
            if (card.Type != CardType.WEAPON) return;
            new WeaponTask(card.Id).Process(player.Game, player, hero, null, new TaskStack());
            if ((weapon = hero.Weapon) == null) return;
        }
        weapon.AttackDamage = want.Attack;
        if (logRecord && want.Durability <= 0)
        {
            if (weapon[DurabilityBase] == 0) weapon[DurabilityBase] = weapon[GameTag.DURABILITY];
            int left = weapon[DurabilityBase] + want.Durability;
            weapon[GameTag.DAMAGE] = weapon[GameTag.DURABILITY] - left;
            weapon.ToBeDestroyed = false;
            return;
        }
        weapon[GameTag.DAMAGE] = 0;
        weapon.Durability = want.Durability;
        weapon[DurabilityBase] = 0;
        weapon.ToBeDestroyed = false;
    }

    // 校正之前：done 那一步抽掉的牌原先摆在牌库顶等着（ScriptDecks 先摆牌库、后找动作），引擎没把它们抽走时
    // （那一步做不了，或者引擎里的那张卡不抽），它们还在顶上。从顶上拿掉：不拿的话它们占着位置，往后摆上来的抽牌
    // 都压在它们上面，牌库见底时就没有填充卡可换了。只看顶上那几格（张数是那一步抽的张数），别处的同名牌不动。
    private static void UnscriptDraws(Game game, StepInfo done)
    {
        if (done?.Draws == null) return;
        foreach (int p in new[] { 1, 2 })
        {
            var drawn = Multiset(done.DrawsOf(p).Where(entry => entry.Tag == null && entry.Card != null).Select(entry => entry.Card));
            if (drawn.Count == 0) continue;
            var player = Player(game, p);
            var deck = player.DeckZone;
            int depth = drawn.Values.Sum();
            for (int i = deck.Count - 1; i >= 0 && depth > 0; i--, depth--)
            {
                var card = deck[i];
                string known = drawn.Keys.FirstOrDefault(id => ReplayCapture.SameCard(card.Card.Id, id));
                if (known == null || drawn[known] == 0) continue;
                drawn[known]--;
                deck.Remove(card);
                player.SetasideZone.Add(card);
            }
        }
    }

    // 奥秘记录里只有张数：引擎里多了的从最后一个起拿走；拿不够（任务、任务线也占着位）或者少了的补不上，
    // 那一项这一局里不再比（CompareState 看 Ignored），只记一笔。
    private static void ResyncSecrets(Controller player, int want, string field, ReplayReport report)
    {
        // 真爱永恒（ETC_335）也算一枚（CompareState 同一把尺子）：它不在奥秘区，摘不走，数进来就行。
        int extra = player.AppliedEnchantments?.Any(enchantment =>
            ReplayCapture.SameCard(enchantment.Card.Id, "ETC_335e")) == true ? 1 : 0;
        while (player.SecretZone.OccupiedSecretSlots + extra > want && player.SecretZone.LastOrDefault() is Spell secret)
        {
            player.SecretZone.Remove(secret);
            player.SetasideZone.Add(secret);
        }
        if (player.SecretZone.OccupiedSecretSlots + extra == want || report == null || !report.Ignored.Add(field)) return;
        report.Notes.Add($"{field}: engine {player.SecretZone.OccupiedSecretSlots + extra} where the record says {want}; the record carries"
            + " only the number of secrets, so the state was reset without them and this count is not compared again");
    }
}
