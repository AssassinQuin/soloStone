using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// XL Seedlock（亡语种子术）的线策略（牌表 data/league/wild-meta-2026-12.json 的 XL Seedlock、games 最多的
/// version 926f2d2f6f02，40 卡雷纳索尔；策略 kind 名 line-seedlock；注册行在 Policies.cs/Sampling.cs）：
/// 照打法指导（private/train-run/expert-lines/guide-xl-seedlock.md）打——T1 恶魔之种，自伤卡
/// （图书管理员/批量生产/晶化师/灵魂炸弹/源质晶簇/亡者复生/地狱烈焰/灵魂冻结/赛车回火）推进三段
/// 「本方回合受到 12 点伤害」的任务线，第三段把枯萎化身塔姆辛送进手；巨人（熔核/血肉/恐魔）在
/// 塔姆辛之前全部收割（塔姆辛转向后自己不再掉血，巨人的自伤折扣就死了）；塔姆辛战吼把之后所有
/// 自伤转嫁给对面，自伤泵变成每回合稳定输出，生命分流也跟着转向；防守靠治疗石兜底（0 费回满
/// 本回合伤害）、亵渎/地狱烈焰/超光子弹幕清场、烂苹果/黑暗契约回血。
/// 它在模拟器里，不在引擎里：点名卡牌 ID 是它的本职，引擎一行不动。
/// 引擎口径按引擎语义写（guide 写的和引擎不一致处，以引擎为准，逐条记录在 SeedlockProof.cs 头注）：
/// 任务进度只数本方来源对自己英雄的伤害，疲劳与对方来源不给进度、超额不结转；奖励只在每段完成
/// 当场结算（吸血打对面 3），英雄能力不会变成打 3；熔核巨人按全对局累计已受伤害降价（不是每缺 1 血）；
/// 超光子弹幕是敌方全体随机均摊，没有「挑分配」。
/// <para>线是看局面判断下一步的：网络走岔一步之后的局面，老师照样标得出答案。</para>
/// <para>阶段（写进样本的 phase，训练按它加权、分阶段报吻合率）：
/// 1 换牌，2 普通出牌（交给贪心），3 抽滤（灵界抽 3、咒怨之墓的发现挑选、芬利整手换库底），
/// 4 防守（治疗石兜底/烂苹果/黑暗契约回血，亵渎/地狱烈焰/超光子弹幕/火焰灾祸/掩息海星清场），
/// 5 任务线（任务牌起手 + 自伤泵 + 塔姆辛之后的转嫁倾泻），6 巨人收割（熔核/血肉/恐魔 + 塔姆辛战吼的
/// 安全闸），7 斩杀倾泻（塔姆辛在场时手里的自伤全是对面脸）。</para>
/// <para>每局的统计（<see cref="Watch"/> 写的 8 个数）：0 任务牌恶魔之种打出的回合（0=没有），
/// 1 塔姆辛进手的回合（任务线第三段完成，0=没有），2 塔姆辛打出的回合（0=没有），3 自伤泵打出的次数，
/// 4 治疗石打出的次数，5 熔核或血肉巨人首次落地的回合（0=没有），6 恐魔落地的回合（0=没有），
/// 7 防守 AoE（亵渎/地狱烈焰/子弹幕/火焰灾祸）打出的次数。</para>
/// </summary>
public sealed class SeedlockLinePolicy : IJudging
{
    public const int PhaseMulligan = 1, PhaseOrdinary = 2, PhaseDig = 3, PhaseDefend = 4, PhaseSeed = 5,
        PhaseGiants = 6, PhaseFinish = 7;

    private const string Seed = "SW_091", SeedT = "SW_091t", SeedT3 = "SW_091t3", Tamsin = "SW_091t4", Redirect = "SW_091t5";
    private const string Librarian = "LOOT_014", MassProd = "MIS_707", Crystallizer = "BOT_447", SpiritBomb = "BOT_222";
    private const string Geode = "DEEP_030", RaiseDead = "SCH_514", Backfire = "YOP_033", Hellfire = "CS2_062";
    private const string Soulfreeze = "DEEP_032", Broom = "SCH_311", DarkPact = "LOOT_017", Plague = "ULD_717";
    private const string Defile = "ICC_041", Soularium = "BOT_568", Catacombs = "TLC_451", Apple = "EDR_482";
    private const string Stone = "GDB_125", Barrage = "TIME_027", Finley = "TSC_908", Starfish = "TSC_926";
    private const string Manager = "ETC_080", Renathal = "REV_018", Horror = "TTN_462", FleshGiant = "SCH_140";
    private const string MoltenGiant = "EX1_620", Coin = "GAME_005";

