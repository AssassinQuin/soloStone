using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// XL 高地血死骑（XL HL Blood DK）的线策略（牌表 648eb9c45aac，策略 kind 名 line-blood-dk；
/// 注册行在 Policies.cs/Sampling.cs）：照打法指导（private/train-run/expert-lines/guide-xl-hl-blood-dk.md）打——
/// 40 卡全不重复的高地基座（雷纳索尔 40 血），英雄巫妖王三血符文（BBB，全表只有血符文），四条胜利路径：
/// A 残骸吸血抗揍（对快攻主路径：拼接骑士/水蛭/吸血鬼之血的回血链+麦芽岩浆清场，撑到对面断牌），
/// B 杖+末日控场（感知宝珠每回合滤顶，末日使者之杖挂着磨血、择时把 6 点耐久打完发「消灭全部随从」的亡语全灭），
/// C 英雄牌接力（凯瑞甘 7 费双虫后+全场 3 点接管残骸账 → 孤胆游侠雷诺 8 费把对面全场移出对局 → 伊瑟拉垫双大怪回合），
/// D 破坏（脏鼠/帕奇维克/布莱恩断 OTK 组件，冻感舞步/锋鳞/前沿哨所拖费，西塔尔偷件）。
/// 它在模拟器里，不在引擎里：点名卡牌 ID 是它的本职，引擎一行不动。
/// 引擎口径按引擎语义写（guide 写的和引擎不一致处，以引擎为准，逐条见 proof 头注释）：
/// 残骸走 CorpseRules（Available/TrySpend），吸血鬼之血的第二段、鲜血邪魔的 AoE、符文熔铸的减费都是引擎自动
/// 「试着花」——残骸不够或没开残骸账时动作照常合法、只掉增益，线只按 CorpseRules.Available 决定要不要指望它；
/// 武器位的唯一性（宝珠和杖都是武器，杖一装顶掉宝珠）：线只装宝珠（前期）和杖（费用回合 5+），发现的别的武器
/// 只有裸奔时才顶上；杖的亡语双方全灭（DestroyTask ALLMINIONS）——对面满场、自己 ≤1 个随从时故意把耐久打完；
/// 感知宝珠的滤顶是回合开始的二选一（保留顶牌照常抽 / 新的命运沉底换抽，掉 1 耐久）；
/// 萨鲁法尔亡语回手后用生命支付费用（CARD_COSTS_HEALTH）——血线 ≤12 停买；
/// 孤胆游侠雷诺的移出对局不触发亡语、不算死亡（不涨残骸）——先雷诺后凯瑞甘，别把自己的虫后也移出去。
/// <para>线是看局面判断下一步的：网络走岔一步之后的局面，老师照样标得出答案。</para>
/// <para>计划层（负责人定的计划层口径：候选胜利路径 × key 牌清单 × 各自时钟）：
/// A 残骸吸血抗揍（key=拼接骑士 2/吸血鬼之血 2/麦芽岩浆 2/感染吐息 2/血虫感染 5/绝望线缕 2/采矿事故 2/
/// 萨鲁法尔 5/雷诺 6），B 杖+末日控场（key=感知宝珠 1/末日使者之杖 3/符文熔铸 1/黑暗符文 1/吞噬 4/构造区 3），
/// C 英雄牌接力（key=凯瑞甘 7/孤胆游侠雷诺 8/伊瑟拉 9/马林 7/馆长 5/扣子 4/法夜欺诈者 3/古神降临 5），
/// D 破坏（key=卑劣脏鼠 2/帕奇维克 7/布莱恩 3/冻感舞步 2/锋鳞 3/前沿哨所 2/西塔尔 6/游荡恶鬼彩带）；
/// 启动=费用回合 1（宝珠当回合挂，滤顶循环开转）、费用回合 2（采矿事故首源/拼接骑士防线）；
/// 费用回合 5+ 宝珠已滤数回合才换装杖轴（杖一装顶掉宝珠）；英雄牌接力费用回合 7 起；
/// 逐对手时钟按职业三路（对手斩杀窗：快攻 6-9、组合技 4-9、控场 9-13）。切换条件（指导 §8）：
/// 血线 &lt;15 一切给 A 保命；血线稳且杖/熔铸/黑暗符文在手 → A→B 换装；杖挂机中对面 ≥4 且自己 ≤1 → 打完耐久全灭转 C；
/// 组合技对手中费组件窗（4-6）→ D 置顶（脏鼠只在对手手牌 ≥4 时拍）；凯瑞甘与孤胆游侠雷诺同在手且对面满场 → 雷诺先。</para>
/// <para>阶段（写进样本的 phase，训练按它加权、分阶段报吻合率）：
/// 1 换牌，2 普通出牌（交给贪心），3 抽滤（血虫感染/扣子/馆长/法夜欺诈者/构造区与孵化池的激活），
/// 4 防守（雷诺/吸血鬼之血/拼接骑士/陷坑蜘蛛/伪装的医生），
/// 5 武器轴（宝珠换装/符文熔铸/黑暗符文/末日使者之杖的择时换装），
/// 6 清场（麦芽岩浆/吞噬/鲜血邪魔/绝望线缕/感染吐息/杖的择时全灭），
/// 7 英雄牌接力（凯瑞甘/孤胆游侠雷诺/伊瑟拉/马林/古神降临），
/// 8 斩杀倾泻，9 打断（布莱恩/脏鼠/帕奇维克/冻感舞步/锋鳞/前沿哨所/西塔尔/乐队经理）。</para>
/// <para>每局的统计（<see cref="Watch"/> 写的 8 个数）：0 杖装上的回合（0=没装），1 凯瑞甘打出的回合（0=没打），
/// 2 雷诺打出的回合（0=没打），3 孤胆游侠雷诺打出的回合（0=没打），4 英雄攻击总次数，
/// 5 峰值单回合抽牌数，6 吸血鬼之血打出的回合（0=没打），7 宝珠滤顶（选新的命运）的次数。</para>
/// </summary>
public sealed class BloodDkLinePolicy : IJudging
{
    public const int PhaseMulligan = 1, PhaseOrdinary = 2, PhaseDig = 3, PhaseDefend = 4,
        PhaseWeapon = 5, PhaseClear = 6, PhaseHero = 7, PhaseFinish = 8, PhaseDisrupt = 9;

