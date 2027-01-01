using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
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
using static LeagueSim.ReplayResync;

namespace LeagueSim;

internal static class ReplaySubstitute
{
    // 记录点名换上的替身，按对局实例记（克隆各记各的）：步号 → 换上的实体号。替身打出去之后，
    // AdoptPlayedStandIn 照记录的下一段状态贴它的身材。
    internal static readonly ConditionalWeakTable<Game, List<(int Step, int EntityId)>> SwappedStandIns = new();

    // 记录里这只随从的出场状态：从这一步之后的状态起找打出去的那只（卡名 = 记录点名的 ID），最后落到 final。
    private static MinionState RecordedMinion(ReplayRecord record, int s, int actor, string id)
    {
        for (int i = s + 1; i < record.Steps.Count; i++)
        {
            var hit = record.Steps[i].State?.Player(actor)?.Board?.FirstOrDefault(m => m.Card == id);
            if (hit != null) return hit;
        }
        return record.Final?.Player(actor)?.Board?.FirstOrDefault(m => m.Card == id);
    }

    // 匿名牌库的重复占位卡会令缚链者拉兹的战吼失效。只验证本次技能的实付价，不替未知牌库断言整局无重复。
    private static void TryFreePower(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        var step = record.Steps[s];
        if (step.Source is not { Zone: "PLAY", Kind: "HERO_POWER", Card: not null } src || step.Block != "PLAY"
            || step.Actor == record.LocalPlayer || src.Player != step.Actor || IsEngineRecord(record)
            || record.DeckOf(step.Actor) != null || step.Turn != game.Turn) return;
        var before = step.State?.Player(step.Actor);
        var next = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
        var after = next?.Player(step.Actor);
        if (next?.Turn != step.Turn || next.P1?.Hero == null || next.P2?.Hero == null
            || before?.ManaLeft != 0 || after?.ManaLeft != 0 || before.Mana != after.Mana
            || before.Power is not { Used: false } || after.Power is not { Used: true }
            || before.Power.Card != src.Card || after.Power.Card != src.Card) return;
        var actor = Player(game, step.Actor);
        if (actor.RemainingMana != 0 || actor.Hero.HeroPower?.Card.Id != src.Card || actor.Hero.HeroPower.Cost <= 0
            || !actor.BoardZone.Any(m => m.Card.Id == "CFM_020") || actor.DeckZone.Count(c => DeckScripting.IsFillerId(c.Card.Id)) < 2
            || actor.DeckZone.Where(c => !DeckScripting.IsFillerId(c.Card.Id)).GroupBy(c => c.Card.Identity).Any(g => g.Count() > 1)) return;
        bool played = false;
        for (int i = s - 1; i >= 0 && record.Steps[i].Turn == step.Turn; i--)
            if (record.Steps[i] is { Block: "PLAY", Source: { Zone: "HAND", Card: "CFM_020" } } prior && prior.Actor == step.Actor)
            {
                played = true;
                break;
            }
        if (!played || Runner.Legal(game).OfType<HeroPowerTask>().Any()) return;
        foreach (int burn in PowerDrawOffsets(game, record, step, next))
        {
            var clone = game.CloneExact();
            ReplayRetry.BurnRandom(clone, burn);
            CostRules.AddNextHeroPowerRule(Player(clone, step.Actor), setCost: 0, expiryTurn: step.Turn);
            if (ReplayMatch.FindTask(clone, Runner.Legal(clone), record, s, out var task, out _, out _, 0) != null
                || task is not HeroPowerTask || !Runner.Act(clone, task) || HasPendingChoice(clone)
                || ReplayState.CompareState(clone, next, record.LocalPlayer, null, true).Count != 0) continue;
            ReplayRetry.BurnRandom(game, burn);
            CostRules.AddNextHeroPowerRule(actor, setCost: 0, expiryTurn: step.Turn);
            report?.RetriedSteps.Add(s + 1);
            report?.Retries.Add($"step {s + 1}: inferred a single free hero power after CFM_020 from the recorded result"
                + $", {burn} random draws burned");
            return;
        }
    }

