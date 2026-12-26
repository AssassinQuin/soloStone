using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// 奇迹贼（亚基巨怪奇迹贼）的线策略（牌表 48da38ea33ca，策略 kind 名 line-miracle-rogue；注册行在 Policies.cs/Sampling.cs）：
/// 照打法指导（private/train-run/expert-lines/guide-miracle-rogue.md）打——垫牌喂连击计数，亚基巨怪减费落地抽 2、
/// 暗影步回手再抽，奥术巨人随施法数掉价压场，一件不留随当回合抽牌数掉价铺场，对快攻靠掠夺者垫段清场撑到大回合。
/// 它在模拟器里，不在引擎里：点名卡牌 ID 是它的本职，引擎一行不动。
/// 引擎口径按引擎语义写（guide 写的和引擎不一致处，以引擎为准，逐条见 proof 头注释）：
/// 掠夺者的段数是结算时 NumCardsPlayedThisTurn−1（它自己已计入，所有用过的牌都算，不只 0-1 费垫牌）；
/// 巨怪减费读当回合用过的连击牌（BE_721 的 AdaptiveCostEffect，币不算连击）；巨人的减费按自己施放的法术数
/// （KAR_711 读 Controller.NumSpellsPlayedThisGame）；伺机待发的减费是 2（EX1_145o，2019 平衡补丁，卡面注释
/// 的「(3) less」是死注释），挂在整手法术上、第一张法术结算后消失——0 费牌先打会白白吃掉它；殒命暗影是
/// 滞留形态（HandEntryTask 注册 RLK_567e2），施放本体没有任何效果，永不主动打出。
/// <para>线是看局面判断下一步的：网络走岔一步之后的局面，老师照样标得出答案。</para>
/// <para>计划层（行动重心）：逐对手时钟表（<see cref="PlanRowFor"/>）+ 统一评估（<see cref="EvaluatePlan"/>）按局面挑
/// 路线——快攻一路清场撑到中盘巨人压场（OTK 保底），组合技/控制一路竞速抽滤+压血线逼解、到达量不足提前转
/// 大件压场逼解、牌库过停抽线或过断供线而引擎未上线转终结倾泻；常驻威胁下场面差占优放行压制，防御重心不永锁
/// 压制窗口，威胁门按总攻或单怪大件过线；重心只加权既有分支的门与阈值，分支顺序本身不动。</para>
/// <para>阶段（写进样本的 phase，训练按它加权、分阶段报吻合率）：
/// 1 换牌，2 普通出牌（交给贪心），3 抽滤（行骗/挖掘宝藏/垂钓时光/异教地图和它们的探底、发现挑选），
/// 4 快攻防守（掠夺者垫段清场、致聋术沉默、鬼魅收 1 血），5 大件回合（币喂→掠夺者清场→巨怪→掠夺者二连→
/// 回手巨怪→巨人→一件不留→伺机待发开路），6 斩杀倾泻，7 站场（矿锄换装、弯刀），8 场面压制（8+ 场攻全打脸）。</para>
/// <para>每局的统计（<see cref="Watch"/> 写的 8 个数）：0 巨怪首次上场的回合（0=没下），1 巨人首次上场的回合
/// （0=没下），2 一件不留首次上场的回合（0=没下），3 暗影步回手巨怪的次数，4 峰值单回合用牌数，
/// 5 峰值单回合抽牌数，6 掠夺者带目标打出的次数（清场连招发动数），7 本局施放法术总数（巨人燃料）。</para>
/// </summary>
public sealed class MiracleRogueLinePolicy : IJudging
{
    public const int PhaseMulligan = 1, PhaseOrdinary = 2, PhaseDig = 3, PhaseDefend = 4, PhaseCombo = 5,
        PhaseFinish = 6, PhaseSetup = 7, PhasePressure = 8;

    private const string Goliath = "BE_721", Plunderer = "DMF_519", Giant = "KAR_711", Leave = "TOY_519";
    private const string Shadowstep = "EX1_144", Prep = "EX1_145", Demise = "RLK_567";
    private const string Cutlass = "DED_004", Pickaxe = "DEEP_014", Swindle = "DMF_515", Map = "TLC_515";
    private const string Treasure = "TOY_510", Fishing = "TSC_916", Ghostly = "RLK_573", Deafen = "JAM_022";
    private const string Breakdance = "ETC_076", Manager = "VAC_460";
    private const string FakeCoin = "CFM_630", Coin = "GAME_005";

    /// <summary>本卡组带连击关键字的牌（引擎卡表的 Combo 标签；币/暗影步/街舞起跳/挖掘宝藏/异教地图都没有连击）。
    /// 巨怪的减费和「手里有没有垫牌料」都按这一张表认。</summary>
    private static readonly string[] ComboCards = { Swindle, Plunderer, Deafen, Ghostly, Fishing, Manager };
    private const string PrepEnchant = "EX1_145o";