    // 武器位的两件本命武器（都是武器，杖一装顶掉宝珠——线只装这两件，发现的别的武器只在裸奔时顶上）：
    // 宝珠 1 费 0/4（回合开始二选一滤顶），杖 1/6（亡语消灭全部随从）。
    private const string Orb = "SCH_259", NewFate = "SCH_259t", Staff = "TLC_EVENT_402";
    private const string Runeforging = "LEG_RLK_715", DarkRune = "YOG_511";

    // 残骸吸血抗揍轴（路径 A 的 key）：拼接骑士 3/4 吸血、吸血鬼之血（+5，残骸够 3 再 +5 抽 1）、
    // 感染吐息/血虫感染（水蛭轴）、采矿事故（尸体源）、绝望线缕（1 血网）、萨鲁法尔（亡语回手改血买）、雷诺（高地回满）。
    private const string Stitched = "BE_285", VampiricBlood = "RLK_051", Breath = "EDR_814";
    private const string Infection = "EDR_817", Mining = "DEEP_017", Despair = "TOY_826";
    private const string Saurfang = "LEG_RLK_082", Reno = "LOE_011";

    // 清场件：麦芽岩浆（全部敌人 1 点，三杯）、吞噬（随机两个敌方随从各 3 点）、鲜血邪魔（残骸转 AoE）、
    // 构造区（地标：献祭己方随从换 4/5 突袭亡灵）、孵化池（地标：跳虫进手）。献祭只吃一次性件（这些 token）。
    private const string Magma = "VAC_323", Devour = "CORE_CATA_007", Bloodfiend = "BE_283";
    private const string Construct = "NX2_036", Hatchery = "SC_000";
    private static readonly string[] Disposable = { "CS2_101t", "HERO_11bpt", "EDR_810t", "SC_010", "NX2_036t" };

    // 英雄牌接力轴（路径 C 的 key）：凯瑞甘 7 费（双虫后+全场 3 点，GrantsCorpses 接管残骸账）、
    // 孤胆游侠雷诺 8 费（对面全场移出对局）、伊瑟拉 9 费（战吼 3 水晶）、马林 7 费（四张宝藏）、
    // 古神降临 5 费（抽 2 随从+复原 5 水晶，之后本回合只能出随从）、馆长/扣子/法夜欺诈者（定向过牌）。
    private const string Kerrigan = "SC_004", RenoLoneRanger = "WW_0700", Ysera = "EDR_000", Marin = "VAC_702";
    private const string OldGods = "BE_EVENT_100", Curator = "KAR_061", Button = "VAC_437", FaeTrickster = "EDR_571";
    private static readonly string[] MarinTreasures = { "VAC_702t", "VAC_702t2", "VAC_702t3", "VAC_702t4" };

    // 破坏件（路径 D 的 key）：布莱恩（战吼双倍，先站再接脏鼠/帕奇维克/马林/西塔尔/洞见之子）、
    // 脏鼠（拉对手手牌随从下场）、帕奇维克（手牌/牌库/战场各随机消灭一个）、冻感舞步（下回合敌方随从 +5 费）、
    // 锋鳞（全部牌不低于 2 费）、前沿哨所（抽牌税+嘲讽墙）、西塔尔（双方手牌各发现一张互换）、
    // 乐队经理（彩带发现：游荡恶鬼/吸血鬼之血/伪装的医生）。游荡恶鬼烧双方 1 费法术——自己的符文熔铸/
    // 黑暗符文也在射程，彩带发现里压到最低。
    private const string Brann = "LOE_077", DirtyRat = "CFM_790", Patchwerk = "LEG_RLK_071", Frostwalk = "JAM_006";
    private const string Razorscale = "TTN_924", Watchpost = "BAR_074", Sitadel = "REV_238", Etc = "ETC_080";
    private const string WanderingWretch = "ICC_701", Doctor = "JAIL_442";

    // 其余件：洞见之子（发现死骑符文牌）、杰弗里斯（许愿近似池）、芬利（手牌换库底）、陷坑蜘蛛（潜行剧毒强制咬）。
    private const string Scion = "BE_298", Zephrys = "ULD_003", Finley = "TSC_908", Spider = "WW_300";
    private const string Coin = "GAME_005";

    /// <summary>保命线：有效血低于它雷诺置顶、一切给活命（计划层切换条件「血线 &lt;15 且雷诺未出」）。</summary>
    public const int RenoLine = 15;
    /// <summary>吸血鬼之血的抬血线：有效血低于它就交（+5 不要钱；第二段花 3 残骸是引擎自动试的）。</summary>
    public const int BloodLine = 25;
    /// <summary>萨鲁法尔的血买停手线：亡语回手后这张牌用生命支付（4 费=4 生命），有效血到这条以下不再买回。</summary>
    public const int SaurfangHealthLine = 12;
    /// <summary>脏鼠的手牌线：对手手牌 ≥ 这条才拍（快攻裸拍资敌；计划层切换条件的判据）。</summary>
    public const int RatHandLine = 4;
    /// <summary>杖轴的换装费用回合：宝珠滤到这一回合之后（含）才让杖顶掉宝珠（宝珠已滤的顶牌质量已在库底）。</summary>
    public const int StaffSwapTurn = 5;
    /// <summary>宝珠滤顶的沉底判据：顶牌费用 ≥ 这条且还在前 JunkTurn 个费用回合内，选「新的命运」沉底。</summary>
    public const int JunkCost = 6, JunkTurn = 8;
    /// <summary>杖的择时全灭门：对面场面 ≥ 这条且自己 ≤ DetonateOwnLine 个随从时，故意把耐久打完发亡语。</summary>
    public const int DetonateBoardLine = 4, DetonateOwnLine = 1;
    /// <summary>英雄牌接力的启动费用回合（凯瑞甘/马林的主窗口）。</summary>
    public const int HeroRelayTurn = 7;
    /// <summary>抽滤停手线（疲劳）与手牌上限。</summary>
    public const int FatigueHold = 2, HandCap = 10;