    // 亡语连续抽两次邪能法术。只在记录完整保留原手牌并揭示两张新牌时，预筛随机流上的相邻结果。
    // 预筛不改动原局。即使两张牌都命中，仍须由技能实算并核对下一状态。
    private static IEnumerable<int> PowerDrawOffsets(Game game, ReplayRecord record, StepInfo step, StateInfo next)
    {
        yield return 0;
        if (step.Target is not { Kind: "MINION", Zone: "PLAY", Card: "TLC_467", Pos: > 0 } target
            || target.Player != record.LocalPlayer) yield break;
        var owner = Player(game, record.LocalPlayer);
        var hand = step.State.Player(record.LocalPlayer)?.Hand;
        var result = next.Player(record.LocalPlayer)?.Hand;
        if (hand == null || result == null || result.Count != hand.Count + 2 || !hand.SequenceEqual(result.Take(hand.Count))
            || target.Pos > owner.BoardZone.SlotCount || owner.BoardZone.GetSlot(target.Pos - 1) is not Minion stone
            || stone.Card.Id != target.Card || stone.IsSilenced) yield break;
        var pool = OfflineCardPools.Candidates(game, owner.HeroClass,
            OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: 7), stone.Card.AssetId);
        if (!pool.Any(c => c.Id == result[^2]) || !pool.Any(c => c.Id == result[^1])) yield break;
        var random = ReplayRetry.RandomSource(game).Clone();
        string previous = pool[random.Next(pool.Count)].Id;
        for (int offset = 0; offset < 131072; offset++)
        {
            string current = pool[random.Next(pool.Count)].Id;
            if (offset > 0 && previous == result[^2] && current == result[^1])
            {
                yield return offset;
                yield break;
            }
            previous = current;
        }
    }

    // 对手打出的手牌，日志到打出时才揭晓。重演时引擎手里那张可能是随机生成的另一张（发现、随机给牌），
    // 或者引擎根本没生成出来。记录说此刻手里有它而引擎手里没有：照记录换进来，换掉一张记录里没揭晓的牌，
    // 手牌张数不变。这是重放时照记录补的，记一笔发现，不算对不上。
    internal static string EnsureHandCard(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        var step = record.Steps[s];
        if (step.Source?.Kind == "HERO_POWER") TryFreePower(game, record, s, report);
        if (step.Kind == "choice" || step.Actor == record.LocalPlayer || step.Source?.Zone != "HAND" || step.Source.Card == null)
            return null;
        var actor = Player(game, step.Actor);
        string want = step.Source.Card;
        var present = actor.HandZone.FirstOrDefault(card => ReplayCapture.SameCard(card.Card.Id, want));
        if (present != null)
        {
            // 引擎手里已经有这张牌，但它的费用可能少了重演看不见的减费（例如 12_15_19_00_38-22 的 TSC_940：
            // 第一次深海来客减的是真实牌库底的牌，重演后来补种进牌库的那张没吃到减费）。记录说这回合打得出，
            // 就照记录的实付价（两条状态的法力差）把价压到能出，读不出退回剩的法力（和下面新换进来的那条
            // 同一条规矩）。
            // 这条路也接住牌库摆位种出来的手牌（ScriptTop/Plant 换上的）：登记进替身账，打出去之后
            // AdoptPlayedStandIn 照记录贴身材——牌库里的加成（战吼随从 +1/+1 那族）重演看不见，引擎
            // 手里那张是白板（12_25_18_57_05-03 第 33 步：萨维斯 4/4 对记录 6/6）。
            SwappedStandIns.GetOrCreateValue(game).Add((s, present.Id));
            MakeAffordable(actor, present, want, report, s + 1, RecordedPlayCost(record, s));
            return null;
        }
        Card card = ReplayCapture.CardOf(want);
        if (card == null) return $"cannot replay step {s + 1} (turn {step.Turn}): p{step.Actor} plays {want}: the engine does not have this card";
        var known = Multiset((step.State?.Player(step.Actor)?.Hand ?? new List<string>()).Where(id => id != null));
        var engineCounts = Multiset(actor.HandZone.Select(item => item.Card.Id));
        // 替身的人选：记录没点名的槽位（null）照旧让；点名的 ID 引擎里多出来的那份也可以让——那是重演方自己
        // 生成的替身，记录点名的份数别的副本已经满足了（对手手里全是引擎生成的牌、没有「没揭晓的
        // 槽位」可换的那一类）。同分时先填充卡、先引擎生成的牌，起手发到的真牌最后；记录说的那个手牌位置上的
        // 永远最优先（打了另一张，之后的手牌次序就对不上）。
        IPlayable victim = null;
        int bestScore = int.MaxValue;
        foreach (var held in actor.HandZone)
        {
            string id = held.Card.Id;
            bool named = known.TryGetValue(id, out int wanted) && wanted > 0;
            if (named && (!engineCounts.TryGetValue(id, out int copies) || copies <= wanted)) continue;
            // 带着附魔的替身优先（明澈圣契抽到并 +2/+1 的那张，牌被点名打出时要带着加成换过去——
            // 两局 TID_077/ETC_418）：附魔越多越优先于没附魔的填充卡；记录的手牌位置只是
            // 同分时的先后（对手的手牌次序日志不记，按集合比）。
            int enchantments = held.AppliedEnchantments?.Count ?? 0;
            int score = (named ? 4 : 0)
                + (DeckScripting.IsFillerId(id) ? 0
                    : HiddenZoneRules.ProvenanceOf(held).Kind == ProvenanceKind.Opening ? 2 : 1)
                - 2 * Math.Min(enchantments, 3)
                - (step.Source.Pos == held.ZonePosition + 1 ? 1 : 0);
            if (score < bestScore) { bestScore = score; victim = held; }
        }
        // 手里的牌记录都点名了、也没有多余副本：没有能换的。不补，照常去找合法的决定，找不到就在那儿报。
        if (victim == null) return null;
        // 记录点名奇利亚斯画框（组装体的实体 id 就是画法框，比卡时按 TOY_330 认，ReplayCapture.EngineId）：
        // 从记录的攻血（和嘲讽）拟合模块对，走引擎自己的合成装上真正的组装卡——Pylon 的「其他随从 +1 攻击」
        // 光环、Ticking 的按随从降费这些异能跟着模块一起回来（卡表的画框行是 0/0 占位，数值全在实体标签里，
        // game-2026_12_14_22_03_28-01 就是它）。拟合不中（状态没出现、八模块两两都齐不上的）
        // 照旧落画框架、把攻血写上——那一版残余的差异由状态对齐和法力采纳兜着。
        Card build = card;
        MinionState zilliax = null;
        if (DeckbuildingRules.IsZilliaxArt(want))
        {
            zilliax = RecordedMinion(record, s, step.Actor, want);
            if (zilliax != null)
            {
                Card fitted = FitZilliax(actor, zilliax);
                if (fitted != null)
                {
                    build = fitted;
                    report?.Notes.Add($"step {s + 1}: {want} is an assembled Zilliax; the module pair is fitted from the"
                        + $" record's board ({zilliax.Attack}/{zilliax.Health}{(zilliax.Taunt ? ", taunt" : "")})"
                        + " and built through the engine's own composition (the modules' behaviours come with it)");
                    zilliax = null;
                }
            }
        }
        // 原位换定义（ChangeEntityBlock，保留附魔和费用修正），不另起实体：替身保留替身牌进手以来的全部
        // 在手居住史——黑暗执事 BE_012 的就绪门槛（在手时施放过暗影法术）按实体号的居住窗口数施放，
        // 另起一张窗口是空的、门槛恒 0、战吼整段不跑（game-2026_12_11_22_11_40-02 第 37-38 步、
        // 12_19_15_50_05-19 第 38-39 步那一族）；「在手牌里变过」的附魔和费用（BE_221e2 的抽牌减费、
        // 弗洛普 BOT_434 的 3/4）也跟着实体走，不换就丢。定义标签没有跟着实体走的（引擎的实体标签缺了
        // 就回定义读），换完的定义即刻生效。这个实体号记进替身账，打出去之后 AdoptPlayedStandIn
        // 照记录贴身材。
        string hadId = victim.Card.Id;
        var created = Generic.ChangeEntityBlock(actor, victim, build, false);
        if (created is Minion rebased && (rebased.AttackDamage != build.ATK || rebased.BaseHealth != build.Health))
        {
            // 原位换卡是「这个实体本来就是这张牌」的写法：攻血读数按新定义落一次（被召唤过又回手的替身
            // 身上留着旧定义的缓存，另起一张是没有这份缓存的，这里补齐）。
            rebased.AttackDamage = build.ATK;
            rebased.BaseHealth = build.Health;
        }
        if (zilliax != null)
        {
            // 画框架本身 0/0：记录的攻血（和嘲讽）在进手时写上（AV_130 同一条路：手牌标签随进场带入），
            // 不然框架当场死。
            created[GameTag.ATK] = zilliax.Attack;
            created[GameTag.HEALTH] = zilliax.Health;
            if (zilliax.Taunt) created[GameTag.TAUNT] = 1;
            report?.Notes.Add($"step {s + 1}: {want} is a Zilliax art frame; its module stats come from the record's board"
                + $" ({zilliax.Attack}/{zilliax.Health}{(zilliax.Taunt ? ", taunt" : "")}), adopted onto the stand-in");
        }
        var swaps = SwappedStandIns.GetOrCreateValue(game);
        swaps.Add((s, victim.Id));
        report?.Notes.Add($"step {s + 1}: p{step.Actor} plays {want}: the replay's hand did not hold it (it was generated at random),"
            + $" the stand-in {hadId} becomes it in place (its hand residence, enchantments and cost"
            + " modifiers carry over)");
        // 换进来的牌带着引擎默认的费用；记录里这一下实际付多少是记录两条状态的法力差（重演看不见的在手
        // 减费那类），付不出就压到那个数——差值用一枚永久的 SUB 修正压住（CostRules.AddModifier 的标量
        // 留在实体上，随光环重算一起生效）。记录里读不出付价（上一步或下一段状态缺着）时退回老口径：
        // 压到现在剩的法力。设多了还是出不起、设少了之后法力对不上，都会报在那一步。
        MakeAffordable(actor, created, want, report, s + 1, RecordedPlayCost(record, s));
        return null;
    }

    /// <summary>仅在同回合且法力水晶没有变化时从余额推断对手的付价。</summary>
    internal static int? RecordedPlayCost(ReplayRecord record, int s)
    {
        var step = record.Steps[s];
        if (step.Source?.Zone != "HAND" || step.Source.Card == null) return null;
        if (step.Block != null && step.Block != "PLAY") return null;
        int? before = step.State?.Player(step.Actor)?.ManaLeft;
        var afterState = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
        // 跳费和返费会同时改变余额。星夜露宿后两次选择不在对手日志里，保留引擎价格供分支验证。
        if (afterState?.Turn != step.Turn || step.State?.Player(step.Actor)?.Mana != afterState?.Player(step.Actor)?.Mana
            || step.Source.Card == "VAC_907") return null;
        int? after = afterState?.Player(step.Actor)?.ManaLeft;
        if (before == null || after == null || before.Value < after.Value) return null;
        return before.Value - after.Value;
    }

    // 记录说出得起的牌，引擎因为看不见的减费（补种进牌库没吃到早先的减费、发现时的减费被丢掉那类）
    // 价格高了：记录读得出这一下的实付价（两条状态的法力差）就压到那个数，读不出退回老口径——压到
    // 当前剩的法力。目标取两者里小的（剩的法力比记录的实付价还低时压不到记录的数，出得起要紧）。
    // 都用永久的 SUB 修正压住（光环重算也顶不掉）。
    internal static void MakeAffordable(Controller actor, IPlayable card, string want, ReplayReport report, int number,
        int? recordedCost = null)
    {
        int target = Math.Min(recordedCost ?? int.MaxValue, Math.Max(0, actor.RemainingMana));
        if (card.Cost <= target) return;
        int had = card.Cost;
        int gap = had - target;
        // 永久修正本身就会改标量，先写 Cost 再扣一次会把同一折扣应用两次。
        CostRules.AddModifier((Playable)card, EffectOperator.SUB, gap);
        report?.Notes.Add($"step {number}: {want}'s cost set from {had} to {card.Cost}"
            + (recordedCost.HasValue
                ? " (the record's mana balance prices this play there"
                : " (the record plays it with less mana than the engine's price")
            + "; the reduction came from an effect the replay cannot see; a permanent cost modifier holds it there)");
    }

    // 从记录的出场数值拟合奇利亚斯的模块对：八个模块两两合成，攻血都对上、嘲讽一致的候选里，
    // 先取合成卡没有触发器的那对（ game-2026_12_14_22_03_28-01：3/5 有两对——
    // 能量+避雷针和上发条+避雷针，两对都带避雷针的光环分不出；能量模块「回合开始翻倍攻击」的
    // 触发器会把攻翻到 6，记录里它一直是 3，所以排除带触发的），再取带光环的（避雷针的
    // 「你的其他随从 +1 攻击」是状态里看得见的那条异能）。分不出就取第一个候选（模块按卡表序）。
    // 装错了差异照常报。
    /// <summary>从落地后的可见攻血扣除既有战场光环，再选择对应的模块组合。</summary>
    internal static Card FitZilliax(Controller actor, MinionState played)
    {
        var bonus = SabberStoneCore.Auras.Aura.UnconditionalBoardStats(actor);
        var modules = DeckbuildingRules.ZilliaxModules
            .Select(id => ReplayCapture.CardOf(id))
            .Where(m => m != null)
            .ToList();
        Card best = null;
        int Rank(Card c)
        {
            if (c.Power?.Trigger != null) return 0;   // 有触发器（回合开始翻倍那类）：最不可信
            if (c.Power?.Aura != null) return 2;      // 无触发带光环（避雷针的 +1 攻击是状态里看得见的）
            return 1;                                 // 无触发无光环
        }
        for (int i = 0; i < modules.Count; i++)
            for (int j = i + 1; j < modules.Count; j++)
            {
                Card composed;
                try { composed = GeneratedDefinitionRules.Deluxe(modules[i], modules[j]); }
                catch (Exception caught) when (caught is OverflowException or ArgumentException) { continue; }
                if (composed.ATK + bonus.Attack != played.Attack || composed.Health + bonus.Health != played.Health) continue;
                if (played.Taunt && composed[GameTag.TAUNT] != 1) continue;
                if (best == null || Rank(composed) > Rank(best)) best = composed;
            }
        return best;
    }

    // 手牌/牌库按原下标换实体（和 PlaceCard 的换实体同一条路），别的区（被施放、被弃、候选区）
    // ChangeEntityBlock 原位换卡。张数不动；引擎没有点名的卡时调用方在答之前已经照旧报了。
    // 这张实体要是已经出了区（无处可寻）：记一笔，等记录再点名它的时候 EnsureHandCard 会补。
    internal static string AdoptPickedEntity(Game game, Controller actor, int offerEntityId, string want, ReplayReport report, int number)
    {
        Card card = ReplayCapture.CardOf(want);
        if (card == null) return null;
        // 泰坦技能的衍生物（TTN_429t 那类）不是任何区里的实体：技能牌不建实体、不进任何区域
        // （Actions/TitanRules），把答掉的选项换成它只会污染局面（换出来的牌哪儿都不在，真技能也没用上）。
        // 技能声明（Card.TitanAbilities）在引擎内部、重演这边够不着，照卡面认（IsTitanAbilityToken）。
        if (IsTitanAbilityToken(card))
        {
            NoteOnce(report, $"token {want}", $"step {number}: the record's pick {want} is a titan ability token and is no"
                + " entity in any zone; the answered offer stays as it is and no card is swapped in");
            return null;
        }
        IPlayable entity = game.IdEntityDic.TryGetValue(offerEntityId, out var found) ? found : null;
        if (entity == null || entity.Zone == null)
        {
            NoteOnce(report, $"adopt pick {want}", $"step {number}: the answered offer is gone; {want} is only planted"
                + " when the record names it again");
            return null;
        }
        // 干系实体（牌库真身）先记下：手牌/牌库原位换卡可能换掉实体对象，标签还是从原实体读。
        int boundId = entity[DiscoverRealRules.BoundEntity];
        // 原位换卡（ChangeEntityBlock，removeEnchantments=false）：保留替身身上的附魔和费用修正——
        // 发现时挂上的减费（远古雕文 UNG_941 的 -2、伊利达雷研习 YOP_001 的 -1 那类）和效果加过的属性
        // 都跟着这张牌。以前手牌/牌库走「拿走旧的、照定义另起一张」，减费和加成全丢，下一打不出去
        // （ 12_08_18_56_32-15 YOP_019、12_09_19_44_28-14 DMF_187、19_10_50_36-04 TOY_913）。
        if (entity.Zone == actor.HandZone || entity.Zone == actor.DeckZone)
            Generic.ChangeEntityBlock(actor, entity, card, false);
        else
            Generic.ChangeEntityBlock(actor, entity, card, true);
        if (boundId != 0 && game.IdEntityDic.TryGetValue(boundId, out var bound) && bound?.Zone == actor.DeckZone
            && !ReplayCapture.SameCard(bound.Card.Id, card.Id))
            Generic.ChangeEntityBlock(actor, bound, card, true);
        return null;
    }

    /// <summary>
    /// 答一个「选项替身」之前先把它绑定的牌库真身换成记录点名的牌：挖底（TID_714）的护甲在答案落下的
    /// 那一刻就读真身的当前费用，晚一步换读到的是替身牌库里的填充卡（6 费），护甲多给 5 点
    /// （ 16_19_43_12-26、14_19_14_53-17、20_10_32_41-60）。
    /// </summary>
    internal static void PrepareBoundEntity(Game game, Controller actor, int offerEntityId, string want)
    {
        if (offerEntityId == 0 || want == null) return;
        Card card = ReplayCapture.CardOf(want);
        if (card == null) return;
        if (!game.IdEntityDic.TryGetValue(offerEntityId, out var found) || !(found is IPlayable offer)) return;
        int boundId = offer[DiscoverRealRules.BoundEntity];
        if (boundId == 0 || !game.IdEntityDic.TryGetValue(boundId, out var bound) || bound?.Zone != actor.DeckZone) return;
        if (!ReplayCapture.SameCard(bound.Card.Id, card.Id))
        {
            // 深海来客（TSC_940）这类效果先改费用再探底，减费直接落在牌库那张实体上（无历史模式的纯减费
            // 不保留附魔实体）：替身和摆进底段的真牌都可能带着它。费用与卡面不一致就保留附魔换体，费用
            // 管理器照新卡的印刷费用重算（EntityChanged 把已有的减费运算搬到新价上），不能把已存在的减费
            // 清掉——12_15_19_00_38-22 第 71 步：底段真牌换体成 GDB_142 时减费被摘，护甲恰好多 3。
            bool modified = bound.Cost != bound.Card.Cost;
            Generic.ChangeEntityBlock(actor, bound, card, !modified);
        }
    }

    // 泰坦技能牌照卡面认（TTN_429t、TTN_429t2、YOG_516t 那类）：0 费法术、ID 是「去掉尾巴 t/t 数字之后还在
    // 引擎里的另一张牌」。头牌不是泰坦也认不出（引擎的技能声明内部够不着），这一条没有更硬的凭据——认错的
    // 代价只是一次换牌被跳过、记一笔发现。
    private static bool IsTitanAbilityToken(Card card)
    {
        if (card == null || card.Type != CardType.SPELL || card.Cost != 0) return false;
        string id = card.Id;
        int cut = id.Length;
        while (cut > 0 && id[cut - 1] >= '0' && id[cut - 1] <= '9') cut--;
        if (cut == 0 || id[cut - 1] != 't') return false;
        string head = id.Substring(0, cut - 1);
        if (head.Length == 0) return false;
        Card headCard = ReplayCapture.CardOf(head);
        return headCard != null && !ReferenceEquals(headCard, card);
    }

    // 选择答掉之后，点名的牌落到了实机把它放下的地方，而引擎在同一格上落的是别的。两种来历：替身答的发现
    // （选项实体在召唤落地时被吃掉，AdoptPickedEntity 无处可换，棋盘上留的是替身召唤的那张）；pick 就在
    // 选项里、答得也对，但召唤随后落到格子上的随机结果是引擎自己的牌而不是点名的（YOP_004 的格子落成了
    // GDB_862 那类）。只要 pick 在下一步的状态里作为棋盘随从落在具体的格子上、引擎那一格不是它，就照可见
    // 结果把那一格换成点名的牌（ChangeEntityBlock + Fit，TryForcedSummon 同一条路）。其余门槛照旧：记录
    // 下一状态的棋盘数目和引擎一致（只许换、不许插不许删）、点名的牌最多落在四个格子上；引擎棋盘上已经有
    // 同名的随从、又不在点名的格子上就不再换（两张重名把真身挤掉）；换完还有别的差异就照常走下一步的比较
    // ——真正的引擎错不许被它盖住。
    internal static void AdoptPickOutcome(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        if (IsEngineRecord(record) || report == null) return;
        var step = record.Steps[s];
        if (step.Kind != "choice") return;
        string pick = step.PickedCard;
        if (pick == null || ReplayCapture.CardOf(pick) == null) return;
        var next = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
        if (next == null) return;
        var wantBoard = next.Player(step.Actor)?.Board;
        if (wantBoard == null) return;
        var slots = new List<int>();
        for (int i = 0; i < wantBoard.Count; i++)
            if (wantBoard[i]?.Card != null && ReplayCapture.SameCard(wantBoard[i].Card, pick))
                slots.Add(i);
        if (slots.Count == 0 || slots.Count > 4) return;
        var actor = Player(game, step.Actor);
        if (actor.BoardZone.Count != wantBoard.Count) return;   // 数目不一致：那是召唤数目的事，不许在这里换
        var named = new HashSet<int>(slots);
        foreach (int i in slots)
        {
            var want = wantBoard[i];
            var have = actor.BoardZone[i];
            if (ReplayCapture.SameCard(have.Card.Id, want.Card)) continue;
            Card card = ReplayCapture.CardOf(want.Card);
            if (card == null) return;
            // 引擎棋盘上已经有同名的随从、又不在记录点名的格子上：再换就是两张重名、把真身挤掉
            // （BT_703 换上、恩佐斯被顶到尾后那类）。这一格不动，记一笔，让后面的状态校正（Resync）去贴。
            bool duplicate = false;
            for (int j = 0; j < actor.BoardZone.Count && !duplicate; j++)
                if (j != i && !named.Contains(j)
                    && ReplayCapture.SameCard(actor.BoardZone[j].Card.Id, want.Card)) duplicate = true;
            if (duplicate)
            {
                NoteOnce(report, $"pick outcome skip {pick}@{s}", $"step {s + 1}: the record's pick {pick} would be re-skinned onto"
                    + $" p{step.Actor}'s board slot {i + 1}, but the engine already holds a {want.Card} elsewhere on the board;"
                    + " the slot is left for the state resync to settle");
                continue;
            }
            Generic.ChangeEntityBlock(actor, have, card, true);
            Fit(have, want);
            NoteOnce(report, $"pick outcome {pick}@{s}",
                $"step {s + 1}: the record's pick {pick} is adopted by its visible outcome at p{step.Actor}'s"
                + $" board slot {i + 1} (the answered offer was consumed by the summon)");
        }
    }

    // 记录点名换上的替身（对手手牌里现换的，或牌库摆位种出来再抽起的）打出去之后，身材以记录的下一段
    // 状态为准：真实对局里这张牌「在手牌或牌库里就变过」（弗洛普 BOT_434 的 3/4、特布勒斯给牌库随从
    // +1/+1 那类），重演补不回那份加成（证据 game-2026_12_11_08_46_21-07 第 36 步：替身泰坦打出，记录里
    // 3/4、引擎按定义 5/7）。只认窄形状：打出的那张卡在记录下一段战场上的行恰好比之前一段多一张（多出来
    // 的那张就是它），引擎的战场张数也一致；对不出唯一一行就不动，照旧报。
    // 只贴攻血，exhausted 照旧（刚打出的随从该是失调，记录那行常是客户端没写标签的缺省）。
    internal static void AdoptPlayedStandIn(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        if (IsEngineRecord(record) || report == null) return;
        var step = record.Steps[s];
        var src = step.Source;
        if (src?.Zone != "HAND" || src.Card == null) return;
        if (!SwappedStandIns.TryGetValue(game, out var swaps)) return;
        int standInId = 0;
        foreach (var (swapStep, entityId) in swaps)
            if (swapStep == s) { standInId = entityId; break; }
        if (standInId == 0) return;
        var next = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
        var wantBoard = next?.Player(step.Actor)?.Board;
        var hadBoard = step.State?.Player(step.Actor)?.Board;
        if (wantBoard == null || hadBoard == null) return;
        string Row(MinionState minion) =>
            $"{minion.Card}|{minion.Attack}|{minion.Health}|{minion.Taunt}|{minion.Exhausted}";
        var had = hadBoard.Where(row => ReplayCapture.SameCard(row.Card, src.Card)).Select(Row).ToList();
        var want = wantBoard.Where(row => ReplayCapture.SameCard(row.Card, src.Card)).ToList();
        if (want.Count != had.Count + 1) return;
        MinionState played = null;
        foreach (var row in want)
        {
            if (had.Remove(Row(row))) continue;
            if (played != null) return;     // 多于一张对不上：形状不窄，不动
            played = row;
        }
        if (played == null) return;
        var actor = Player(game, step.Actor);
        if (actor.BoardZone.Count != wantBoard.Count) return;   // 召唤数目不一致：那是召唤的事，不许在这里改
        if (game.IdEntityDic.TryGetValue(standInId, out var entity) && entity?.Zone == actor.BoardZone
            && entity is Minion minion && (minion.AttackDamage != played.Attack || minion.Health != played.Health))
        {
            FitBody(minion, played.Attack, played.Health);
            NoteOnce(report, $"stand-in body {src.Card}@{s}", $"step {s + 1}: the stand-in {src.Card} p{step.Actor} played is"
                + $" fitted to the record's body ({played.Attack}/{played.Health}); the change happened to the card while"
                + " it was in the record's hand or deck and the replay cannot see it");
        }
    }

    // 动作结算之后的落位采纳：引擎的棋盘若与记录下一状态是同一批随从、只是次序不同，照记录重排
    // （ReplayResync.AdoptBoardOrder）。形状最早在古神激活上认出（军团分支 BE_017t5 的召唤引擎落在
    // 场尾、零售 patch 37.2 修过「Army of N'Zoth 的随从召唤在错误的位置」，记录是修复后的行为），
    // 亡语级联、战吼召唤的夹位（新召的两只一只在打出者左侧、一只在右侧那类）是同一族：落位以记录为准
    // （owner 裁决 #2）。挂着的选择不动：激活的分支留给后面的步答——那时引擎还没召出记录里的随从，
    // 次序差无从谈起（真对不上的，比较照旧报，换答梯子去救）。只认棋盘完全同一批的形状：多一只、
    // 少一只、卡不同都不动（那是召唤数目的事，TryForcedSummon 管）。
    internal static void AdoptActivationLanding(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        if (IsEngineRecord(record) || report == null) return;
        var step = record.Steps[s];
        if (step.Source == null) return;
        if (HasPendingChoice(game)) return;
        var want = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
        if (want == null) return;
        foreach (int p in new[] { 1, 2 })
            AdoptBoardOrder(Player(game, p), p, want.Player(p)?.Board, report, $"step {s + 1}");
    }
}