    /// <summary>治疗石的兜底线（指导决策点 1）：本回合已受伤害攒到这么多就回满，把自伤变成无代价。</summary>
    public const int StoneBankLine = 6;
    /// <summary>缺血线（指导 §4 T4-5）：有效血低于它时回血优先于打进度。</summary>
    public const int HealHold = 15;
    /// <summary>烂苹果的血线闸（指导错误条）：有效血高于它不打（满血打它等于白吃延迟自伤、浪费回血）。</summary>
    public const int AppleHealLine = 30;
    /// <summary>自伤预算的安全垫（指导决策点 1）：预算 = 有效血 − 对面斩杀 − 这条垫。</summary>
    public const int PumpSafety = 5;
    /// <summary>塔姆辛的安全垫：对面场面斩杀离有效血 3 点以内不出战吼（指导 §4 T6+）。</summary>
    public const int TamsinSafety = 3;
    /// <summary>恐魔的安全垫（指导决策点 6）：落地先休眠一回合，对面凑得出斩杀时不赌。</summary>
    public const int HorrorSafety = 2;
    /// <summary>亵渎的 1 血怪链下限（指导决策点 2）：全场可死的 1 血怪不足两只不扫。</summary>
    public const int DefileChainLine = 2;
    /// <summary>地狱烈焰的清场下限（指导 §4 T3）：对面 3+ 随从才连自己一起打。</summary>
    public const int HellfireBoardLine = 3;
    /// <summary>超光子弹幕的清场下限：对面 2+ 随从就开（6+法强点在敌方全体随机均摊）。</summary>
    public const int BarrageBoardLine = 2;
    /// <summary>掩息海星的威胁线：对面单只攻过这条才值得把自己的亡语也一起盖掉。</summary>
    public const int StarfishThreat = 5;
    /// <summary>火焰灾祸祭品的费用上限：己方全场都是这个价以下的杂毛才整场祭掉（巨人不祭）。</summary>
    public const int PlagueFeedCost = 2;
    /// <summary>灵界的手牌上限与剩蓝下限（指导 §4 T3、错误条）：抽 3 张临时牌要当回合用掉，没蓝不开。</summary>
    public const int SoulariumHandLine = 5, SoulariumManaHold = 3;
    /// <summary>芬利的换手闸（指导决策点 3）：任务线中途不换；手牌到这么多张、且其余全是高费废牌才整手换库底。</summary>
    public const int FinleyHandLine = 4, FinleyCostLine = 3, FinleyDeckHold = 4;
    /// <summary>抽滤停手线：牌库剩这么多张不再抽（疲劳暴毙）；手牌到上限不再抽（溢出烧牌）。
    /// 控制流的收敛线按指导 §4 的「牌库 &lt;5 收敛打巨人」另算，见 FatigueHoldFor。</summary>
    public const int FatigueHold = 2, HandCap = 10;

    private readonly IPolicy _fallback;
    private Game _game;
    private int _turn = -1, _burnThisTurn;
    public string Name => "line-seedlock";