    private readonly IPolicy _fallback;
    private Game _game;
    private int _turn = -1, _watchTurn = -1, _lastDeck = -1, _drawsTurn;
    public string Name => "line-blood-dk";

    public BloodDkLinePolicy(IPolicy fallback) => _fallback = fallback;

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) => Judge(game, player, legal).Task;

    /// <summary>最近一次判的结果。录音策略拿它当答案：老师自己打的局面，答案就是它刚才那一步，不重判一遍。</summary>
    public (PlayerTask Task, int Phase) Last { get; private set; }

    public (PlayerTask Task, int Phase) Judge(Game game, Controller me, IReadOnlyList<PlayerTask> legal) => Last = Decide(game, me, legal);

    private (PlayerTask Task, int Phase) Decide(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (!ReferenceEquals(game, _game) || game.Turn != _turn) { _game = game; _turn = game.Turn; }
        if (me.Choice?.ChoiceType == ChoiceType.MULLIGAN)
            return (KeepCards(me, legal), PhaseMulligan);
        if (legal.Count != 0 && legal.All(option => option is ChooseTask))
            return PickTask(me, legal);
        OppKind opp = OpponentKind(me);
        PlanFocus focus = EvaluatePlan(me, opp);
        PlayerTask task = Finish(me, legal);
        if (task != null) return (task, PhaseFinish);
        if (focus == PlanFocus.Disrupt)
        {
            task = Disrupt(me, opp, legal);
            if (task != null) return (task, PhaseDisrupt);
        }
        if (focus == PlanFocus.Survival)
        {
            task = Defend(me, opp, legal);
            if (task != null) return (task, PhaseDefend);
        }
        if (focus == PlanFocus.BoardControl)
        {
            task = Clear(me, opp, legal);
            if (task != null) return (task, PhaseClear);
        }
        task = Defend(me, opp, legal);
        if (task != null) return (task, PhaseDefend);
        task = Clear(me, opp, legal);
        if (task != null) return (task, PhaseClear);
        task = WeaponLine(me, opp, legal);
        if (task != null) return (task, PhaseWeapon);
        task = Disrupt(me, opp, legal);
        if (task != null) return (task, PhaseDisrupt);
        task = Dig(me, opp, legal);
        if (task != null) return (task, PhaseDig);
        task = HeroRelay(me, opp, legal);
        if (task != null) return (task, PhaseHero);
        return (Fallback(me, opp, legal), PhaseOrdinary);
    }

    /// <summary>每个决定之后记一次，记到这一局的统计里（各下标是什么见类注释）。</summary>
    public void Watch(Game game, Controller me, PlayerTask task, int[] stats)
    {
        if (!ReferenceEquals(game, _game) || game.Turn != _watchTurn)
        {
            _game = game; _watchTurn = game.Turn; _lastDeck = -1; _drawsTurn = 0;
        }
        if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
        {
            string id = task.Source?.Card.Id;
            if (id == Staff && stats[0] == 0) stats[0] = game.Turn;
            if (id == Kerrigan && stats[1] == 0) stats[1] = game.Turn;
            if (id == Reno && stats[2] == 0) stats[2] = game.Turn;
            if (id == RenoLoneRanger && stats[3] == 0) stats[3] = game.Turn;
            if (id == VampiricBlood && stats[6] == 0) stats[6] = game.Turn;
        }
        if (task.PlayerTaskType == PlayerTaskType.HERO_ATTACK) stats[4]++;
        // 宝珠的滤顶：选了「新的命运」（它的选项实体就是 SCH_259t，只有宝珠的选择里出这张）。
        if (task is ChooseTask pick && pick.Choices.Count > 0
            && game.IdEntityDic.TryGetValue(pick.Choices[0], out IPlayable chosen) && chosen.Card.Id == NewFate)
            stats[7]++;
        // 抽牌数按牌库的张数差记（Watch 在每个动作之后调用，牌库只会因抽牌变少）。
        if (_lastDeck >= 0 && me.DeckZone.Count < _lastDeck) stats[5] = Math.Max(stats[5], _drawsTurn += _lastDeck - me.DeckZone.Count);
        _lastDeck = me.DeckZone.Count;
    }

    // ---- 对手分类与换牌 ----

    /// <summary>对局按对手职业分三路（指导第 3 节的分支）：战/萨/骑/猎/瞎是快攻一路（防线费用回合 2-4 成型，
    /// 麦芽岩浆清场+雷诺回满反打），法/德/术是组合技一路（在对手凑件窗口前打断），牧/贼/死骑是控场一路
    /// （宝珠全程滤顶锁质量、杖轴磨血、英雄牌接力打资源战）。萨满按狂野常见形态归快攻；职业内变体照野猪术
    /// v2 的在案升档口径（BoarlockLinePolicyV2.OpponentKind）：控场一路的对手在前 6 个自己回合里铺出
    /// ≥2 只、合计 ≥4 攻（影牧这类小随从快攻形态），就按快攻打——防线件、清场门、锋鳞全程走快攻路；
    /// 换牌时场上还没铺开，照职业字段走（留牌表仍是控场那张，是本线的已知残差）。</summary>
    internal static OppKind OpponentKind(Controller me)
    {
        OppKind kind = ClassToKind(me.Opponent.HeroClass);
        if (kind == OppKind.Control && OwnTurn(me) <= 6
            && me.Opponent.BoardZone.Count >= 2 && me.Opponent.BoardZone.Sum(minion => minion.AttackDamage) >= 4)
            return OppKind.Aggro;
        return kind;
    }

    internal enum OppKind { Aggro, Combo, Control }

    private static OppKind ClassToKind(CardClass heroClass) => heroClass switch
    {
        CardClass.WARRIOR or CardClass.SHAMAN or CardClass.PALADIN or CardClass.HUNTER or CardClass.DEMONHUNTER => OppKind.Aggro,
        CardClass.MAGE or CardClass.DRUID or CardClass.WARLOCK => OppKind.Combo,
        _ => OppKind.Control,
    };

    // ---- 计划层（行动重心：候选胜利路径 × 各自时钟） ----

    /// <summary>行动重心：Finish（牌库过停手线的终结倾泻）、Survival（血线告急，雷诺置顶）、
    /// Disrupt（组合技对手凑件窗，打断置顶）、BoardControl（对面铺场，清场先于武器轴）、Pressure（默认）。</summary>
    internal enum PlanFocus { Pressure, BoardControl, Survival, Disrupt, Finish }

    // 逐对手时钟表（静态数据，按对手斩杀窗排三行：快攻 6-9 费、组合技 4-9 费、控场 9-13 费）。
    // DeckHold 是抽滤的停手线（40 卡体系，对手越慢越要省牌库），FloodLine 是清场重心的铺场门。
    private sealed class PlanRow
    {
        public readonly int DeckHold, FloodLine;
        public PlanRow(int deckHold, int floodLine) { DeckHold = deckHold; FloodLine = floodLine; }
    }

    private static readonly PlanRow AggroRow = new(8, 3);
    private static readonly PlanRow ComboRow = new(10, 4);
    private static readonly PlanRow ControlRow = new(8, 4);

    private static PlanRow PlanRowFor(OppKind opp) => opp switch
    {
        OppKind.Aggro => AggroRow,
        OppKind.Combo => ComboRow,
        _ => ControlRow,
    };

    /// <summary>计划层评估（只读局面，不引墙钟/随机——对局日志字节可复现）。判定序：停机条件（停抽线）→
    /// 血线告急（雷诺置顶）→ 打断置顶（组合技对手手牌 ≥4）→ 铺场清场门 → 默认压力。</summary>
    internal PlanFocus EvaluatePlan(Controller me, OppKind opp)
    {
        PlanRow row = PlanRowFor(opp);
        if (me.DeckZone.Count <= row.DeckHold) return PlanFocus.Finish;
        // 血线告急且雷诺还在手里：一切给保命（Defend 提到武器轴/清场之前）。
        if (EffectiveHealth(me) <= RenoLine && InHand(me, Reno) != null) return PlanFocus.Survival;
        // 组合技对手凑件窗（费用回合 4-6 是对手发力前）：打断置顶（脏鼠/帕奇维克/冻感舞步优先于自己启动）。
        if (opp == OppKind.Combo && me.Opponent.HandZone.Count >= RatHandLine && DisruptorInHand(me, opp)) return PlanFocus.Disrupt;
        // 对面铺场过线而手里有清场：清场先（杖轴/英雄牌接力都让路）。
        if (me.Opponent.BoardZone.Count >= row.FloodLine && HasClear(me)) return PlanFocus.BoardControl;
        return PlanFocus.Pressure;
    }

    // 自己的第几个回合：game.Turn 两边轮流数（1 是先手第一回合），先手的第 n 回合是 2n-1，后手是 2n。
    private static int OwnTurn(Controller me) => (me.Game.Turn + 1) / 2;

    // 手里有没有清场件（计划层铺场门的判据）。
    private static bool HasClear(Controller me) =>
        InHand(me, Magma) != null || InHand(me, Devour) != null || InHand(me, Despair) != null
        || InHand(me, Breath) != null || InHand(me, Bloodfiend) != null;

    // 手里有没有该出手的打断件（打断置顶重心的判据；空手不让重心空转）。
    private static bool DisruptorInHand(Controller me, OppKind opp) =>
        InHand(me, DirtyRat) != null || InHand(me, Patchwerk) != null || InHand(me, Brann) != null
        || InHand(me, Frostwalk) != null
        || opp == OppKind.Aggro && (InHand(me, Razorscale) != null || InHand(me, Watchpost) != null);

    private static int EffectiveHealth(Controller me) => me.Hero.Health + me.Hero.Armor;

    // 换牌留牌表（指导第 3 节三路各一张表）：快攻留防线与早期交换（拼接骑士/感染吐息/采矿事故/陷坑蜘蛛/
    // 伪装的医生/麦芽岩浆/吸血鬼之血），换掉戈霍恩/凯瑞甘/马林/伊瑟拉/孤胆游侠雷诺/帕奇维克这类 7 费以上大件；
    // 组合技留打断件（脏鼠/帕奇维克/冻感舞步/锋鳞/宝珠，布莱恩有必留）；控场留抽滤与武器轴（宝珠/符文熔铸/
    // 法夜欺诈者/馆长/扣子）。硬币哪路都留。
    public static bool Keeps(string id, CardClass opponent)
    {
        if (id is Coin) return true;
        return ClassToKind(opponent) switch
        {
            OppKind.Aggro => id is Stitched or Breath or Mining or Spider or Doctor or Magma or VampiricBlood,
            OppKind.Combo => id is DirtyRat or Patchwerk or Frostwalk or Razorscale or Orb or Brann,
            _ => id is Orb or Runeforging or FaeTrickster or Curator or Button,
        };
    }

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

    // ---- 探底、发现的挑选 ----

    private readonly struct Option
    {
        public readonly PlayerTask Task;
        public readonly IPlayable Entity;
        public readonly string Id;
        public Option(PlayerTask task, IPlayable entity)
        {
            Task = task;
            Entity = entity;
            Id = entity?.Card.Id;
        }
    }

    // 挂着的选择里每一个选项和它指的是哪张牌（宝珠的二选一、黑暗符文的武器发现、洞见之子的符文牌发现、
    // 马林的宝藏、杰弗里斯的许愿、乐队的彩带、西塔尔的两段换牌）。
    private static List<Option> Options(Game game, IReadOnlyList<PlayerTask> legal)
    {
        var options = new List<Option>();
        foreach (PlayerTask task in legal)
            if (task is ChooseTask pick && pick.Choices.Count != 0 && game.IdEntityDic.TryGetValue(pick.Choices[0], out IPlayable entity))
                options.Add(new Option(task, entity));
        return options;
    }

    // 发现/彩带/许愿「现在多想要哪张」：保命按血线加权，破坏件按对手路加权，杖的换装窗口按费用回合加权。
    private int Wanted(Controller me, string id) => id switch
    {
        Reno => EffectiveHealth(me) <= RenoLine ? 95 : 40,
        VampiricBlood => EffectiveHealth(me) <= BloodLine ? 90 : 55,
        Staff => OwnTurn(me) >= StaffSwapTurn ? 85 : 40,
        Orb => 80,
        DirtyRat => OpponentKind(me) == OppKind.Combo ? 78 : 25,
        Patchwerk => OpponentKind(me) == OppKind.Combo ? 75 : 45,
        Kerrigan => 72,
        RenoLoneRanger => 70,
        Magma => me.Opponent.BoardZone.Count >= 3 ? 75 : 40,
        Runeforging => 60,
        NewFate => 0,
        Ysera => 58,
        Brann => 55,
        Marin => 56,
        OldGods => me.HandZone.Count(card => card.Card.Type == CardType.MINION) >= 2 ? 70 : 40,
        Curator => 55,
        Bloodfiend => CorpseRules.Available(me) >= 2 ? 55 : 35,
        Stitched => 52,
        Mining or Infection => 50,
        Breath or Button or FaeTrickster => 48,
        Devour => 50,
        DarkRune => 50,
        Doctor or Spider => 48,
        Etc => OpponentKind(me) == OppKind.Combo ? 55 : 35,
        Scion or Zephrys => 45,
        Despair => 40,
        Sitadel => me.Opponent.HandZone.Count >= 5 ? 55 : 30,
        Frostwalk => me.Opponent.HandZone.Count >= 4 ? 60 : 25,
        Razorscale => OpponentKind(me) == OppKind.Aggro && OwnTurn(me) <= 4 ? 60 : 25,
        Watchpost => OpponentKind(me) == OppKind.Combo ? 45 : 30,
        WanderingWretch => 10,   // 烧双方 1 费法术（自己的符文熔铸/黑暗符文也在射程），只反 1 费法术 OTK 才拿
        Construct or Hatchery => 40,
        Finley => 20,
        _ => Cards.FromId(id)?.Cost ?? 0,
    };

    /// <summary>挂着的选择的挑选。宝珠的二选一（选项里有「新的命运」）：贵的顶牌沉底（滤顶保曲线，
    /// 费用回合 8 之后就不再滤）；西塔尔的两段：自己的手牌段把最便宜的送出去，对手的手牌段把最贵的偷过来；
    /// 马林的宝藏按表排（奇迹之杖的 1 费三连抽最稳）；其余发现按 Wanted。</summary>
    private (PlayerTask Task, int Phase) PickTask(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        List<Option> options = Options(me.Game, legal);
        if (options.Count == 0) return (legal[0], PhaseOrdinary);
        // 宝珠的二选一：新的命运在前还是后由引擎定，按选项实体认。
        Option fate = options.FirstOrDefault(option => option.Id == NewFate);
        if (fate.Id != null)
        {
            Option keep = options.First(option => option.Id != NewFate);
            bool bury = keep.Entity != null && Cost(keep.Entity) >= JunkCost && OwnTurn(me) <= JunkTurn;
            return (bury ? fate.Task : keep.Task, PhaseWeapon);
        }
        // 西塔尔：两段都在原实体上开（选项实体就是手牌里的本体，不是发现生成的）——选项全在自己的手牌区是
        // 送牌段（送最便宜的），全在对手的手牌区是偷牌段（偷最贵的）。
        if (options.All(option => option.Entity != null && option.Entity.Zone == me.HandZone))
            return (options.OrderBy(option => Cost(option.Entity)).First().Task, PhaseDig);
        if (options.All(option => option.Entity != null && option.Entity.Zone == me.Opponent.HandZone))
            return (options.OrderByDescending(option => Cost(option.Entity)).First().Task, PhaseDig);
        // 马林的宝藏：奇迹之杖（抽三张费用设 1）> 酒杯（抽一张填满复制）> 王冠（双复制大怪）> 狗头人。
        if (options.All(option => MarinTreasures.Contains(option.Id)))
        {
            int TreasureRank(string id) => id switch
            {
                "VAC_702t3" => 3, "VAC_702t2" => 2, "VAC_702t" => 1, _ => 0,
            };
            return (options.OrderByDescending(option => TreasureRank(option.Id)).First().Task, PhaseHero);
        }
        return (options.OrderByDescending(option => Wanted(me, option.Id)).ThenBy(option => Cost(option.Entity)).First().Task,
            options.Any(option => option.Id == Orb || option.Id == Staff || option.Id == DarkRune) ? PhaseWeapon : PhaseDig);
    }

    // ---- 斩杀倾泻（阶段 8） ----

    // 场上没被用掉的攻 + 英雄一刀（武器加成后的 AttackDamage）加起来够斩就全交打脸。
    private static PlayerTask Finish(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        Controller foe = me.Opponent;
        int face = foe.Hero.Health + foe.Hero.Armor;
        int board = me.BoardZone.Where(minion => minion.AttackDamage > 0 && !minion.IsExhausted).Sum(minion => minion.AttackDamage);
        int heroHit = me.Hero.AttackDamage > 0 && !me.Hero.IsExhausted ? me.Hero.AttackDamage : 0;
        if (board + heroHit < face) return null;
        return legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target == foe.Hero)
            ?? legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK && task.Target == foe.Hero);
    }

    // ---- 武器轴（阶段 5：路径 B 的引擎，指导 §2-2/§5 决策点 1） ----

    // 次序：① 宝珠（无武器就装，滤顶循环费用回合 1 开转）；② 符文熔铸（牌库有武器就抽，杖没到手前一直开着）；
    // ③ 黑暗符文（宝珠在手时发现武器进手，装备决定由这一条线统一做）；④ 杖（费用回合 5+ 换装，顶掉宝珠）；
    // ⑤ 别的武器只在裸奔时顶上（没有宝珠/杖可装才轮到它们）。
    private static PlayerTask WeaponLine(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        IPlayable orb = InHand(me, Orb);
        if (orb != null && me.Hero.Weapon == null && orb.Cost <= me.RemainingMana)
            return legal.FirstOrDefault(task => IsPlay(task, Orb));
        IPlayable forging = InHand(me, Runeforging);
        if (forging != null && forging.Cost <= me.RemainingMana && me.HandZone.Count <= HandCap - 1
            && me.DeckZone.Any(card => card.Card.Type == CardType.WEAPON) && InHand(me, Staff) == null)
            return legal.FirstOrDefault(task => IsPlay(task, Runeforging));
        IPlayable darkRune = InHand(me, DarkRune);
        if (darkRune != null && darkRune.Cost <= me.RemainingMana && me.HandZone.Count <= HandCap - 1
            && (me.Hero.Weapon?.Card.Id == Orb || orb != null))
            return legal.FirstOrDefault(task => IsPlay(task, DarkRune));
        IPlayable staff = InHand(me, Staff);
        if (staff != null && OwnTurn(me) >= StaffSwapTurn && staff.Cost <= me.RemainingMana)
            return legal.FirstOrDefault(task => IsPlay(task, Staff));
        // 裸奔补件：宝珠和杖都够不着才装发现的武器，保持英雄能攻击（杖轴磨血与斩杀都吃英雄这一刀）。
        if (me.Hero.Weapon == null && orb == null && staff == null && OwnTurn(me) >= 3)
        {
            IPlayable filler = me.HandZone.FirstOrDefault(card => card.Card.Type == CardType.WEAPON && card.Cost <= me.RemainingMana);
            if (filler != null)
                return legal.FirstOrDefault(task => IsPlay(task, filler.Card.Id));
        }
        return null;
    }

    // ---- 清场（阶段 6：指导 §2-1/§4 的清场件与杖的择时全灭） ----

    // 次序：① 杖的择时全灭（杖挂着、对面 ≥4 且自己 ≤1：故意把耐久打完，亡语双方全灭转英雄牌接力重建）；
    // ② 麦芽岩浆（对面 ≥3 的全脸扫，一杯清 1 血网）；③ 吞噬（对面 ≥2 的随机 3×2+可能补牌）；
    // ④ 鲜血邪魔（残骸 ≥2 的残骸转 AoE）；⑤ 绝望线缕（对面 ≥3 时挂 1 血网，配下一杯清场连爆）；
    // ⑥ 感染吐息（2 点打得死的最高攻+水蛭落位）。
    private static PlayerTask Clear(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        // 杖的择时全灭：每一刀都在给对面英雄磨血，耐久走完亡语自动发——不挑目标（打脸就够）。
        if (me.Hero.Weapon?.Card.Id == Staff && me.Opponent.BoardZone.Count >= DetonateBoardLine
            && me.BoardZone.Count <= DetonateOwnLine)
        {
            PlayerTask strike = legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target == me.Opponent.Hero)
                ?? legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target != null);
            if (strike != null) return strike;
        }
        IPlayable magma = Affordable(me, legal, Magma);
        if (magma != null && me.Opponent.BoardZone.Count >= PlanRowFor(opp).FloodLine)
            return First(me, legal, Magma);
        IPlayable devour = Affordable(me, legal, Devour);
        if (devour != null && me.Opponent.BoardZone.Count >= 2)
            return First(me, legal, Devour);
        IPlayable bloodfiend = Affordable(me, legal, Bloodfiend);
        if (bloodfiend != null && CorpseRules.Available(me) >= 2 && me.Opponent.BoardZone.Count >= 2)
            return First(me, legal, Bloodfiend);
        IPlayable despair = Affordable(me, legal, Despair);
        if (despair != null && me.Opponent.BoardZone.Count >= PlanRowFor(opp).FloodLine && me.BoardZone.Count >= 1)
            return First(me, legal, Despair);
        IPlayable breath = InHand(me, Breath);
        if (breath != null && breath.Cost <= me.RemainingMana)
        {
            // 感染吐息要 2 血目标：打得死的最高攻（水蛭落位是附赠）——目标没有合适的就不出手，别让第一个
            // 合法任务把 2 点泼在脸上。
            Minion bite = me.Opponent.BoardZone.Where(minion => minion.Health <= 2)
                .OrderByDescending(minion => minion.AttackDamage).FirstOrDefault();
            if (bite != null)
            {
                PlayerTask play = legal.FirstOrDefault(task => IsPlay(task, Breath) && task.Target == bite);
                if (play != null) return play;
                return null;
            }
        }
        return null;
    }

    // ---- 抽滤（阶段 3：指导 §4 的定向过牌与两个地标的激活） ----

    // 次序：① 孵化池的激活（耐久没走完就往手里塞跳虫）；② 构造区的拍与激活（献祭一次性件换 4/5 突袭亡灵——
    // 拼接骑士/萨鲁法尔/馆长不献祭，线只认 token 清单）；③ 血虫感染（抽 2+两条水蛭）；④ 扣子（按学派定向抽）；
    // ⑤ 馆长（嘲讽+野兽/巨龙各一——本表没鱼人，抽不满三件套）；⑥ 法夜欺诈者（站场等亡语抽 5+ 费法术）。
    // 抽牌件只在牌库高于停手线时出手（停手线按对手分级走 PlanRowFor(opp).DeckHold）。
    private static PlayerTask Dig(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        PlayerTask hatchery = legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.ACTIVATE_LOCATION
            && task.Source?.Card.Id == Hatchery);
        if (hatchery != null && me.HandZone.Count <= HandCap - 1) return hatchery;
        if (me.HandZone.Count < HandCap)
        {
            IPlayable construct = InHand(me, Construct);
            if (construct != null && construct.Cost <= me.RemainingMana && OwnTurn(me) >= 3)
                return legal.FirstOrDefault(task => IsPlay(task, Construct));
            PlayerTask sacrifice = legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.ACTIVATE_LOCATION
                && task.Source?.Card.Id == Construct && task.Target is Minion own && own.Controller == me
                && Disposable.Contains(own.Card.Id));
            if (sacrifice != null) return sacrifice;
        }
        if (me.HandZone.Count >= HandCap || me.DeckZone.Count <= PlanRowFor(opp).DeckHold) return null;
        IPlayable infection = Affordable(me, legal, Infection);
        if (infection != null && me.HandZone.Count <= HandCap - 2)
            return First(me, legal, Infection);
        IPlayable button = Affordable(me, legal, Button);
        if (button != null && OwnTurn(me) >= 4)
            return First(me, legal, Button);
        IPlayable curator = Affordable(me, legal, Curator);
        if (curator != null && OwnTurn(me) >= 5)
            return First(me, legal, Curator);
        IPlayable trickster = Affordable(me, legal, FaeTrickster);
        if (trickster != null && me.HandZone.Count <= HandCap - 2)
            return First(me, legal, FaeTrickster);
        return null;
    }

    // ---- 英雄牌接力（阶段 7：路径 C 的主胜线，指导 §2-3/§5 决策点 4/10） ----

    // 次序：① 孤胆游侠雷诺（对面 ≥4 或凯瑞甘同在手且对面 ≥3——移出对局不触发亡语不给残骸，先雷诺后凯瑞甘，
    // 别把刚召唤的虫后一起移出去）；② 凯瑞甘（费用回合 7 起默认主件：双虫后站场+全场 3 点，残骸账从此跟着异虫英雄走）；
    // ③ 马林（费用回合 7 起、手牌见紧时缺资源拍它）；④ 伊瑟拉（费用回合 9 起，战吼 3 水晶垫双大怪回合）；
    // ⑤ 古神降临（手里有 ≥2 随从的爆发回合钥匙——先打完法术再拍：分支序在 Dig 之后，复原 5 水晶后只剩随从能出）。
    private static PlayerTask HeroRelay(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        IPlayable loneRanger = Affordable(me, legal, RenoLoneRanger);
        if (loneRanger != null && (me.Opponent.BoardZone.Count >= DetonateBoardLine
            || InHand(me, Kerrigan) != null && me.Opponent.BoardZone.Count >= 3))
            return First(me, legal, RenoLoneRanger);
        IPlayable kerrigan = Affordable(me, legal, Kerrigan);
        if (kerrigan != null && OwnTurn(me) >= HeroRelayTurn
            && !(InHand(me, RenoLoneRanger) != null && me.Opponent.BoardZone.Count >= DetonateBoardLine))
            return First(me, legal, Kerrigan);
        IPlayable marin = Affordable(me, legal, Marin);
        if (marin != null && OwnTurn(me) >= HeroRelayTurn && me.HandZone.Count <= 6)
            return First(me, legal, Marin);
        IPlayable ysera = Affordable(me, legal, Ysera);
        if (ysera != null && OwnTurn(me) >= 9)
            return First(me, legal, Ysera);
        IPlayable oldGods = Affordable(me, legal, OldGods);
        if (oldGods != null && OwnTurn(me) >= HeroRelayTurn
            && me.HandZone.Count(card => card.Card.Type == CardType.MINION) >= 2)
            return First(me, legal, OldGods);
        return null;
    }

    // ---- 防守（阶段 4：路径 A 的保命线，指导 §3 快攻一路/保命预案） ----

    // 次序：① 雷诺（血线 ≤15 的高地回满，快攻路的翻盘点）；② 吸血鬼之血（血线 ≤25 的 +5，第二段是引擎自动试的）；
    // ③ 拼接骑士（对快攻前 4 个费用回合的吸血站场）；④ 陷坑蜘蛛（对快攻前 3 个费用回合的强制咬）；
    // ⑤ 伪装的医生（对快攻前 3 个费用回合的 5/1 白吃身材）。
    private static PlayerTask Defend(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        IPlayable reno = InHand(me, Reno);
        if (reno != null && EffectiveHealth(me) <= RenoLine && reno.Cost <= me.RemainingMana)
            return legal.FirstOrDefault(task => IsPlay(task, Reno));
        IPlayable blood = InHand(me, VampiricBlood);
        if (blood != null && EffectiveHealth(me) <= BloodLine && blood.Cost <= me.RemainingMana)
            return legal.FirstOrDefault(task => IsPlay(task, VampiricBlood));
        if (opp == OppKind.Aggro && OwnTurn(me) <= 4)
        {
            IPlayable stitched = Affordable(me, legal, Stitched);
            if (stitched != null) return First(me, legal, Stitched);
            IPlayable spider = Affordable(me, legal, Spider);
            if (spider != null && OwnTurn(me) <= 3) return First(me, legal, Spider);
            IPlayable doctor = Affordable(me, legal, Doctor);
            if (doctor != null && OwnTurn(me) <= 3) return First(me, legal, Doctor);
        }
        return null;
    }

    // ---- 打断（阶段 9：路径 D，指导 §3 组合技一路，计划层 D 置顶） ----

    // 次序：① 布莱恩（手里还有脏鼠/帕奇维克/马林/西塔尔/馆长/洞见之子时必先站——战吼双倍翻倍接的件）；
    // ② 脏鼠（对手手牌 ≥4 才拍，快攻裸拍资敌）；③ 帕奇维克（组合技对手费用回合 4 起的三区各杀一个）；
    // ④ 冻感舞步（对面攒了 ≥4 张手牌的拖一回合）；⑤ 锋鳞（对快攻前 4 个费用回合的抬全场底费）；
    // ⑥ 前沿哨所（组合技对手前 5 个费用回合的抽牌税+墙）；⑦ 西塔尔（对手手牌 ≥5 的换走组件）；
    // ⑧ 乐队经理（组合技对手费用回合 6 前的彩带发现）。
    private static PlayerTask Disrupt(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        IPlayable brann = Affordable(me, legal, Brann);
        if (brann != null && (InHand(me, DirtyRat) != null || InHand(me, Patchwerk) != null || InHand(me, Marin) != null
            || InHand(me, Sitadel) != null || InHand(me, Curator) != null || InHand(me, Scion) != null))
            return First(me, legal, Brann);
        IPlayable rat = Affordable(me, legal, DirtyRat);
        if (rat != null && me.Opponent.HandZone.Count >= RatHandLine)
            return First(me, legal, DirtyRat);
        IPlayable patchwerk = Affordable(me, legal, Patchwerk);
        if (patchwerk != null && opp == OppKind.Combo && OwnTurn(me) >= 4)
            return First(me, legal, Patchwerk);
        IPlayable frostwalk = Affordable(me, legal, Frostwalk);
        if (frostwalk != null && me.Opponent.HandZone.Count >= RatHandLine)
            return First(me, legal, Frostwalk);
        IPlayable razorscale = Affordable(me, legal, Razorscale);
        if (razorscale != null && opp == OppKind.Aggro && OwnTurn(me) <= 4)
            return First(me, legal, Razorscale);
        IPlayable watchpost = Affordable(me, legal, Watchpost);
        if (watchpost != null && opp == OppKind.Combo && OwnTurn(me) <= 5)
            return First(me, legal, Watchpost);
        IPlayable sitadel = Affordable(me, legal, Sitadel);
        if (sitadel != null && me.Opponent.HandZone.Count >= 5)
            return First(me, legal, Sitadel);
        IPlayable etc = Affordable(me, legal, Etc);
        if (etc != null && opp == OppKind.Combo && OwnTurn(me) <= 6)
            return First(me, legal, Etc);
        return null;
    }

    // ---- 线以外的局面交给贪心，先拿走会弄坏线的动作 ----

    // 归因教训（防归因三死法）：贪心对出牌只按费用打分、完全不认目标——每条禁令都要想清楚「禁了之后这张牌
    // 去哪」，禁完手里必须还剩合法动作（剩不下就收结束回合，僵局由 StallBreaker 顶上）。
    private PlayerTask Fallback(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        var allowed = new List<PlayerTask>(legal);
        // 武器全由线决定（宝珠换装烧耐久、杖一装顶掉宝珠、熔铸/黑暗符文各有时机闸、发现的武器只在裸奔时顶上）；
        // 英雄牌接力与回满件各有时机；打断件按对手与手牌线拍；清场件晚一手就是资敌；抽滤件烧停手线外的牌库。
        allowed.RemoveAll(task => IsPlay(task) && (
            task.Source?.Card.Type == CardType.WEAPON
            || task.Source?.Card.Id is Runeforging or DarkRune or Brann
            or Reno or VampiricBlood or RenoLoneRanger or Kerrigan or Ysera or Marin or Sitadel or OldGods
            or DirtyRat or Patchwerk or Frostwalk or Razorscale or Watchpost or Etc
            or Magma or Devour or Bloodfiend or Despair or Breath or Construct
            or Infection or Button or Curator));
        // 萨鲁法尔的血买：亡语回手后这张牌用生命支付（CardCostHealth），血线到停手线以下不再买回。
        allowed.RemoveAll(task => IsPlay(task, Saurfang)
            && (task.Source?.AuraEffects?.CardCostHealth ?? false) && EffectiveHealth(me) <= SaurfangHealthLine);
        // 构造区的激活不许贪心指：献祭错拼接骑士/萨鲁法尔就是烧循环命，只有线认的 token 清单能吃。
        allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.ACTIVATE_LOCATION
            && task.Source?.Card.Id == Construct);
        // 英雄不许拿刀去撞撞不死的随从（换不掉的攻击是白送耐久加自伤）。
        allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target is Minion foe
            && foe.Health + (foe.HasDivineShield ? 1 : 0) > me.Hero.AttackDamage);
        if (allowed.Count == 0) allowed.Add(legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.END_TURN) ?? legal[0]);
        PlayerTask pick = _fallback.Choose(me.Game, me, allowed);
        // 僵局兜底：贪心想空过而牌库到停手线，盘面再不推进就是疲劳死——有产出动作就近打一个。
        return pick.PlayerTaskType == PlayerTaskType.END_TURN ? StallBreaker(me, allowed) ?? pick : pick;
    }

    // 僵局兜底（参照老师线）：抽滤停手线以下（牌库快见底）才生效，贪心想结束回合时拿它顶上。
    // 次序：能攻先攻（先打脸后换随从）> 开发随从（最便宜，含被禁的组合件——裸打胜过疲劳死）> 施法（最便宜）。
    internal static PlayerTask StallBreaker(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (me.DeckZone.Count > FatigueHold) return null;
        Controller foe = me.Opponent;
        PlayerTask attack = legal.FirstOrDefault(task => task.PlayerTaskType is (PlayerTaskType.MINION_ATTACK
                or PlayerTaskType.HERO_ATTACK) && task.Target == foe.Hero)
            ?? legal.FirstOrDefault(task => task.PlayerTaskType is (PlayerTaskType.MINION_ATTACK
                or PlayerTaskType.HERO_ATTACK) && task.Target != null);
        if (attack != null) return attack;
        PlayerTask develop = legal.Where(task => IsPlay(task) && task.Source?.Card.Type == CardType.MINION)
            .OrderBy(task => Cost(task.Source)).FirstOrDefault();
        if (develop != null) return develop;
        return legal.Where(task => IsPlay(task) && task.Source?.Card.Type == CardType.SPELL && Cost(task.Source) <= me.RemainingMana)
            .OrderBy(task => Cost(task.Source)).FirstOrDefault();
    }

    // ---- 小工具 ----

    private static int Cost(IPlayable entity) => entity?.Card.Cost ?? 0;

    private static bool IsPlay(PlayerTask task, string id = null) =>
        task.PlayerTaskType == PlayerTaskType.PLAY_CARD && (id == null || task.Source?.Card.Id == id);

    private static IPlayable InHand(Controller me, string id) => me.HandZone.FirstOrDefault(card => card.Card.Id == id);

    // 手里这张牌付得起、且合法清单里有它的一次出牌（可以带目标，取第一个）。
    private static IPlayable Affordable(Controller me, IReadOnlyList<PlayerTask> legal, string id)
    {
        IPlayable card = InHand(me, id);
        return card != null && card.Cost <= me.RemainingMana && legal.Any(task => IsPlay(task, id)) ? card : null;
    }

    private static PlayerTask First(Controller me, IReadOnlyList<PlayerTask> legal, string id) =>
        legal.FirstOrDefault(task => IsPlay(task, id));
}