    /// <summary>巨怪的牌表费（减费读连击计数，每张连击牌 −2）。</summary>
    public const int GoliathBaseCost = 8;
    /// <summary>暗影步的回手减费（EX1_144 的 ReduceCost(2)）。</summary>
    public const int ShadowstepDiscount = 2;
    /// <summary>巨人/一件不留的拍下费上限（指导错误 8/§4：5-6 费早拍是白板，等减费到位）。</summary>
    public const int GiantMaxCost = 3, LeaveMaxCost = 3;
    /// <summary>掠夺者清场连招的最少段数（段数=结算时已用牌数−1；段数 &lt; 2 的清场不值 1 费，那是裸拍）。</summary>
    public const int PlundererMinSegments = 2;
    /// <summary>致聋术的沉默门槛（攻 ≥ 这条线的威胁才值一张牌）。</summary>
    public const int DeafenThreat = 4;
    /// <summary>解件的攻击下限（清杂纪律）：攻 ≥ 这条线才值一张解/一段掠夺者——解件点 ≤2 攻杂毛是把资源
    /// 滚进杂毛堆、真威胁站到死（铺场滚死的输局形态：杂毛消耗掉解件之后铺场把血磨穿）。例外两处：
    /// 全场都低过这条线的纯铺场照点（那时清场就是活命，快攻一路的掠夺者不受影响）、带嘲讽的开路件照解
    /// （它挡着组合件到场的打脸线）。</summary>
    public const int RemovalMinAttack = 3;
    /// <summary>抽滤停手线：牌库剩这么多张不再抽（疲劳暴毙）、手牌到上限不再抽（溢出烧牌）、
    /// 手牌到这条线先甩 0 费牌腾位（指导决策点 7：大回合抽 4+ 张，爆牌=白丢资源）。</summary>
    public const int FatigueHold = 2, HandCap = 10, SpaceHold = 8;
    /// <summary>慢速对手的牌库停抽线：低过这条不再抽滤，转终结倾泻（大件放宽落地+全打脸）——防资源冻死
    /// （抽穿牌库后手牌空转、满费打不出，牌库 d0-d5 的死法）。</summary>
    public const int PlanDeckHold = 7;
    /// <summary>断供线（只挂开到达量钟的竞速行）：过这条回合线而巨怪引擎不在手也不在场上——组合路径已断
    /// （引擎到了这时还没接上，再挖牌/再零敲只喂疲劳），降级到最小终结计划：大件照放宽线落地、场面全打脸、
    /// 直伤留到斩杀线一起交、挖牌与指脸零伤停手。</summary>
    public const int SupplyCutTurn = 13;
    /// <summary>压制判据：场面总攻 ≥ 这条 → 随从全打脸（guide §4 T10+「能 8+ 场攻直接打脸不等斩杀线」）。</summary>
    public const int PressureAttack = 8;
    /// <summary>大件的压场放宽线：巨人/一件不留在这条费以内按场面件落地（严门仍是 ≤3）——快攻一路过中盘压场
    /// （OTK 保底）与终结重心的倾泻共用一条线。</summary>
    public const int RelaxMaxCost = 6;
    /// <summary>XL 判据的牌库张数线：对面见过的最大牌库 &gt; 这条 = 资源深度对手（40 张 XL 家族），借慢速行的时钟。</summary>
    public const int XlDeck = 30;
    /// <summary>清场重心的威胁门（快行）：快攻铺场的场面总攻过这条线就开清场重心。</summary>
    public const int ThreatGateFast = 5;
    /// <summary>清场重心的威胁门（慢行）：铺场型组合技变体三只 4 攻的早死段过不了 5 的门，压到这条线。</summary>
    public const int ThreatGateSlow = 4;
    /// <summary>常驻威胁下放行压制的场面差线：我方场面总攻比对面威胁高够这条线才算占优，占优才全打脸逼解。</summary>
    public const int PressureBoardLead = 2;
    /// <summary>威胁门的单怪兜底线：对面站一只 ≥ 这条攻的真威胁也过清场门，不论总数——总攻门把 6-7 攻大件
    /// 漏在杂毛堆里（软场面拿它没办法，它整局白打脸），兜底让大件自己就够开清场门。</summary>
    public const int ThreatSingleMin = 6;

    private readonly IPolicy _fallback;
    public string Name => "line-miracle-rogue";