    public SeedlockLinePolicy(IPolicy fallback) => _fallback = fallback;

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) => Judge(game, player, legal).Task;

    /// <summary>最近一次判的结果。录音策略拿它当答案：老师自己打的局面，答案就是它刚才那一步，不重判一遍。</summary>
    public (PlayerTask Task, int Phase) Last { get; private set; }

    public (PlayerTask Task, int Phase) Judge(Game game, Controller me, IReadOnlyList<PlayerTask> legal) => Last = Decide(game, me, legal);

    private (PlayerTask Task, int Phase) Decide(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (!ReferenceEquals(game, _game) || game.Turn != _turn) { _game = game; _turn = game.Turn; _burnThisTurn = 0; }
        if (me.Choice?.ChoiceType == ChoiceType.MULLIGAN)
            return (KeepCards(me, legal), PhaseMulligan);
        if (legal.Count != 0 && legal.All(option => option is ChooseTask))
            return PickChoice(game, me, legal);
        OppKind opp = OpponentKind(me);
        PlayerTask task = Finish(me, legal);
        if (task != null) return (task, PhaseFinish);
        task = Heal(me, legal);
        if (task != null) return (task, PhaseDefend);
        task = Clear(me, legal);
        if (task != null) return (task, PhaseDefend);
        task = Pump(me, legal);
        if (task != null) return (task, PhaseSeed);
        task = Giants(me, legal);
        if (task != null) return (task, PhaseGiants);
        task = Dig(me, opp, legal);
        if (task != null) return (task, PhaseDig);
        return (Fallback(me, legal), PhaseOrdinary);
    }

    /// <summary>每个决定之后记一次，记到这一局的统计里（各下标是什么见类注释）。</summary>
    public void Watch(Game game, Controller me, PlayerTask task, int[] stats)
    {
        if (!ReferenceEquals(game, _game) || game.Turn != _turn) { _game = game; _turn = game.Turn; _burnThisTurn = 0; }
        if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
        {
            string id = task.Source?.Card.Id;
            if (id == Seed && stats[0] == 0) stats[0] = game.Turn;
            if (id == Tamsin && stats[2] == 0) stats[2] = game.Turn;
            if (IsPump(id)) stats[3]++;
            if (id == Stone) stats[4]++;
            if (id is MoltenGiant or FleshGiant && stats[5] == 0) stats[5] = game.Turn;
            if (id == Horror && stats[6] == 0) stats[6] = game.Turn;
            if (id is Defile or Hellfire or Barrage or Plague) stats[7]++;
        }
        if (stats[1] == 0 && me.HandZone.Any(card => card.Card.Id == Tamsin)) stats[1] = game.Turn;
    }

    // ---- 对手分类与换牌 ----

    /// <summary>对局按对手职业分三路（指导第 2 节的对照胜率分档）：法/战/猎/瞎是铺场一路（多留亵渎/子弹幕/
    /// 灵魂炸弹，靠清场拖巨人回合），德/贼是组合技一路，其余（牧/术/骑/死骑）按慢速一路（熔核巨人值得留）。
    /// 职业字段分不出变体：对面前几回合铺出 3+ 随从也按铺场一路走的口径与奇迹德线一致。</summary>
    internal static OppKind OpponentKind(Controller me)
    {
        switch (me.Opponent.HeroClass)
        {
            case CardClass.MAGE or CardClass.WARRIOR or CardClass.HUNTER or CardClass.DEMONHUNTER: return OppKind.Aggro;
            case CardClass.DRUID or CardClass.ROGUE: return OppKind.Combo;
            default: return me.Opponent.BoardZone.Count >= 3 ? OppKind.Aggro : OppKind.Control;
        }
    }

    internal enum OppKind { Aggro, Control, Combo }

    // 换牌时的静态分路（只在 Keeps 用，进游戏后 OpponentKind 会按场面纠偏）：萨满按铺场一路先留对抗件——
    // 指导的萨满对局 75% 就是铺场形态，换牌时没有场面信号可看，按变体先验走。
    private static OppKind ClassToKind(CardClass heroClass) => heroClass switch
    {
        CardClass.MAGE or CardClass.WARRIOR or CardClass.HUNTER or CardClass.DEMONHUNTER or CardClass.SHAMAN => OppKind.Aggro,
        CardClass.DRUID or CardClass.ROGUE => OppKind.Combo,
        _ => OppKind.Control,
    };

    // 换牌留牌表（指导第 3 节 hsmonk 留牌表）：必留——恶魔之种(99%)、批量生产(97%)、图书管理员(95%)、
    // 源质晶簇(88%)、晶化师(70%)、地狱烈焰(手牌胜率 65% 的对抗件)；看情况里没给条件、但都是任务线配套的
    // 赛车回火与咒怨之墓照留；铺场一路加留亵渎/子弹幕/灵魂炸弹；慢速一路留熔核巨人（对面慢速才留）。
    // 一律换——雷纳索尔(1%)、灵界(0%)、乐队经理(4%)、黑暗契约(6%)、掩息海星(7%)、血肉巨人(8%)、烂苹果(11%)、
    // 灵魂冻结(11%)、治疗石(13%)、活化扫帚(14%)、芬利(17%)、亡者复生(22%)；恐魔没进指导的留牌表，按换处理
    // （起手 9 费，折扣随自伤长大，上手了也打不出）。考卷只认 ID，硬币照留。
    public static bool Keeps(string id, CardClass opponent) => ClassToKind(opponent) switch
    {
        OppKind.Aggro => id is Coin or Seed or MassProd or Librarian or Geode or Crystallizer or Hellfire
            or Backfire or Catacombs or Defile or Barrage or SpiritBomb,
        _ => id is Coin or Seed or MassProd or Librarian or Geode or Crystallizer or Hellfire
            or Backfire or Catacombs or MoltenGiant,
    };

    // 换牌：该留的（和硬币）都留下，其余都换掉。合法清单里每一项是一种留法，找出正好是这一种的。
    private static PlayerTask KeepCards(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        var wanted = new List<int>();
        foreach (int id in me.Choice.Choices)
            if (me.Game.IdEntityDic.TryGetValue(id, out IPlayable card) && Keeps(card.Card.Id, me.Opponent.HeroClass))
                wanted.Add(id);
        wanted.Sort();
        return legal.OfType<ChooseTask>().First(task => task.Choices.OrderBy(id => id).SequenceEqual(wanted));
    }

    // ---- 挂起选择的挑选（咒怨之墓的发现、乐队经理的乐队三选一） ----

    private static (PlayerTask, int) PickChoice(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        var options = new List<(PlayerTask Task, IPlayable Entity)>();
        foreach (ChooseTask task in legal.OfType<ChooseTask>())
            if (task.Choices.Count != 0 && game.IdEntityDic.TryGetValue(task.Choices[0], out IPlayable entity))
                options.Add((task, entity));
        if (options.Count == 0) return (legal[0], PhaseOrdinary);
        // 咒怨之墓的发现（指导决策点 4）：临时牌本回合就要用，按下一回合最想要的挑；发现快没费时别拿巨人
        // （offer 复本不带动态减费光环，付得起与否按卡表基础费查）。
        return (options.OrderByDescending(option => PickWanted(me, option.Entity.Card.Id))
            .ThenBy(option => Cost(option.Entity)).First().Task, PhaseDig);
    }

    /// <summary>发现/探底「现在多想要哪张」（指导决策点 4）：巨人只在剩余法力付得起基础费时拿高分；
    /// 自伤件其次（进度+循环），治疗石最想要（自伤的兜底配套）。</summary>
    internal static int PickWanted(Controller me, string id) => id switch
    {
        Stone => 70,
        MoltenGiant or FleshGiant or Horror => me.RemainingMana >= (Cards.FromId(id)?.Cost ?? 99) ? 80 : 5,
        MassProd => 62, Librarian => 60, Geode => 58, Crystallizer => 56,
        Backfire => 55, RaiseDead => 54, Hellfire => 52, SpiritBomb => 51, Soulfreeze => 50,
        Apple => 45, DarkPact => 30, Broom => 25, Manager or Renathal => 15,
        _ => Cards.FromId(id)?.Cost ?? 0,
    };

    // ---- 任务线（阶段 5：T1 起手 + 自伤泵，指导 §2/§4 T1-T5） ----

    // 任务线在不在进行中（三段都在奥秘区：SW_091 → SW_091t → SW_091t3；第三段完成后的奖励塔姆辛进手）。
    private static bool QuestActive(Controller me) =>
        me.SecretZone.ModernQuests.Any(quest => quest.Card.Id is Seed or SeedT or SeedT3);

    // 塔姆辛的转嫁挂没挂着（SW_091t5 是挂在玩家身上的附魔，引擎 QuestRules.AddPlayerEffect 的口径）。
    private static bool TamsinUp(Controller me) =>
        me.AppliedEnchantments?.Any(enchantment => enchantment.Card.Id == Redirect) == true;

    // 抽滤三件套与自伤泵的全集（Watch 与 Finish 用）。
    private static bool IsPump(string id) => id is SpiritBomb or Crystallizer or RaiseDead or Hellfire or Soulfreeze
        or Geode or MassProd or Librarian or Backfire;

    /// <summary>转嫁后每张自伤卡的输出（塔姆辛把自伤全改成对面脸；灵魂炸弹另带 4 点点杀）。</summary>
    private static int FaceDamage(string id) => id switch
    {
        SpiritBomb => 8, Apple => 6, Crystallizer => 5,
        Hellfire or RaiseDead or Backfire or MassProd => 3,
        Librarian or Geode => 2,
        Soulfreeze => 1,
        _ => 0,
    };

    // ① 没有任务线就打恶魔之种（T1 唯一优先级，指导 §4 T1）；② 有任务线（或塔姆辛已转向）按序泵自伤：
    // 点杀优先（灵魂炸弹）、大件次之（晶化师的甲、亡者复生的尸体回收）、清场跟着（地狱烈焰要对面有场面）、
    // 冻结与站场垫后（灵魂冻结/源质晶簇），抽滤三件套最后且都过停手线。任务线中途的泵受自伤预算闸
    // （指导决策点 1）管：手里没有治疗石/烂苹果/黑暗契约兜底时，本回合自伤总额不许越过
    // 「有效血 − 对面斩杀 − 5」；塔姆辛转嫁之后自伤不再伤自己，闸关掉。
    private PlayerTask Pump(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        bool quest = QuestActive(me);
        bool tamsin = TamsinUp(me);
        if (!quest && !tamsin)
        {
            IPlayable seedCard = InHand(me, Seed);
            if (seedCard != null && seedCard.Cost <= me.RemainingMana)
                return legal.FirstOrDefault(task => IsPlay(task, Seed));
            return null;
        }
        bool healInHand = InHand(me, Stone) != null || InHand(me, Apple) != null || InHand(me, DarkPact) != null;
        int budget = quest && !tamsin && !healInHand ? EffectiveHealth(me) - FoeLethal(me) - PumpSafety : int.MaxValue;
        PlayerTask task = legal.FirstOrDefault(t => IsPlay(t, SpiritBomb) && t.Target is Minion minion
            && minion.Controller != me && _burnThisTurn + 4 <= budget);
        if (task != null) { _burnThisTurn += 4; return task; }
        if (me.BoardZone.SlotCount < Game.MAX_MINIONS_ON_BOARD && _burnThisTurn + 5 <= budget)
        {
            task = legal.FirstOrDefault(t => IsPlay(t, Crystallizer));
            if (task != null) { _burnThisTurn += 5; return task; }
        }
        if (me.HandZone.Count <= 7 && _burnThisTurn + 3 <= budget)
        {
            task = legal.FirstOrDefault(t => IsPlay(t, RaiseDead));
            if (task != null) { _burnThisTurn += 3; return task; }
        }
        if (me.Opponent.BoardZone.Count >= (tamsin ? 1 : 2) && _burnThisTurn + 3 <= budget)
        {
            task = legal.FirstOrDefault(t => IsPlay(t, Hellfire));
            if (task != null) { _burnThisTurn += 3; return task; }
        }
        task = legal.FirstOrDefault(t => IsPlay(t, Soulfreeze) && t.Target is Minion minion
            && minion.Controller != me && _burnThisTurn + 1 <= budget);
        if (task != null) { _burnThisTurn += 1; return task; }
        if (me.BoardZone.SlotCount < Game.MAX_MINIONS_ON_BOARD && _burnThisTurn + 2 <= budget)
        {
            task = legal.FirstOrDefault(t => IsPlay(t, Geode));
            if (task != null) { _burnThisTurn += 2; return task; }
        }
        if (me.DeckZone.Count > FatigueHoldFor(OpponentKind(me)))
        {
            if (me.HandZone.Count <= 7 && _burnThisTurn + 3 <= budget)
            {
                task = legal.FirstOrDefault(t => IsPlay(t, MassProd));
                if (task != null) { _burnThisTurn += 3; return task; }
            }
            if (me.HandZone.Count < HandCap - 1 && _burnThisTurn + 2 <= budget)
            {
                task = legal.FirstOrDefault(t => IsPlay(t, Librarian));
                if (task != null) { _burnThisTurn += 2; return task; }
            }
            if (me.HandZone.Count <= 6 && me.DeckZone.Count > FatigueHoldFor(OpponentKind(me)) + 3
                && _burnThisTurn + 3 <= budget)
            {
                task = legal.FirstOrDefault(t => IsPlay(t, Backfire));
                if (task != null) { _burnThisTurn += 3; return task; }
            }
        }
        return null;
    }

    // ---- 巨人收割（阶段 6：指导 §4 T3-T6、决策点 5/6、错误条） ----

    // 熔核/血肉只要付得起就下（它们的折扣读实体现值：熔核按全对局已受伤害、血肉按本回合生命变动次数——
    // 引擎口径，见 proof 头注②④），塔姆辛之前尽量收割完（转向后自己不掉血，自伤折扣就死了）；
    // 塔姆辛要安全回合（对面场面凑不出大爆发斩杀线）；恐魔落地先休眠一回合，对面有斩杀威胁时不赌。
    private static PlayerTask Giants(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (me.BoardZone.SlotCount >= Game.MAX_MINIONS_ON_BOARD) return null;
        IPlayable molten = InHand(me, MoltenGiant);
        if (molten != null && molten.Cost <= me.RemainingMana)
            return legal.FirstOrDefault(task => IsPlay(task, MoltenGiant));
        IPlayable flesh = InHand(me, FleshGiant);
        if (flesh != null && flesh.Cost <= me.RemainingMana)
            return legal.FirstOrDefault(task => IsPlay(task, FleshGiant));
        IPlayable tamsin = InHand(me, Tamsin);
        if (tamsin != null && tamsin.Cost <= me.RemainingMana && FoeLethal(me) < EffectiveHealth(me) - TamsinSafety)
            return legal.FirstOrDefault(task => IsPlay(task, Tamsin));
        IPlayable horror = InHand(me, Horror);
        if (horror != null && horror.Cost <= me.RemainingMana && FoeLethal(me) < EffectiveHealth(me) - HorrorSafety)
            return legal.FirstOrDefault(task => IsPlay(task, Horror));
        return null;
    }

    // ---- 回血（阶段 4 的活命半边：指导决策点 1、§4 T4-5、错误条） ----

    // 治疗石：攒了一手自伤（或缺血）就回满——本回合没受过伤时打它是空操作（引擎口径），不开；
    // 烂苹果：回 12 才有意义（低血或塔姆辛转嫁后——转嫁后它的延迟自伤变成对面的脸）；
    // 黑暗契约：缺血时杀自己一只随从回 8（优先带亡语的——源质晶簇死了还能再抽一张+2 自伤）。
    private static PlayerTask Heal(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        bool critical = EffectiveHealth(me) <= HealHold && !TamsinUp(me);
        // 兜底先看实际要回的血：伤害计数在同回合内不因回血清零（同回合连打会兜在无伤可回的石头上空转）。
        if (me.Hero.Damage > 0
            && (me.Hero.DamageTakenThisTurn >= StoneBankLine || critical && me.Hero.DamageTakenThisTurn > 0))
        {
            PlayerTask stone = legal.FirstOrDefault(task => IsPlay(task, Stone));
            if (stone != null) return stone;
        }
        if (critical || EffectiveHealth(me) <= AppleHealLine || TamsinUp(me))
        {
            PlayerTask apple = legal.FirstOrDefault(task => IsPlay(task, Apple));
            if (apple != null) return apple;
        }
        if (critical && me.BoardZone.Count > 0)
        {
            Minion feed = me.BoardZone.FirstOrDefault(minion => minion.HasDeathrattle)
                ?? me.BoardZone.OrderBy(minion => minion.AttackDamage).First();
            PlayerTask pact = legal.FirstOrDefault(task => IsPlay(task, DarkPact) && task.Target == feed);
            if (pact != null) return pact;
        }
        return null;
    }

    // ---- 清场（阶段 4 的控场半边：指导 §4 T2-T3、决策点 2/6） ----

    // 亵渎要全场有「可死的 1 血怪链」才值（自己的源质晶簇/扫帚垫链）；地狱烈焰对面 3+ 随从才连自己一起打；
    // 超光子弹幕对面 2+ 随从就开（引擎口径是敌方全体随机均摊+洗时间残片）；火焰灾祸是对面随从更多、
    // 自己场上全是杂毛时的整场祭换；掩息海星垫在最后——对面有大件、自己场上又没有巨人时才沉默
    // （它连自己的亡语一起盖）。
    private static PlayerTask Clear(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        var foes = me.Opponent.BoardZone;
        if (me.BoardZone.Concat(foes).Count(minion => minion.Health == 1) >= DefileChainLine)
        {
            PlayerTask defile = legal.FirstOrDefault(task => IsPlay(task, Defile));
            if (defile != null) return defile;
        }
        if (foes.Count >= HellfireBoardLine)
        {
            PlayerTask hellfire = legal.FirstOrDefault(task => IsPlay(task, Hellfire));
            if (hellfire != null) return hellfire;
        }
        if (foes.Count >= BarrageBoardLine)
        {
            PlayerTask barrage = legal.FirstOrDefault(task => IsPlay(task, Barrage));
            if (barrage != null) return barrage;
        }
        if (me.BoardZone.Count >= 1 && foes.Count > me.BoardZone.Count
            && !me.BoardZone.Any(minion => minion.Card.Id is MoltenGiant or FleshGiant or Horror)
            && me.BoardZone.All(minion => minion.Card.Cost <= PlagueFeedCost))
        {
            PlayerTask plague = legal.FirstOrDefault(task => IsPlay(task, Plague));
            if (plague != null) return plague;
        }
        if (foes.Any(minion => minion.AttackDamage >= StarfishThreat)
            && !me.BoardZone.Any(minion => minion.Card.Id is MoltenGiant or FleshGiant))
        {
            PlayerTask starfish = legal.FirstOrDefault(task => IsPlay(task, Starfish));
            if (starfish != null) return starfish;
        }
        return null;
    }

    // ---- 斩杀倾泻（阶段 7：指导 §4 斩杀计算） ----

    // 塔姆辛在场时手里的自伤全是对面脸：场面攻 + 手里转嫁的输出够斩就先倾泻法术再打脸；
    // 没塔姆辛这道分支不开（自伤还在打自己）。
    private static PlayerTask Finish(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (!TamsinUp(me)) return null;
        Controller foe = me.Opponent;
        int face = foe.Hero.Health + foe.Hero.Armor;
        int board = me.BoardZone.Where(minion => minion.AttackDamage > 0 && !minion.IsExhausted)
            .Sum(minion => minion.AttackDamage);
        if (board + HandBurn(me) < face) return null;
        PlayerTask dump = legal.Where(task => IsPlay(task) && FaceDamage(task.Source?.Card.Id) > 0)
            .OrderByDescending(task => FaceDamage(task.Source?.Card.Id)).FirstOrDefault();
        if (dump != null) return dump;
        return legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target == foe.Hero)
            ?? legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK && task.Target == foe.Hero);
    }

    // 手里自伤卡的转嫁总量：灵魂炸弹要对面有随从才打得出去（其余照面值算）。
    private static int HandBurn(Controller me)
    {
        bool foeBoard = me.Opponent.BoardZone.Count > 0;
        int total = 0;
        foreach (IPlayable card in me.HandZone)
            if (card.Card.Id == SpiritBomb) { if (foeBoard) total += FaceDamage(SpiritBomb); }
            else total += FaceDamage(card.Card.Id);
        return total;
    }

    // ---- 抽滤（阶段 3：指导 §4 T3、决策点 3、疲劳预案） ----

    // 停手线按对手分级走 FatigueHoldFor：铺场/组合技 2（活命路抽得快，牌库见底前就要兑现）；
    // 慢速 4（指导 §4 疲劳预案：牌库 <5 且对面控场流 → 收敛打巨人体面耗死）。手牌到上限不再抽。
    internal static int FatigueHoldFor(OppKind opp) => opp == OppKind.Control ? 4 : FatigueHold;

    // 灵界（指导 §4 T3、错误条）：抽 3 张临时牌当回合就要用掉——手牌装得下、剩蓝还够打一张才开；
    // 咒怨之墓 0 费探牌库（发现在 PickChoice 按 PickWanted 挑）；芬利（指导决策点 3）只在任务线之外、
    // 手牌全是高费废牌时整手换库底（任务线中途换手会把任务相关抽光）。
    private static PlayerTask Dig(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        if (me.HandZone.Count >= HandCap || me.DeckZone.Count <= FatigueHoldFor(opp)) return null;
        if (me.HandZone.Count <= SoulariumHandLine && me.RemainingMana >= SoulariumManaHold)
        {
            PlayerTask soularium = legal.FirstOrDefault(task => IsPlay(task, Soularium));
            if (soularium != null) return soularium;
        }
        if (me.HandZone.Count <= HandCap - 2)
        {
            PlayerTask catacombs = legal.FirstOrDefault(task => IsPlay(task, Catacombs));
            if (catacombs != null) return catacombs;
        }
        if (!QuestActive(me) && !TamsinUp(me) && me.HandZone.Count >= FinleyHandLine
            && me.DeckZone.Count >= FinleyDeckHold
            && me.HandZone.Where(card => card.Card.Id != Finley).All(card => card.Cost >= FinleyCostLine))
        {
            PlayerTask finley = legal.FirstOrDefault(task => IsPlay(task, Finley));
            if (finley != null) return finley;
        }
        return null;
    }

    // ---- 线以外的局面交给贪心，先拿走会弄坏线的动作 ----

    // 归因教训（防归因三死法）：贪心对出牌只按费用打分、完全不认目标——每条禁令都要想清楚「禁了之后这张牌
    // 去哪」，禁完手里必须还剩合法动作（剩不下就收结束回合）。禁掉的：塔姆辛与恐魔的时机闸、烂苹果的血线闸、
    // 黑暗契约/火焰灾祸/掩息海星（全拆自己东西）、灵界（三张临时牌会被烧掉）、子弹幕（随机均摊+洗残片，
    // 交给清场分支）、没攒够自伤的治疗石（空操作）、凑不出 1 血链的亵渎（白扔 2 费）、指自己人的灵魂炸弹/
    // 灵魂冻结。禁完贪心还剩自伤泵全套、付得起的巨人、咒怨之墓、扫帚、英雄技能和结束回合，没有「冻住不用」的死闸。
    private PlayerTask Fallback(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        var allowed = new List<PlayerTask>(legal);
        allowed.RemoveAll(task => IsPlay(task, Tamsin) || IsPlay(task, Horror) || IsPlay(task, DarkPact)
            || IsPlay(task, Apple) || IsPlay(task, Starfish) || IsPlay(task, Plague) || IsPlay(task, Soularium)
            || IsPlay(task, Barrage));
        allowed.RemoveAll(task => IsPlay(task, Stone) && me.Hero.DamageTakenThisTurn < StoneBankLine);
        allowed.RemoveAll(task => IsPlay(task, Defile)
            && me.BoardZone.Concat(me.Opponent.BoardZone).Count(minion => minion.Health == 1) < DefileChainLine);
        allowed.RemoveAll(task => (IsPlay(task, SpiritBomb) || IsPlay(task, Soulfreeze))
            && task.Target is Minion minion && minion.Controller == me);
        if (allowed.Count == 0) allowed.Add(legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.END_TURN) ?? legal[0]);
        return _fallback.Choose(me.Game, me, allowed);
    }

    // ---- 小工具 ----

    private static int Cost(IPlayable entity) => entity?.Card.Cost ?? 0;

    private static int EffectiveHealth(Controller me) => me.Hero.Health + me.Hero.Armor;

    // 对面下一回合能打到脸上的总量（场面攻 + 武器）：预算闸与塔姆辛/恐魔安全闸的估算口径，
    // 法术斩杀不进来（估算，不是精确读对面手牌）。
    private static int FoeLethal(Controller me) =>
        me.Opponent.BoardZone.Sum(minion => minion.AttackDamage) + me.Opponent.Hero.AttackDamage;

    private static IPlayable InHand(Controller me, string id) => me.HandZone.FirstOrDefault(card => card.Card.Id == id);

    private static bool IsPlay(PlayerTask task, string id = null) =>
        task.PlayerTaskType == PlayerTaskType.PLAY_CARD && (id == null || task.Source?.Card.Id == id);
}