    public MiracleRogueLinePolicy(IPolicy fallback) => _fallback = fallback;

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) => Judge(game, player, legal).Task;

    /// <summary>最近一次判的结果。录音策略拿它当答案：老师自己打的局面，答案就是它刚才那一步，不重判一遍。</summary>
    public (PlayerTask Task, int Phase) Last { get; private set; }

    public (PlayerTask Task, int Phase) Judge(Game game, Controller me, IReadOnlyList<PlayerTask> legal) => Last = Decide(game, me, legal);

    private (PlayerTask Task, int Phase) Decide(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (me.Choice?.ChoiceType == ChoiceType.MULLIGAN)
            return (KeepCards(me, legal), PhaseMulligan);
        if (legal.Count != 0 && legal.All(option => option is ChooseTask))
            return PickTask(game, me, legal);
        OppKind opp = OpponentKind(me);
        PlanFocus focus = EvaluatePlan(me, opp);
        PlayerTask task = Finish(me, legal);
        if (task != null) return (task, PhaseFinish);
        task = Defend(me, opp, focus, legal);
        if (task != null) return (task, PhaseDefend);
        task = Combo(me, opp, focus, legal);
        if (task != null) return (task, PhaseCombo);
        task = Setup(me, legal);
        if (task != null) return (task, PhaseSetup);
        task = Press(me, focus, legal);
        if (task != null) return (task, PhasePressure);
        task = Dig(me, focus, legal);
        if (task != null) return (task, PhaseDig);
        return (Fallback(me, legal), PhaseOrdinary);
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
            if (id == Goliath && stats[0] == 0) stats[0] = game.Turn;
            if (id == Giant && stats[1] == 0) stats[1] = game.Turn;
            if (id == Leave && stats[2] == 0) stats[2] = game.Turn;
            if (id == Shadowstep && task.Target is Minion bounced && bounced.Card.Id == Goliath) stats[3]++;
            // 掠夺者只在带目标时才有效果（REQ_TARGET_FOR_COMBO），带目标的打出就是清场连招发动。
            if (id == Plunderer && task.Target is Minion) stats[6]++;
            if (task.Source?.Card.Type == CardType.SPELL) stats[7]++;
        }
        // 峰值单回合用牌（结算后读，含刚打出的这张）；抽牌数按牌库的张数差记（Watch 在每个动作之后调用）。
        stats[4] = Math.Max(stats[4], me.NumCardsPlayedThisTurn);
        if (_lastDeck >= 0 && me.DeckZone.Count < _lastDeck) stats[5] = Math.Max(stats[5], _drawsTurn += _lastDeck - me.DeckZone.Count);
        _lastDeck = me.DeckZone.Count;
    }

    private Game _game;
    private int _watchTurn = -1, _lastDeck = -1, _drawsTurn;

    // ---- 对手分类与换牌 ----

    /// <summary>对局按对手职业分两路（指导 §3 的胜率分档）：猎/萨/瞎/骑/死骑是快攻铺场一路（掠夺者清场撑大件），
    /// 牧/术/贼内战/德是组合技控场一路（竞速抽穿抢大回合）；法按指导决策点 4 归组合技一路，战士没进指导的对局表，
    /// 按狂野常见形态（海盗战）归快攻。</summary>
    internal static OppKind OpponentKind(Controller me) => ClassToKind(me.Opponent.HeroClass);

    internal enum OppKind { Aggro, Combo }

    private static OppKind ClassToKind(CardClass heroClass) => heroClass switch
    {
        CardClass.HUNTER or CardClass.SHAMAN or CardClass.DEMONHUNTER or CardClass.PALADIN
            or CardClass.DEATHKNIGHT or CardClass.WARRIOR => OppKind.Aggro,
        _ => OppKind.Combo,
    };

    // ---- 计划层（行动重心：候选胜利路径 × 各自时钟） ----

    /// <summary>行动重心：计划层按对手时钟表+局面挑出的路线，加权 Defend 的门、压制分支、抽滤停手线与大件的
    /// 压场放宽。斩杀不在重心里（Finish 恒最先判）；Race 是组合技一路的抽滤默认，Combo 是大件在手的大回合。</summary>
    internal enum PlanFocus { BoardControl, Race, Pressure, Combo, Finish }

    // 逐对手时钟表（静态数据）：两条路线一行，EvaluatePlan 按局面挑重心——计划=静态时钟表+统一评估函数，
    // 不做单对手散点特判。
    // 快攻一路（猎/萨/瞎/骑/死骑/战）：清场撑到中盘，巨人中盘压场（OTK 保底），压制窗口开得早，不开到达量钟；
    // 组合技/控制一路（牧/术/贼/德/法）：竞速抽滤+压血线逼解，牌库到停抽线转终结倾泻（防资源冻死），开到达量钟。
    // 两个行共用压制放行：威胁过线而场面差占优时压制不被清场重心永锁（防御重心不吞掉压制窗口）。
    private sealed class PlanRow
    {
        public readonly int BigTurnFrom, PressureFrom, DeckHold, ThreatTotal;
        public readonly bool ArrivalClock;

        public PlanRow(int bigTurnFrom, int pressureFrom, int deckHold, int threatTotal, bool arrivalClock)
        {
            BigTurnFrom = bigTurnFrom;
            PressureFrom = pressureFrom;
            DeckHold = deckHold;
            ThreatTotal = threatTotal;
            ArrivalClock = arrivalClock;
        }
    }

    private static readonly PlanRow AggroRow = new PlanRow(5, 6, FatigueHold, ThreatGateFast, false);
    private static readonly PlanRow ComboRow = new PlanRow(7, 8, PlanDeckHold, ThreatGateSlow, true);

    // 行选择：快攻一路走快行，其余走慢行；XL（见过的最大牌库过 XlDeck 线的对手，40 张 XL 家族——火成/高奇术）
    // 借慢行——它们靠牌库深度熬，按快行的停抽线抽到 d2 正好喂它们的熬法。XL 判据按峰值定型（牌库数会随
    // 双方抽牌掉过阈值，中途翻行会让时钟跳变）。
    private PlanRow PlanRowFor(Controller me, OppKind opp) =>
        opp == OppKind.Aggro && OppMaxDeck(me) <= XlDeck ? AggroRow : ComboRow;

    /// <summary>计划层评估（只读局面，不引墙钟/随机——game-log proof 钉了日志字节可复现）。判定序：
    /// 停机条件（停抽线/断供线）→ 大件在手 → 对面威胁（占优放行压制）→ 到达量钟 → 压制窗口 → 默认重心。</summary>
    internal PlanFocus EvaluatePlan(Controller me, OppKind opp)
    {
        PlanRow row = PlanRowFor(me, opp);
        int turn = OwnTurn(me);
        // 停机条件：牌库到停抽线 → 终结倾泻（不再抽、大件放宽落地、全打脸）。
        if (me.DeckZone.Count <= row.DeckHold) return PlanFocus.Finish;
        // 断供降级（只挂竞速行）：过断供线而巨怪引擎不在手也不在场上——组合路径已断，转最小终结计划
        // （不再挖牌磨血喂疲劳；大件照放宽线落地，直伤留给斩杀线一起交）。
        if (SupplyCut(me, row, turn)) return PlanFocus.Finish;
        // 大件在手且付得起 → 大件回合。
        if (turn >= row.BigTurnFrom && BigPieceLive(me)) return PlanFocus.Combo;
        // 对面威胁过线（总攻过线，或单怪大件过兜底线）→ 清场重心（组合技一路的 Defend 门就挂在这里）；
        // 窗口开着且场面差占优时放行压制——常驻威胁的对手（拍场圣骑一直挂着线上的威胁）不让清场重心把
        // 压制窗口永锁。
        if (BoardThreat(me) >= row.ThreatTotal || BigThreatOnBoard(me))
            return PressureWindow(me, row, turn) && BoardAttack(me) - BoardThreat(me) >= PressureBoardLead
                ? PlanFocus.Pressure : PlanFocus.BoardControl;
        // 竞速的到达量钟（只挂在开钟的行上）：窗口开着而现有收入（刀的剩余总伤+手里鬼魅+场面攻）到不了对面
        // 有效血 → 提前转压制（大件压场逼解），不等牌库磨到停抽线——护甲加回血把小额竞速收入磨没（XL 家族的死法）。
        if (row.ArrivalClock && turn >= row.PressureFrom && ArrivalDamage(me) < EffectiveHealth(me)) return PlanFocus.Pressure;
        // 压制窗口：起点之后场面 8+ 攻 → 全打脸逼解。
        if (PressureWindow(me, row, turn)) return PlanFocus.Pressure;
        return opp == OppKind.Aggro ? PlanFocus.BoardControl : PlanFocus.Race;
    }

    // 对面见过的最大牌库张数（XL 判据的稳定读数；换局重置——实例的其余状态在 Watch 里按局重置，这里同理）。
    private int OppMaxDeck(Controller me)
    {
        if (!ReferenceEquals(me.Game, _planGame))
        {
            _planGame = me.Game;
            _oppMaxDeck = 0;
        }
        if (me.Opponent.DeckZone.Count > _oppMaxDeck) _oppMaxDeck = me.Opponent.DeckZone.Count;
        return _oppMaxDeck;
    }

    private Game _planGame;
    private int _oppMaxDeck;

    // 本方回合序号（Turn 数把双方回合连着数，换算回自己打到第几个回合）。
    private static int OwnTurn(Controller me) => (me.Game.Turn + 1) / 2;

    // 对面场面总攻（威胁度判据：Defend 的开门与清场重心共用一条读数）。
    private static int BoardThreat(Controller me) => me.Opponent.BoardZone.Sum(minion => minion.AttackDamage);

    // 单怪兜底：对面站一只攻过兜底线的真威胁就过威胁门，不论总数（总攻门对大件漏网的补口——软场面
    // 拿 6-7 攻大件没办法，它必须自己就能开清场门）。
    internal static bool BigThreatOnBoard(Controller me) =>
        me.Opponent.BoardZone.Any(minion => minion.AttackDamage >= ThreatSingleMin);

    // 我方场面总攻（压制判据；不筛疲劳——按站在场面上的东西计，不因一次攻击把重心翻回去）。
    private static int BoardAttack(Controller me) =>
        me.BoardZone.Where(minion => minion.AttackDamage > 0).Sum(minion => minion.AttackDamage);

    // 压制窗口判据：窗口起点之后场面总攻过压制线（威胁过线的放行与默认序共用一条读数，防漂移）。
    private static bool PressureWindow(Controller me, PlanRow row, int turn) =>
        turn >= row.PressureFrom && BoardAttack(me) >= PressureAttack;

    // 竞速的到达量：刀的剩余总伤（攻 × 剩余耐久）+ 手里鬼魅每张 1 伤 + 场面总攻——按现有资源一次算清，
    // 保守估（不含未来的抽牌、直伤与大件），低估只提前转压场，不漏真竞速。
    private static int ArrivalDamage(Controller me) =>
        (me.Hero.Weapon != null ? me.Hero.AttackDamage * me.Hero.Weapon.Durability : 0)
        + me.HandZone.Count(card => card.Card.Id == Ghostly)
        + BoardAttack(me);

    // 对面有效血：现血+现甲（竞速收入连这一层都穿不透，再抽也是空转）。
    private static int EffectiveHealth(Controller me) => me.Opponent.Hero.Health + me.Opponent.Hero.Armor;

    // 巨怪引擎不在手也不在场上（没抽到/打完死了都算——它不在任何可再启动的位置）。
    private static bool EngineGone(Controller me) => InHand(me, Goliath) == null && OnBoard(me, Goliath) == null;

    // 断供判定（竞速行专属，见 SupplyCutTurn）：行上开着到达量钟、过断供线而巨怪引擎不在手也不在场上——
    // 组合路径已断。EvaluatePlan 传它已算好的行与回合，其余闸口（Combo ①、Fallback）走便捷式，两式同判，不许漂移。
    private bool SupplyCut(Controller me) => SupplyCut(me, PlanRowFor(me, OpponentKind(me)), OwnTurn(me));

    private static bool SupplyCut(Controller me, PlanRow row, int turn) =>
        row.ArrivalClock && turn >= SupplyCutTurn && EngineGone(me);

    // 大件在手且付得起（巨怪按减费落地价、巨人/一件不留按 ≤3 严门价）→ 大件回合重心。
    private static bool BigPieceLive(Controller me)
    {
        IPlayable goliath = InHand(me, Goliath);
        IPlayable giant = InHand(me, Giant);
        IPlayable leave = InHand(me, Leave);
        return goliath != null && goliath.Cost <= me.RemainingMana
            || giant != null && giant.Cost <= GiantMaxCost && giant.Cost <= me.RemainingMana
            || leave != null && leave.Cost <= LeaveMaxCost && leave.Cost <= me.RemainingMana;
    }

    // 大件的压场放宽判据：快攻一路过中盘（场面件压场，OTK 保底）、终结重心的倾泻或压制重心的大件压场逼解
    // （到达量钟提前转的压制与窗口压制共用），都要过了 BigTurnFrom——此前仍按 ≤3 严门
    // （指导错误 8：5-6 费早拍是白板）。
    private bool BigPieceRelaxed(Controller me, OppKind opp, PlanFocus focus) =>
        OwnTurn(me) >= PlanRowFor(me, opp).BigTurnFrom
        && (opp == OppKind.Aggro || focus == PlanFocus.Finish || focus == PlanFocus.Pressure);

    // 换牌留牌表（指导第 3 节 hsmonk 1,391 局留牌表）：通用必留 8 张——矿锄(62%/90%)、垂钓(61%/91%)、行骗(60%/80%)、
    // 巨怪(60%/85%)、弯刀(60%/90%)、鬼魅(59%/80%)、挖掘宝藏(58%/93%)、伺机待发(58%/75)；快攻额外留掠夺者(56%)
    // 和把经理叫来；组合技/控场一路就是通用必留（解场件不留）。一律换——暗影步、异教地图、伪造幸运币、致聋术、
    // 奥术巨人(6%)、一件不留(2%)、街舞起跳(10%)、殒命暗影(起手摸到不主动留，37%)。
    public static bool Keeps(string id, CardClass opponent)
    {
        if (id is Coin) return true;
        return ClassToKind(opponent) == OppKind.Aggro
            ? id is Pickaxe or Fishing or Swindle or Goliath or Cutlass or Ghostly or Treasure or Prep or Plunderer or Manager
            : id is Pickaxe or Fishing or Swindle or Goliath or Cutlass or Ghostly or Treasure or Prep;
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

    // 挂着的选择里每一个选项和它指的是哪张牌（垂钓时光的探底、异教地图的发现与补选）。
    private static List<Option> Options(Game game, IReadOnlyList<PlayerTask> legal)
    {
        var options = new List<Option>();
        foreach (PlayerTask task in legal)
            if (task is ChooseTask pick && pick.Choices.Count != 0 && game.IdEntityDic.TryGetValue(pick.Choices[0], out IPlayable entity))
                options.Add(new Option(task, entity));
        return options;
    }

    // 探底/发现「现在多想要哪张」：大件最想要（巨人/一件不留/巨怪/掠夺者是线的大回合），抽牌引擎其次，
    // 0-1 费垫牌再其次；殒命暗影本体最不想要（永不打出，发现到它等于浪费一个选项）。
    private static int Wanted(Controller me, string id) => id switch
    {
        Goliath => 100,
        Giant => 95,
        Leave => 90,
        Plunderer => 80,
        Swindle => 70,
        Treasure => 65,
        Fishing => 60,
        Map => 55,
        FakeCoin or Coin => 50,
        Prep => 45,
        Shadowstep => 40,
        Pickaxe => 38,
        Ghostly => 37,
        Manager => 36,
        Deafen => 34,
        Breakdance => 32,
        Cutlass => 35,
        Demise => 5,
        _ => Cards.FromId(id)?.Cost ?? 0,
    };

    // ---- 挂起选择的挑选（阶段 3 的续接） ----

    private static (PlayerTask, int) PickTask(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        List<Option> options = Options(game, legal);
        if (options.Count == 0) return (legal[0], PhaseOrdinary);
        return (options.OrderByDescending(option => Wanted(me, option.Id)).ThenBy(option => Cost(option.Entity)).First().Task, PhaseDig);
    }

    // ---- 斩杀倾泻（阶段 6：指导 §4 T10+/§5-5「每回合先算能不能斩」） ----

    // 常驻伤害源：场面未疲劳随从的总攻、英雄一刀（武器耐久算在 AttackDamage 里）、手里的鬼魅攻击（1 费 1 伤）、
    // 把经理叫来（2 费 2 伤）。手里的直伤按费用从低到高吃剩余法力预算，加起来够斩就全交打脸。
    private static PlayerTask Finish(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        Controller foe = me.Opponent;
        int face = EffectiveHealth(me);
        int budget = me.RemainingMana, burst = 0;
        foreach (IPlayable card in me.HandZone.Where(card => card.Card.Id is Ghostly or Manager).OrderBy(card => card.Cost))
        {
            if (card.Cost > budget) break;
            budget -= card.Cost;
            burst += card.Card.Id == Ghostly ? 1 : 2;
        }
        int heroHit = me.Hero.NumAttacksThisTurn == 0 ? me.Hero.AttackDamage : 0;
        int board = me.BoardZone.Where(minion => minion.AttackDamage > 0 && !minion.IsExhausted).Sum(minion => minion.AttackDamage);
        if (burst + heroHit + board < face) return null;
        return legal.FirstOrDefault(task => IsPlay(task, Ghostly) && task.Target == foe.Hero)
            ?? legal.FirstOrDefault(task => IsPlay(task, Manager) && task.Target == foe.Hero)
            ?? legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target == foe.Hero)
            ?? legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK && task.Target == foe.Hero);
    }

    // ---- 防守（阶段 4：活命第一，指导 §3 快攻一路「清场 > 抽牌」；组合技一路按威胁度开门） ----

    // 掠夺者的连击段数=它结算时的 NumCardsPlayedThisTurn−1（引擎口径：PlayCardBlock 付款后它自己已计入），
    // 所以现在打它的段数=当前已用牌数（打下去之后 +1 再 −1）；圣盾要多垫一段；打得死才出手。差一段时先垫
    // 伪造幸运币（币也是一张用过的牌，垫完段数 +1）。致聋术沉默攻最高的威胁（连击那一步沉默先摘圣盾再带
    // 2 伤）。鬼魅攻击收 1 血的无盾怪。
    private static PlayerTask Defend(Controller me, OppKind opp, PlanFocus focus, IReadOnlyList<PlayerTask> legal)
    {
        // 清场门：快攻一路常开；其余对手按威胁度开（重心=BoardControl，即对面场面总攻过了时钟表的线）——
        // 对控制对手的零星小怪不动手，鬼魅留着当抽牌打（指导 §3 组合技一路「不留解场件」）。
        if (opp != OppKind.Aggro && focus != PlanFocus.BoardControl) return null;
        Minion target = Killable(me, me.NumCardsPlayedThisTurn);
        PlayerTask plunder = target == null ? null : legal.FirstOrDefault(task => IsPlay(task, Plunderer) && task.Target == target);
        if (plunder != null) return plunder;
        // 垫币凑段：掠夺者还在手里、差的那一两段币补得上时，先垫币，下一个决定掠夺者收人。
        if (InHand(me, Plunderer) != null && SegmentReachable(me))
            return legal.FirstOrDefault(task => IsPlay(task, FakeCoin) || IsPlay(task, Coin));
        // 致聋术：沉默攻 ≥4 的威胁。
        Minion noisy = me.Opponent.BoardZone.Where(minion => minion.AttackDamage >= DeafenThreat)
            .OrderByDescending(minion => minion.AttackDamage).FirstOrDefault();
        if (noisy != null)
        {
            PlayerTask silence = legal.FirstOrDefault(task => IsPlay(task, Deafen) && task.Target == noisy);
            if (silence != null) return silence;
        }
        // 鬼魅攻击收 1 血（圣盾的留给掠夺者/致聋术）；组合技一路只在连击开着或那小怪有攻时收——
        // 连击开着这一下还抽一张，不白打；没连击也没攻就留去抽滤。
        Minion one = me.Opponent.BoardZone.Where(minion => minion.Health <= 1 && !minion.HasDivineShield
                && (opp == OppKind.Aggro || me.IsComboActive || minion.AttackDamage >= 2))
            .OrderByDescending(minion => minion.AttackDamage).FirstOrDefault();
        return one == null ? null : legal.FirstOrDefault(task => IsPlay(task, Ghostly) && task.Target == one);
    }

    // ---- 大件回合（阶段 5：整条线的取胜引擎，指导 §2-2/§4 T6-9/§5-1 排序） ----

    // 次序（指导 §5-1 的固定序）：① 伺机待发跟进（挂着就先打一张 ≥2 费法术，不许被 0 费牌吃掉减费）；
    // ② 币喂（0 费法术最前）；③ 掠夺者清场连招（伤害/解场在掠夺者位之前，段数吃满垫牌数）；
    // ④ 巨怪（付得起 + 垫牌料已甩完——连击牌先喂，减费才吃满）；⑤ 掠夺者二连（暗影步收回重打，窗口只有
    // 清完场这一刻）；⑥ 暗影步/街舞起跳回手巨怪（回手再抽 2，手牌没满才收——回手块在手牌满时把随从送进
    // 墓地）；⑦ 巨人；⑧ 一件不留；⑨ 伺机待发开路（有正好差 2 费的 ≥2 费法术）。⑦⑧ 挂压场放宽线：
    // 快攻一路过中盘当场面件压场（OTK 保底）、终结重心过停抽线的倾泻不再等 ≤3 严门。
    private PlayerTask Combo(Controller me, OppKind opp, PlanFocus focus, IReadOnlyList<PlayerTask> legal)
    {
        // ① 伺机待发跟进：减费挂在整手法术上，第一张法术结算后就没了——先打 ≥2 费的那张（按费用从高到高吃）；
        // 断供后不再喂挖牌（伺机待发留给 ⑨ 的正好差 2 费开路）；跟手是解件时目标过清杂纪律（致聋术不点杂毛）。
        if (PrepUp(me) && !SupplyCut(me))
        {
            PlayerTask follow = legal.Where(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD
                    && task.Source?.Card.Type == CardType.SPELL && task.Source.Cost >= 2 && task.Source.Cost <= me.RemainingMana
                    && !(task.Source?.Card.Id == Deafen && task.Target is Minion mute && !RemovalWorthwhile(me, mute)))
                .OrderByDescending(task => task.Source.Cost).FirstOrDefault();
            if (follow != null) return follow;
        }
        // ② 币喂（0 费法术最前，指导 §5-1）。
        if (CoinWanted(me))
        {
            PlayerTask coin = legal.FirstOrDefault(task => IsPlay(task, FakeCoin)) ?? legal.FirstOrDefault(task => IsPlay(task, Coin));
            if (coin != null) return coin;
        }
        // ③ 掠夺者清场连招：手里有掠夺者、现在的已用牌数（=它的结算段数）≥2、对面有打得死的怪。
        IPlayable plunderer = InHand(me, Plunderer);
        if (plunderer != null && me.NumCardsPlayedThisTurn >= PlundererMinSegments
            && Killable(me, me.NumCardsPlayedThisTurn) is Minion kill)
            return legal.FirstOrDefault(task => IsPlay(task, Plunderer) && task.Target == kill);
        // ④ 巨怪：付得起，且垫牌料已经甩完（指导 §4：0-1 费牌全甩 → 巨怪——连击牌先喂，减费才吃满；
        // 手里没得垫时 8 费直接拍也比空过强，错误 4 只堵「垫牌料还在手里就裸拍」）。
        IPlayable goliath = InHand(me, Goliath);
        if (goliath != null && goliath.Cost <= me.RemainingMana && !FeedMaterial(me))
            return legal.FirstOrDefault(task => IsPlay(task, Goliath));
        // ⑤ 掠夺者二连：暗影步收回场上的掠夺者重打（指导决策点 2 的第二件事）——暗影步自己也进已用牌数，
        // 重打的段数 = 现在的 +1。它排在回手巨怪之前：掠夺者带着清场连招站在场上的窗口只有这一刻，
        // 巨怪在场不会消失，它的回手等暗影步富余时再做。
        if (OnBoard(me, Plunderer) is Minion spent && InHand(me, Shadowstep) != null && me.HandZone.Count < HandCap
            && me.Opponent.BoardZone.Count != 0 && me.NumCardsPlayedThisTurn + 1 >= PlundererMinSegments
            && Killable(me, me.NumCardsPlayedThisTurn + 1) != null)
            return legal.FirstOrDefault(task => IsPlay(task, Shadowstep) && task.Target == spent);
        // ⑥ 回手巨怪再抽 2：暗影步优先（减 2 费），街舞起跳次之。
        if (OnBoard(me, Goliath) is Minion up && me.HandZone.Count < HandCap)
        {
            if (GoliathBounceWorthwhile(me) && InHand(me, Shadowstep) != null)
                return legal.FirstOrDefault(task => IsPlay(task, Shadowstep) && task.Target == up);
            IPlayable dance = InHand(me, Breakdance);
            int replayByDance = Math.Max(0, GoliathBaseCost - 2 * me.CardsPlayedThisTurn.Count(card => card.Combo));
            if (dance != null && dance.Cost <= me.RemainingMana && replayByDance <= me.RemainingMana - dance.Cost)
                return legal.FirstOrDefault(task => IsPlay(task, Breakdance) && task.Target == up);
        }
        // ⑦ 巨人：严门 ≤3（错误 8）；压场放宽线 ≤6（快攻一路过中盘的场面件 / 终结重心的倾泻）。
        IPlayable giant = InHand(me, Giant);
        if (giant != null && giant.Cost <= me.RemainingMana
            && (giant.Cost <= GiantMaxCost || giant.Cost <= RelaxMaxCost && BigPieceRelaxed(me, opp, focus)))
            return legal.FirstOrDefault(task => IsPlay(task, Giant));
        // ⑧ 一件不留：本回合抽的牌把它压到 ≤3 费才拍（§4：别按 8 费硬拍）；压场放宽线同巨人。
        IPlayable leave = InHand(me, Leave);
        if (leave != null && leave.Cost <= me.RemainingMana
            && (leave.Cost <= LeaveMaxCost || leave.Cost <= RelaxMaxCost && BigPieceRelaxed(me, opp, focus)))
            return legal.FirstOrDefault(task => IsPlay(task, Leave));
        // ⑨ 伺机待发开路：有正好差 2 费的 ≥2 费法术（行骗 2→0、一件不留 8→6，指导 §1/§5-1）。
        if (!PrepUp(me) && InHand(me, Prep) != null
            && me.HandZone.Any(card => card.Card.Type == CardType.SPELL && card.Card.Id != Prep && card.Cost >= 2
                && card.Cost == me.RemainingMana + 2))
            return legal.FirstOrDefault(task => IsPlay(task, Prep));
        return null;
    }

    // ---- 站场（阶段 7：矿锄换装、弯刀） ----

    // 疾速矿锄随时换装（指导 §4：矿锄到手换上，英雄攻击触发抽牌），黑水弯刀只在没武器时装。
    private static PlayerTask Setup(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        PlayerTask pickaxe = legal.FirstOrDefault(task => IsPlay(task, Pickaxe));
        if (pickaxe != null) return pickaxe;
        return me.Hero.Weapon == null ? legal.FirstOrDefault(task => IsPlay(task, Cutlass)) : null;
    }

    // ---- 场面压制（阶段 8：guide §4 T10+「能 8+ 场攻直接打脸不等斩杀线」） ----

    // 重心=Pressure（窗口压制、到达量钟提前转的压制、常驻威胁下占优放行）或 Finish（过停抽线的倾泻）时，
    // 随从与英雄全部指脸逼解；嘲讽在场时合法清单里没有指脸项，分支空过，交给 Fallback 的贪心去换。
    private static PlayerTask Press(Controller me, PlanFocus focus, IReadOnlyList<PlayerTask> legal)
    {
        if (focus != PlanFocus.Pressure && focus != PlanFocus.Finish) return null;
        Controller foe = me.Opponent;
        return legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK && task.Target == foe.Hero)
            ?? legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target == foe.Hero);
    }

    // ---- 抽滤（阶段 3：连击牌链抽牌，指导 §4 T1-5/§5-1 连击排序） ----

    // 行骗（单卡最强过牌）> 挖掘宝藏 > 垂钓时光（探底）> 异教地图（发现找大件）> 鬼魅攻击（只在连击开着时
    // 当抽牌打）。回合第一张先放无连击抽牌（挖掘宝藏/异教地图），每张连击牌都要吃到连击收益（指导 §5-1）。
    // 手牌快满先甩 0 费法术腾位（决策点 7）；牌库到停抽线（终结重心）或手牌满停手；弯刀的 redundancy 交易（决策点 6）。
    private static PlayerTask Dig(Controller me, PlanFocus focus, IReadOnlyList<PlayerTask> legal)
    {
        // 终结重心不再抽（牌库已过时钟表的停抽线——再挖就是把资源池提前消费完）；手牌满停手（溢出烧牌）。
        if (focus == PlanFocus.Finish || me.HandZone.Count >= HandCap) return null;
        if (me.HandZone.Count >= SpaceHold)
        {
            PlayerTask space = legal.FirstOrDefault(task => IsPlay(task, FakeCoin)) ?? legal.FirstOrDefault(task => IsPlay(task, Coin));
            if (space != null) return space;
        }
        bool opened = me.IsComboActive;
        foreach (string id in opened ? new[] { Swindle, Treasure, Fishing, Map } : new[] { Treasure, Map, Swindle, Fishing })
        {
            PlayerTask play = legal.FirstOrDefault(task => IsPlay(task, id));
            if (play != null) return play;
        }
        if (opened)
        {
            Minion one = me.Opponent.BoardZone.FirstOrDefault(minion => minion.Health <= 1 && !minion.HasDivineShield);
            PlayerTask ghostly = one != null
                ? legal.FirstOrDefault(task => IsPlay(task, Ghostly) && task.Target == one)
                : legal.FirstOrDefault(task => IsPlay(task, Ghostly) && task.Target == me.Opponent.Hero);
            if (ghostly != null) return ghostly;
        }
        if (TradeWanted(me))
            return legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.TRADE_CARD && task.Source?.Card.Id == Cutlass);
        return null;
    }

    // 交易判据（指导决策点 6/§1）：弯刀在手里有第二张，或矿锄已经装上——这时弯刀是冗余件，换一张+随机法术减 1 费。
    private static bool TradeWanted(Controller me) =>
        me.HandZone.Count(card => card.Card.Id == Cutlass) > 1 || me.Hero.Weapon?.Card.Id == Pickaxe;

    // ---- 线以外的局面交给贪心，先拿走会弄坏线的动作 ----

    // 归因教训（防归因三死法）：贪心对出牌只按费用打分、完全不认目标——每条禁令都要想清楚「禁了之后这张牌
    // 去哪」，禁完手里必须还剩合法动作（剩不下就收结束回合）。对称分支两处自查：伺机待发挂着时 0 费法术被扣
    // （跟进攻它的减费）、没挂时伺机待发本身被扣（它只由 Combo ⑨ 开路）——两个态各管各的，不会都放开。
    private PlayerTask Fallback(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        var allowed = new List<PlayerTask>(legal);
        // 大件只由 Combo 决定：贪心会把巨怪 8 费裸拍（错误 4）、巨人 5-6 费早拍（错误 8）、一件不留按 8 费硬拍
        // （错误 5）、掠夺者无段裸拍（错误 1）、街舞起跳随手收杂毛（它的两处用法都在 Combo ⑤⑧）。
        allowed.RemoveAll(task => IsPlay(task, Goliath) || IsPlay(task, Giant) || IsPlay(task, Leave)
            || IsPlay(task, Plunderer) || IsPlay(task, Breakdance));
        // 暗影步只许指向回手后付得起的巨怪（Combo ⑤ 的同一判据）；掠夺者二连也是 Combo ⑧ 的活（错误 3）。
        allowed.RemoveAll(task => IsPlay(task, Shadowstep)
            && !(task.Target is Minion up && up.Card.Id == Goliath && GoliathBounceWorthwhile(me)));
        // 伺机待发只由 Combo ①⑨ 决定（错误 7 的根源：给 0/1 费法术是净亏）；殒命暗影永不主动打出——它的
        // 滞留形态自己跟第一个法术变形，打出本体等于把 0 费牌扔进无底洞（错误 2）。
        allowed.RemoveAll(task => IsPlay(task, Prep) || IsPlay(task, Demise));
        // 伺机待发挂着时 0 费法术全扣（第一张法术结算就吃掉减费，币把 −2 白送进空气）。
        if (PrepUp(me))
            allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD
                && task.Source?.Card.Type == CardType.SPELL && task.Source.Cost == 0);
        // 自伤闸：伤害法术/点杀不许指自己的脸和自己的随从（贪心不认目标）；清杂纪律：解件不点攻不过
        // 下限的杂毛——贪心对出牌只按费用打分、完全不认目标，杂毛目标在这里收走（真威胁在场时留牌）。
        allowed.RemoveAll(task => (IsPlay(task, Ghostly) || IsPlay(task, Manager) || IsPlay(task, Deafen))
            && (task.Target == me.Hero || task.Target is Minion own && own.Controller == me
                || task.Target is Minion trash && !RemovalWorthwhile(me, trash)));
        // 断供降级的最小终结计划（见 SupplyCutTurn）：直伤不零敲（鬼魅/经理的指脸留给斩杀线——Finish 够线
        // 会先接手一次交清），挖牌停手（引擎断了再挖只喂疲劳——磨到疲劳的死法）。
        if (SupplyCut(me))
        {
            allowed.RemoveAll(task => (IsPlay(task, Ghostly) || IsPlay(task, Manager)) && task.Target == me.Opponent.Hero);
            allowed.RemoveAll(task => IsPlay(task, Swindle) || IsPlay(task, Treasure)
                || IsPlay(task, Fishing) || IsPlay(task, Map));
        }
        // 币只在值的时候垫（凑费/喂连击段/凑清场段）；白垫是把费用烧进空气。殒命暗影在手时币跟第一个法术
        // 变形也是损失，但没法识别变形后的它，留个眼睛不额外设闸。
        allowed.RemoveAll(task => (IsPlay(task, FakeCoin) || IsPlay(task, Coin)) && !CoinWanted(me));
        // 武器不换：装了新刀=白拆旧耐久（矿锄换弯刀那一次走 Setup 的换装闸）。
        if (me.Hero.Weapon != null)
            allowed.RemoveAll(task => IsPlay(task, Cutlass));
        // 英雄不许拿刀去撞撞不死的怪（换不掉的攻击是白送耐久加自伤）；撞得死的（含圣盾那一档）照撞。
        allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target is Minion foe
            && foe.Health + (foe.HasDivineShield ? 1 : 0) > me.Hero.AttackDamage);
        // 弯刀的交易只在冗余刀/矿锄已装时走（1 费是实价）。
        allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.TRADE_CARD && !TradeWanted(me));
        if (allowed.Count == 0) allowed.Add(legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.END_TURN) ?? legal[0]);
        return _fallback.Choose(me.Game, me, allowed);
    }

    // ---- 判据 ----

    // 币什么时候值（指导 §1「0 费垫牌」的三种用处）：① 正好差这一费能兑现成出牌；② 手里还有连击牌可跟
    // （币是一张用过的牌，喂掠夺者段数、开连击窗口）；③ 差一枚币就够掠夺者清一段场；④ 手牌 ≥ 腾位线先甩
    // （决策点 7：手牌卡死时每回合开局的抽牌把引擎件直接烧进墓地——甩币腾位、顺手给巨人记一笔施法减费，
    // 与 Dig 的腾位分支同一判据，不许漂移）。
    private static bool CoinWanted(Controller me) =>
        me.HandZone.Any(card => card.Cost == me.RemainingMana + 1)
        || FeedMaterial(me) || SegmentReachable(me) || me.HandZone.Count >= SpaceHold;

    // 手里还有付得起的连击牌（巨怪不算——它的减费吃别人，它自己不是连击牌）。
    private static bool FeedMaterial(Controller me) =>
        me.HandZone.Any(card => card.Card.Id != Goliath && ComboCards.Contains(card.Card.Id) && card.Cost <= me.RemainingMana);

    // 差一枚币就够掠夺者清的怪：币 +1 段、掠夺者自己再占一格（结算段数=币后的已用牌数），打下去打 n+1 段。
    private static bool SegmentReachable(Controller me) => InHand(me, Plunderer) != null
        && Killable(me, me.NumCardsPlayedThisTurn + 1) != null;

    // 解件值不值这个目标（清杂纪律，见 RemovalMinAttack）：攻过下限、或带嘲讽的开路件、或全场纯铺场
    // （连它在内都低过下限——那时清场就是活命）。解件/直伤类目标选择（掠夺者、致聋术、鬼魅/经理的贪心
    // 漏口）都过这一条，不许漂移。
    private static bool RemovalWorthwhile(Controller me, Minion minion) =>
        minion.AttackDamage >= RemovalMinAttack || minion.HasTaunt
        || me.Opponent.BoardZone.All(other => other.AttackDamage < RemovalMinAttack);

    // 段数段得死的最高攻怪（掠夺者的目标判据，Defend 与 Combo 共用一套，防对称漂移）；清杂纪律：
    // 攻不过下限的杂毛不配一段——真威胁在场时这段留给它。
    private static Minion Killable(Controller me, int segments) => me.Opponent.BoardZone
        .Where(minion => minion.Health + (minion.HasDivineShield ? 1 : 0) <= segments && RemovalWorthwhile(me, minion))
        .OrderByDescending(minion => minion.AttackDamage).ThenByDescending(minion => minion.Health).FirstOrDefault();

    // 暗影步回手巨怪值不值：回手后（暗影步减 2 费；它自己没有连击关键字，不喂一档）当回合付得起才收——
    // 收了打不出等于白送一回合场面。Combo ⑤ 与 Fallback 的禁令共用这一条（同一判据，不许漂移）。
    private static bool GoliathBounceWorthwhile(Controller me)
    {
        if (me.HandZone.Count >= HandCap) return false;
        int comboNow = me.CardsPlayedThisTurn.Count(card => card.Combo);
        int replay = Math.Max(0, GoliathBaseCost - 2 * comboNow - ShadowstepDiscount);
        return replay <= me.RemainingMana;
    }

    // 伺机待发的减费还挂着没有（EX1_145o 挂在控制者身上，第一张法术结算后消失——引擎口径）。
    private static bool PrepUp(Controller me) =>
        me.AppliedEnchantments?.Any(enchantment => enchantment.Card.Id == PrepEnchant) == true;

    // ---- 小工具 ----

    private static int Cost(IPlayable entity) => entity?.Card.Cost ?? 0;

    private static bool IsPlay(PlayerTask task, string id) => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Card.Id == id;

    private static IPlayable InHand(Controller me, string id) => me.HandZone.FirstOrDefault(card => card.Card.Id == id);

    private static Minion OnBoard(Controller me, string id) => me.BoardZone.FirstOrDefault(minion => minion.Card.Id == id);
}
