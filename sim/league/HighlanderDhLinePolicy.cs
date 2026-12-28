using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// XL 高地恶魔猎手（XL Highlander DH）的线策略（牌表 1e05d07767f5，策略 kind 名 line-highlander-dh；
/// 注册行在 Policies.cs/Sampling.cs）：照打法指导（private/train-run/expert-lines/guide-xl-highlander-dh.md）打——
/// 40 卡全不重复的高地基座（雷纳索尔 40 血），主胜线是英雄攻击轴：塞纳留斯之斧砍死任何随从都把下一道阿古斯门
/// 从牌库抽上手，门给对面召唤 1/1 恶魔、恶魔死时我抽一张并洗下一道门，杀满 4 只布洛克斯加（2 费 12/12 冲锋）
/// 回手定音；副胜线是克苏恩凑条（子嗣战吼 + 触须刺鞭随攻击触发，四条点满后帝国之眼按 ×4 结算）；高地质量轴
/// （雷诺回满、博学者+无底海渊锁顶）和打断件（公诉人/脏鼠/法力燃烧/信天翁）按对手切换。
/// 它在模拟器里，不在引擎里：点名卡牌 ID 是它的本职，引擎一行不动。
/// 引擎口径按引擎语义写（guide 写的和引擎不一致处，以引擎为准，逐条见 proof 头注释）：
/// 门进度按坟里门恶魔的 dbf 数（TIME_020t2t..t5t 各死一次，第四只的死由 FabledRules.ReturnVanished 把
/// 布洛克斯加送回手）；斧的抽门触发条件是「英雄攻击杀死随从」（不限恶魔）；克苏恩的四条是全局位掩码
/// （CthunRules.Progress，凑满=四位全 1），子嗣/鞭子每次触发选一条，挑选按「先凑没点过的条」排；
/// 欧珀石的攻击进度记在牌上（TAG_SCRIPT_DATA_NUM_1，≥2 抽 2、≥4 抽 3）；锋鳞把 0 费门抬到 2 费——
/// 分支次序先放门再落锋鳞；滑翔只在手牌 ≤2 时值流放价（手 ≤2 时它天然在边上，流放必触发）。
/// <para>线是看局面判断下一步的：网络走岔一步之后的局面，老师照样标得出答案。</para>
/// <para>计划层（负责人定的计划层口径：候选胜利路径 × key 牌清单 × 时钟）：
/// A 英雄攻击轴（主，key=斧/门/邪火神射手），B 克苏恩斩杀（攻击线卡死且 ≥3 条时 A→B），C 高地质量与保命
/// （雷诺/锁顶/信天翁），D 打断件按对手叠加（公诉人/脏鼠/法力燃烧/锋鳞/哨所）；启动=费用回合 3（挂斧+放首门，
/// 2 费回合先落邪火神射手/团队之灵预热攻击计数）；费用回合 5 结束斧仍未到手且场上无门 → 抽滤锁 A/B 的 key；
/// 组合技对手手牌 ≥6 → 打断置顶；逐对手时钟表按职业三路（对手斩杀窗：快攻 6-9、组合技 4-9、控场 9-13）。</para>
/// <para>阶段（写进样本的 phase，训练按它加权、分阶段报吻合率）：
/// 1 换牌，2 普通出牌（交给贪心），3 抽滤（无底海渊/贪婪需求/博学者/欧珀石和发现挑选），
/// 4 防守（雷诺/裂魔者/潜入/奋战/虫害与虫刺收头/无界空宇/滑翔/沉默咒符/前沿哨所），
/// 5 攻击线（挂斧/放门/回手布洛克斯加/英雄攻击/邪火神射手的 0 费技能开攻），6 克苏恩凑条（子嗣/帝国之眼/
/// 触须刺鞭和技能挑选、凝视指名），7 斩杀倾泻，8 打断（法力燃烧/公诉人/脏鼠/信天翁）。</para>
/// <para>每局的统计（<see cref="Watch"/> 写的 8 个数）：0 首扇门打出的回合（0=没打），1 布洛克斯加回手后
/// 打出的回合（0=没打），2 打过的最高门阶（2-5，0=没打），3 克苏恩四条点满的首个回合（0=没满），
/// 4 英雄攻击总次数，5 峰值单回合抽牌数，6 雷诺打出的回合（0=没打），7 布洛克斯加的奋战队数。</para>
/// </summary>
public sealed class HighlanderDhLinePolicy : IJudging
{
    public const int PhaseMulligan = 1, PhaseOrdinary = 2, PhaseDig = 3, PhaseDefend = 4, PhaseAttack = 5,
        PhaseCthun = 6, PhaseFinish = 7, PhaseDisrupt = 8;

    // 布洛克斯加套件：TIME_020 开局消失（FabledRules.Vanish，neverOpening——换牌永远见不到它），斧 t1 和
    // 首门 t2 随表在库；每只门恶魔死时我抽一张、洗下一道门，第四只（t5t）的死把 TIME_020 回手。
    private const string Broxigar = "TIME_020", Axe = "TIME_020t1", Portal2 = "TIME_020t2",
        Portal3 = "TIME_020t3", Portal4 = "TIME_020t4", Portal5 = "TIME_020t5";
    private static readonly string[] Portals = { Portal2, Portal3, Portal4, Portal5 };
    private static readonly string[] Demons = { "TIME_020t2t", "TIME_020t3t", "TIME_020t4t", "TIME_020t5t" };
    /// <summary>门恶魔的 dbf（TIME_020t2t/t3t/t4t/t5t，引擎 Broxigar.Demon 的登记值）：坟场死亡事实按它数门进度。</summary>
    public static readonly int[] DemonDbfIds = { 120142, 120165, 120167, 120169 };

    // 武器：斧（攻击线主引擎）、鞭（克苏恩凑条+吸血）、矿锄/锥刃（攻击抽牌的廉价挂件）。换武器烧旧耐久，
    // 装备只由线决定（贪心的武器禁令在 Fallback）。
    private const string Whip = "BE_771", Pick = "DEEP_014", Tusk = "BAR_330";

    // 克苏恩件：帝国之眼 10 费 12/12，四条（引擎 Catalog 次序：愤怒 t1、领域 t2、凝视 t3、仆从 t4）点满后 ×4。
    private const string Cthun = "BE_013", Spawn = "BE_014";
    private static readonly string[] CthunAbilities = { "BE_013t1", "BE_013t2", "BE_013t3", "BE_013t4" };

    // 清场防守：潜入（指哪不打哪的定向 3 点 AoE）、奋战（双方全体 1 点+按直接击杀抽）、虫害（两张虫刺）、
    // 无界空宇（全场消灭）、雷诺（高地回满）、裂魔者（英雄牌）、滑翔（手牌重置）、沉默咒符（延迟沉默）、
    // 前沿哨所（抽牌税+嘲讽墙）、邪能响尾蛇（突袭+残扫）。
    private const string Infiltrate = "GDB_902", LastStand = "CATA_526", Infestation = "TLC_902", Worm = "TLC_630t";
    private const string Reno = "LOE_011", Expanse = "GDB_142", KurtrusHero = "AV_204", Glide = "SCH_356";
    private const string Sigil = "BAR_705", WatchPost = "BAR_074", Felrattler = "WC_701";

    // 打断件：法力燃烧（-2 水晶）、公诉人（锁边上两张）、脏鼠（偷进手牌）、信天翁（洗重复拆对手高地）、锋鳞（抬底费）。
    private const string ManaBurn = "BT_753", Prosecutor = "MAW_014", Rat = "JAIL_205";
    private const string Albatross = "DRG_071", Razorscale = "TTN_924";

    // 过牌与高地质量：无底海渊（抽最便宜两张随从）、贪婪需求（抽 3）、博学者（锁顶）、欧珀石（攻击攒抽牌档）。
    private const string Depths = "TSC_608", Greed = "DED_506", Polkelt = "SCH_428", Opal = "TOY_645";
    private const string Studies = "YOP_001", Bartender = "WW_408", Deadeye = "YOP_030", Spirit = "TOY_028";
    private const string Zephrys = "ULD_003", Brann = "LOE_077", Gunslinger = "WW_401", Finley = "TSC_908";
    private const string Fanatic = "TID_704", Coin = "GAME_005";

    /// <summary>保命线：有效血低于它雷诺置顶、一切给活命（计划层切换条件「血线 ≤15 且雷诺未出」）。</summary>
    public const int RenoLine = 15;
    /// <summary>A→B 的切换条件：攻击线卡死（斧/门/布洛克斯加全断）而克苏恩至少点了这么多条（指导 §8）。</summary>
    public const int CthunSwitchBits = 3;
    /// <summary>打断置顶的手牌线：组合技对手手牌 ≥ 这条 → 公诉人/脏鼠优先于自己启动（计划层切换条件）。</summary>
    public const int DisruptHandLine = 6;
    /// <summary>启动费用回合（计划层启动回合表）：斧 3 费定死，2 费回合先落邪火神射手/团队之灵预热攻击计数。</summary>
    public const int StartupTurn = 3;
    /// <summary>费用回合 5 结束斧仍未到手且场上无门 → 抽滤改锁攻击线的 key（指导 §8 路径切换条件）。</summary>
    public const int AttackLineDigFrom = 5;
    /// <summary>博学者的锁顶窗口：自己的第 5 个费用回合起、牌库还剩这么多张以上才锁（再少锁不出质量）。</summary>
    public const int PolkeltTurn = 5, PolkeltDeckLine = 8;
    /// <summary>XL 对手的牌库张数线：对面见过的最大牌库 &gt; 这条 = 40 张 XL 家族，信天翁升为必找窗口（拆它的高地条件）。</summary>
    public const int XlDeck = 30;
    /// <summary>凝视的单发伤害（×4 未解锁；CThunPriest 线同源口径）与缺血回血线。</summary>
    public const int GlareDamage = 5, GlareHealLine = 15;
    /// <summary>抽滤停手线（疲劳）与手牌上限；滑翔的手牌线（≤2 才值流放价，指导决策点 6）。</summary>
    public const int FatigueHold = 2, HandCap = 10, GlideHandLine = 2;

    private readonly IPolicy _fallback;
    private Game _game;
    private int _turn = -1, _watchTurn = -1, _lastDeck = -1, _drawsTurn;
    public string Name => "line-highlander-dh";

    public HighlanderDhLinePolicy(IPolicy fallback) => _fallback = fallback;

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
        if (focus is PlanFocus.BoardControl or PlanFocus.Survival)
        {
            task = Defend(me, opp, legal);
            if (task != null) return (task, PhaseDefend);
        }
        task = AttackLine(me, opp, legal);
        if (task != null) return (task, PhaseAttack);
        task = Defend(me, opp, legal);
        if (task != null) return (task, PhaseDefend);
        task = CthunLine(me, opp, focus, legal);
        if (task != null) return (task, PhaseCthun);
        task = Disrupt(me, opp, legal);
        if (task != null) return (task, PhaseDisrupt);
        task = Dig(me, opp, legal);
        if (task != null) return (task, PhaseDig);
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
            int stage = PortalStage(id);
            if (stage > 0)
            {
                if (stats[0] == 0) stats[0] = game.Turn;
                stats[2] = Math.Max(stats[2], stage);
            }
            if (id == Broxigar && stats[1] == 0) stats[1] = game.Turn;
            if (id == Reno && stats[6] == 0) stats[6] = game.Turn;
            if (id == LastStand) stats[7]++;
        }
        if (task.PlayerTaskType == PlayerTaskType.HERO_ATTACK) stats[4]++;
        // 抽牌数按牌库的张数差记（Watch 在每个动作之后调用，牌库只会因抽牌变少）。
        if (_lastDeck >= 0 && me.DeckZone.Count < _lastDeck) stats[5] = Math.Max(stats[5], _drawsTurn += _lastDeck - me.DeckZone.Count);
        _lastDeck = me.DeckZone.Count;
        if (stats[3] == 0 && CthunFull(me)) stats[3] = game.Turn;
    }

    // ---- 对手分类与换牌 ----

    /// <summary>对局按对手职业分三路（指导第 3 节的分支）：战/萨/骑/猎/瞎是快攻一路（叠税+清场+雷诺回满反打），
    /// 法/德/术是组合技一路（在对手凑件窗口前打断），牧/贼/死骑是控场一路（攻击线全程攒资源、锁顶+终结件）。
    /// 萨满按狂野常见形态（偶数萨）归快攻；影牧/机克牧这类职业内的变体差异职业字段分不出，按类的多数形态走。</summary>
    internal static OppKind OpponentKind(Controller me) => ClassToKind(me.Opponent.HeroClass);

    internal enum OppKind { Aggro, Combo, Control }

    private static OppKind ClassToKind(CardClass heroClass) => heroClass switch
    {
        CardClass.WARRIOR or CardClass.SHAMAN or CardClass.PALADIN or CardClass.HUNTER or CardClass.DEMONHUNTER => OppKind.Aggro,
        CardClass.MAGE or CardClass.DRUID or CardClass.WARLOCK => OppKind.Combo,
        _ => OppKind.Control,
    };

    // ---- 计划层（行动重心：候选胜利路径 × 各自时钟） ----

    /// <summary>行动重心：Finish（牌库过停手线的终结倾泻）、Survival（血线告急，雷诺置顶）、Disrupt（打断置顶）、
    /// BoardControl（对面铺场，清场先于攻击线）、Combo（A→B 切换，克苏恩线优先）、Pressure（默认攻击线）。</summary>
    internal enum PlanFocus { Pressure, BoardControl, Survival, Disrupt, Combo, Finish }

    // 逐对手时钟表（静态数据，按对手斩杀窗排三行）：快攻 6-9 费、组合技 4-9 费、控场 9-13 费。
    // DeckHold 是抽滤的停手线（对手越慢越要省牌库），FloodLine 是清场重心的铺场门。
    private sealed class PlanRow
    {
        public readonly int DeckHold, FloodLine;
        public PlanRow(int deckHold, int floodLine) { DeckHold = deckHold; FloodLine = floodLine; }
    }

    private static readonly PlanRow AggroRow = new(FatigueHold + 1, 3);
    private static readonly PlanRow ComboRow = new(6, 3);
    private static readonly PlanRow ControlRow = new(5, 4);

    private static PlanRow PlanRowFor(OppKind opp) => opp switch
    {
        OppKind.Aggro => AggroRow,
        OppKind.Combo => ComboRow,
        _ => ControlRow,
    };

    /// <summary>计划层评估（只读局面，不引墙钟/随机——对局日志字节可复现）。判定序：停机条件（停抽线）→
    /// 血线告急 → 打断置顶（组合技对手手牌 ≥6）→ A→B 切换 → 铺场清场门 → 默认攻击线。</summary>
    internal PlanFocus EvaluatePlan(Controller me, OppKind opp)
    {
        PlanRow row = PlanRowFor(opp);
        if (me.DeckZone.Count <= row.DeckHold) return PlanFocus.Finish;
        // 血线告急且雷诺还在手里：一切给保命（Defend 提到攻击线之前）。
        if (EffectiveHealth(me) <= RenoLine && InHand(me, Reno) != null) return PlanFocus.Survival;
        // 组合技对手手牌 ≥6：在他凑件窗口前打断置顶（公诉人/脏鼠/滑翔优先于自己启动）。
        if (opp == OppKind.Combo && me.Opponent.HandZone.Count >= DisruptHandLine && DisruptorInHand(me, opp)) return PlanFocus.Disrupt;
        // 攻击线卡死（斧/门/布洛克斯加全断）而克苏恩 ≥3 条：A→B，攻击计数转喂鞭子、帝国之眼当终件。
        if (AttackLineDead(me) && CthunBits(me) >= CthunSwitchBits) return PlanFocus.Combo;
        // 对面铺场过线而手里有清场：清场先（凑条/锁顶都让路）。
        if (me.Opponent.BoardZone.Count >= row.FloodLine && HasClear(me)) return PlanFocus.BoardControl;
        return PlanFocus.Pressure;
    }

    // 自己的第几个回合：game.Turn 两边轮流数（1 是先手第一回合），先手的第 n 回合是 2n-1，后手是 2n。
    private static int OwnTurn(Controller me) => (me.Game.Turn + 1) / 2;

    // 对面见过的最大牌库张数（XL 判据按峰值定型，中途翻行会让信天翁的优先级跳变；换局重置）。
    private int OppMaxDeck(Controller me)
    {
        if (!ReferenceEquals(me.Game, _planGame)) { _planGame = me.Game; _oppMaxDeck = 0; }
        if (me.Opponent.DeckZone.Count > _oppMaxDeck) _oppMaxDeck = me.Opponent.DeckZone.Count;
        return _oppMaxDeck;
    }

    private Game _planGame;
    private int _oppMaxDeck;

    // 门阶：门牌（TIME_020t2..t5）的 2-5，别的牌 0。
    private static int PortalStage(string id) =>
        id != null && id.Length == 10 && id.StartsWith("TIME_020t", StringComparison.Ordinal) && id[9] >= '2' && id[9] <= '5'
            ? id[9] - '0' : 0;

    // 门进度：坟里门恶魔的死数（每阶死一次；第四只的死同时把布洛克斯加回手，引擎 FabledRules.ReturnVanished）。
    internal static int PortalProgress(Controller me) => me.Game.HistoryFacts.Query.Deaths()
        .Count(death => death.ControllerId == me.Opponent.Id && death.DefinitionKnown && DemonDbfIds.Contains(death.DbfId));

    // 场上站着的门恶魔（对手方；英雄攻击它的优先目标）。
    private static Minion DemonOnBoard(Controller me) => me.Opponent.BoardZone.FirstOrDefault(minion => Demons.Contains(minion.Card.Id));

    // 攻击线还活不活：斧（在手/在库/已装备）、门（在手/在库/恶魔还在对面场上）、回手的布洛克斯加，任一存在就活着。
    private static bool AttackLineDead(Controller me) =>
        me.Hero.Weapon?.Card.Id != Axe && InHand(me, Axe) == null && !me.DeckZone.Any(card => card.Card.Id == Axe)
        && !me.HandZone.Concat(me.DeckZone).Any(card => Portals.Contains(card.Card.Id))
        && DemonOnBoard(me) == null && InHand(me, Broxigar) == null;

    // 克苏恩的四条是全局位掩码（CthunRules.Progress，四位各一条）：已点条数与是否点满。
    internal static int CthunBits(Controller me) => BitOperations.PopCount((uint)CthunRules.Progress(me) & 15u);

    internal static bool CthunFull(Controller me) => (CthunRules.Progress(me) & 15) == 15;

    // 手里有没有清场件（计划层铺场门的判据）。
    private static bool HasClear(Controller me) =>
        InHand(me, Infiltrate) != null || InHand(me, Infestation) != null || InHand(me, LastStand) != null
        || InHand(me, Expanse) != null;

    // 手里有没有该出手的打断件（打断置顶重心的判据；空手不让重心空转）。
    private static bool DisruptorInHand(Controller me, OppKind opp) =>
        InHand(me, ManaBurn) != null || InHand(me, Prosecutor) != null || InHand(me, Rat) != null
        || opp == OppKind.Combo && (InHand(me, Albatross) != null || InHand(me, Razorscale) != null);

    private static int EffectiveHealth(Controller me) => me.Hero.Health + me.Hero.Armor;

    // 换牌留牌表（指导第 3 节三路各一张表）：快攻留叠税与早期交换（前沿哨所/锋鳞/邪能响尾蛇/虫害/团队之灵/
    // 疾速矿锄/沉默咒符），换掉帝国之眼/裂魔者/贪婪需求/无底海渊这类高费件；组合技留打断件（脏鼠/公诉人/
    // 法力燃烧/信天翁/锋鳞，慢速可留滑翔）；控场留攻击线与锁顶（塞纳留斯之斧/博学者/无底海渊/子嗣/贪婪需求）。
    // 硬币哪路都留。
    public static bool Keeps(string id, CardClass opponent)
    {
        if (id is Coin) return true;
        return ClassToKind(opponent) switch
        {
            OppKind.Aggro => id is WatchPost or Razorscale or Felrattler or Infestation or Spirit or Pick or Sigil,
            OppKind.Combo => id is Rat or Prosecutor or ManaBurn or Albatross or Razorscale or Glide,
            _ => id is Axe or Polkelt or Depths or Spawn or Greed,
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

    // 挂着的选择里每一个选项和它指的是哪张牌（研习的发现、ETC 的彩带挑选、杰弗里斯的许愿、
    // 克苏恩的四条挑选、凝视的指名）。
    private static List<Option> Options(Game game, IReadOnlyList<PlayerTask> legal)
    {
        var options = new List<Option>();
        foreach (PlayerTask task in legal)
            if (task is ChooseTask pick && pick.Choices.Count != 0 && game.IdEntityDic.TryGetValue(pick.Choices[0], out IPlayable entity))
                options.Add(new Option(task, entity));
        return options;
    }

    // 发现/彩带/许愿「现在多想要哪张」：保命与清场按局面加权，慢速对手的滑翔值流放价，XL 镜像的信天翁升必找。
    private int Wanted(Controller me, string id) => id switch
    {
        Reno => EffectiveHealth(me) <= RenoLine ? 95 : 35,
        Expanse => me.Opponent.BoardZone.Count >= 3 ? 88 : 30,
        Glide => ClassToKind(me.Opponent.HeroClass) == OppKind.Aggro ? 40 : 85,
        Rat => ClassToKind(me.Opponent.HeroClass) == OppKind.Combo ? 84 : 20,
        Infiltrate => me.Opponent.BoardZone.Count >= 3 ? 82 : 25,
        Albatross => OppMaxDeck(me) > XlDeck ? 80 : 35,
        Axe => 75,
        Depths or Greed or Polkelt => 70,
        Spawn => 65,
        Opal => 60,
        KurtrusHero or Zephrys or Brann or Gunslinger => 55,
        Studies or Bartender => 52,
        Deadeye or Spirit => 50,
        Whip => 55,
        Tusk or Pick => 48,
        Razorscale => 46,
        Fanatic => 45,
        ManaBurn => 44,
        Prosecutor => ClassToKind(me.Opponent.HeroClass) == OppKind.Combo ? 70 : 40,
        WatchPost => 42,
        Sigil => 38,
        Broxigar => 58,
        _ => Cards.FromId(id)?.Cost ?? 0,
    };

    // 克苏恩技能的挑选（指导决策点 3：先凑没点过的条——子嗣+鞭子最多凑 3 条是常见误区，位掩码里没置的位
    // 加 50 分压过一切场面分）；场面分：愤怒永不空发 > 凝视（要对面有随从，缺血先回血）> 仆从（要随从位）> 领域（要自己人）。
    private static int AbilityRank(Controller me, string id)
    {
        int progress = CthunRules.Progress(me);
        int index = Array.IndexOf(CthunAbilities, id);
        int situational = id switch
        {
            "BE_013t1" => 30,
            "BE_013t3" => me.Opponent.BoardZone.Count == 0 ? 0
                : me.Hero.Health + me.Hero.Armor <= GlareHealLine ? 40
                : me.Opponent.BoardZone.Any(minion => minion.Health <= GlareDamage) ? 30 : 10,
            "BE_013t4" => me.BoardZone.SlotCount >= Game.MAX_MINIONS_ON_BOARD ? 0 : 20,
            "BE_013t2" => me.BoardZone.Count >= 1 ? 15 : 0,
            _ => 0,
        };
        return ((progress & (1 << index)) == 0 ? 50 : 0) + situational;
    }

    // 凝视的指名：打得死的最高攻优先（打不死才退而求其次）。
    private static int GlareScore(Minion minion) =>
        (minion.Health <= GlareDamage ? 1000 : 0) + minion.AttackDamage * 10 + minion.Health;

    private (PlayerTask Task, int Phase) PickTask(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        List<Option> options = Options(me.Game, legal);
        if (options.Count == 0) return (legal[0], PhaseOrdinary);
        // 克苏恩的四条挑选（子嗣战吼/鞭子攻击引出的发现）。
        if (options.All(option => CthunAbilities.Contains(option.Id)))
            return (options.OrderByDescending(option => AbilityRank(me, option.Id)).First().Task, PhaseCthun);
        // 凝视的指名：选项全是敌方的随从。
        if (options.All(option => option.Entity is Minion minion && minion.Controller != me))
            return (options.OrderByDescending(option => GlareScore((Minion)option.Entity)).First().Task, PhaseCthun);
        return (options.OrderByDescending(option => Wanted(me, option.Id)).ThenBy(option => Cost(option.Entity)).First().Task, PhaseDig);
    }

    // ---- 斩杀倾泻（阶段 7） ----

    // 场上没被用掉的攻 + 英雄一刀（武器/团队之灵加成后的 AttackDamage）加起来够斩就全交打脸。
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

    // ---- 攻击线（阶段 5：主胜线的引擎，指导 §2-1/§4 攻击纪律） ----

    // 次序：① 挂斧（最高优先，3 费尽早出——每慢一回合少一次英雄攻击）；② 放门（先放门再攻击，别空挥；
    // 对面满场时门的召唤是空结算——门只由这里放，贪心禁掉）；③ 回手的布洛克斯加（2 费 12/12 冲锋定音）；
    // ④ 廉价武器（斧不在手时矿锄/锥刃顶上，攻击=过牌）；⑤ 英雄攻击（门恶魔优先——进度+斧触发双收，
    // 其次砍得死的随从喂斧的抽门，最后打脸）；⑥ 邪火神射手的 0 费技能开攻（英雄打不出时白送 +1 攻，
    // 喂欧珀石/裂魔者/悬崖的攻击计数）。
    private static PlayerTask AttackLine(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        IPlayable axe = InHand(me, Axe);
        if (axe != null && me.Hero.Weapon == null && axe.Cost <= me.RemainingMana)
            return legal.FirstOrDefault(task => IsPlay(task, Axe));
        // 门：对面满场放不出恶魔（引擎空结算），这一手就先不放。
        if (!me.Opponent.BoardZone.IsFull)
        {
            IPlayable portal = me.HandZone.FirstOrDefault(card => Portals.Contains(card.Card.Id));
            if (portal != null && portal.Cost <= me.RemainingMana)
                return legal.FirstOrDefault(task => IsPlay(task, portal.Card.Id));
        }
        IPlayable broxigar = InHand(me, Broxigar);
        if (broxigar != null && broxigar.Cost <= me.RemainingMana)
            return legal.FirstOrDefault(task => IsPlay(task, Broxigar));
        if (me.Hero.Weapon == null)
        {
            IPlayable cheap = InHand(me, Pick) ?? InHand(me, Tusk);
            if (cheap != null && axe == null && cheap.Cost <= me.RemainingMana)
                return legal.FirstOrDefault(task => IsPlay(task, cheap.Card.Id));
        }
        PlayerTask attack = HeroAttack(me, legal);
        if (attack != null) return attack;
        // 回手的布洛克斯加定音：冲锋 12/12 在场能打就立刻打脸——它是这条线的斩杀件，不交给贪心
        // （贪心对打脸只给低分，会先去点英雄技能）。
        Minion broxigarBody = OnBoard(me, Broxigar);
        if (broxigarBody != null && !broxigarBody.IsExhausted)
        {
            PlayerTask strike = legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK
                && task.Source == broxigarBody && task.Target == me.Opponent.Hero);
            if (strike != null) return strike;
        }
        // 0 费技能开攻：邪火神射手在场把技能压到 0 费，英雄这一手打不出去时用它白送 +1 攻。
        if (OnBoard(me, Deadeye) != null && legal.Any(task => task.PlayerTaskType == PlayerTaskType.HERO_POWER))
            return legal.First(task => task.PlayerTaskType == PlayerTaskType.HERO_POWER);
        return null;
    }

    // 英雄攻击的目标：门恶魔（进度+斧触发双收）> 砍得死的敌方随从（斧的抽门触发不限恶魔，指导决策点 2）
    // > 脸。砍不死的随从不撞（白送节奏加自伤，护栏在 Fallback 同一条判据）。
    private static PlayerTask HeroAttack(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        Minion demon = DemonOnBoard(me);
        if (demon != null)
        {
            PlayerTask hit = legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target == demon);
            if (hit != null) return hit;
        }
        int damage = me.Hero.AttackDamage;
        Minion killable = me.Opponent.BoardZone.Where(minion => minion.Health + (minion.HasDivineShield ? 1 : 0) <= damage)
            .OrderByDescending(minion => minion.AttackDamage).FirstOrDefault();
        if (killable != null)
        {
            PlayerTask hit = legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target == killable);
            if (hit != null) return hit;
        }
        return legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target == me.Opponent.Hero);
    }

    // ---- 防守（阶段 4：活命第一，指导 §3 快攻一路/§4 清场件） ----

    // 次序：① 雷诺（血线 ≤15 且在手——高地回满是快攻路的翻盘点）；② 裂魔者英雄牌（对面 2+ 随从的场面压制窗）；
    // ③ 虫刺收头（2 点打得死的最高攻）；④ 潜入（对面 ≥3 随从的定向 AoE——指自己人 sparing 它，没自己人
    // 指对面最低攻的，让大怪吃 3 点）；⑤ 奋战（双方 1 血目标成片时 1 点 AoE+按击杀抽，打前数两边 1 血）；
    // ⑥ 虫害（对面 ≥2 随从的小解场+铺场）；⑦ 无界空宇（对面 ≥4 而自己 ≤2 的全场消灭）；⑧ 滑翔（手 ≤2 的
    // 流放价，快攻别用）；⑨ 沉默咒符（快攻对面 ≥2 随从的 buff 目标，0 费武装）；⑩ 前沿哨所（快攻前期的税+墙）。
    private static PlayerTask Defend(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        IPlayable reno = InHand(me, Reno);
        if (reno != null && EffectiveHealth(me) <= RenoLine && reno.Cost <= me.RemainingMana)
            return legal.FirstOrDefault(task => IsPlay(task, Reno));
        IPlayable kurtrus = InHand(me, KurtrusHero);
        if (kurtrus != null && me.Opponent.BoardZone.Count >= 2 && kurtrus.Cost <= me.RemainingMana)
            return legal.FirstOrDefault(task => IsPlay(task, KurtrusHero));
        // 虫刺收头：2 点打得死的最高攻（虫刺是虫害拆出来的 1 费法术，带召唤 2/1 突袭蛆）。
        Minion wormKill = me.Opponent.BoardZone.Where(minion => minion.Health <= 2)
            .OrderByDescending(minion => minion.AttackDamage).FirstOrDefault();
        if (wormKill != null)
        {
            PlayerTask worm = legal.FirstOrDefault(task => IsPlay(task, Worm) && task.Target == wormKill);
            if (worm != null) return worm;
        }
        IPlayable infiltrate = InHand(me, Infiltrate);
        if (infiltrate != null && infiltrate.Cost <= me.RemainingMana && me.Opponent.BoardZone.Count >= 3)
        {
            // 指哪不打哪：指自己最肉的自己人；没自己人就指对面攻最低的（大怪吃 3 点）。
            ICharacter spare = me.BoardZone.OrderByDescending(minion => minion.Health).FirstOrDefault()
                as ICharacter ?? me.Opponent.BoardZone.OrderBy(minion => minion.AttackDamage).FirstOrDefault();
            PlayerTask play = legal.FirstOrDefault(task => IsPlay(task, Infiltrate) && task.Target == spare);
            if (play != null) return play;
        }
        IPlayable lastStand = InHand(me, LastStand);
        if (lastStand != null && lastStand.Cost <= me.RemainingMana)
        {
            int foeOnes = me.Opponent.BoardZone.Count(minion => minion.Health == 1);
            int ownOnes = me.BoardZone.Count(minion => minion.Health == 1);
            // 双方全体 1 点：对面有 1 血目标且不吃亏（对面的可杀数 ≥ 自己的损失数）才打。
            if (foeOnes >= 1 && foeOnes >= ownOnes)
                return legal.FirstOrDefault(task => IsPlay(task, LastStand));
        }
        IPlayable infestation = InHand(me, Infestation);
        if (infestation != null && infestation.Cost <= me.RemainingMana && me.Opponent.BoardZone.Count >= 2)
            return legal.FirstOrDefault(task => IsPlay(task, Infestation));
        IPlayable expanse = InHand(me, Expanse);
        if (expanse != null && expanse.Cost <= me.RemainingMana
            && me.Opponent.BoardZone.Count >= 4 && me.BoardZone.Count <= 2)
            return legal.FirstOrDefault(task => IsPlay(task, Expanse));
        IPlayable glide = InHand(me, Glide);
        if (glide != null && glide.Cost <= me.RemainingMana && me.HandZone.Count <= GlideHandLine && opp != OppKind.Aggro)
            return legal.FirstOrDefault(task => IsPlay(task, Glide));
        IPlayable sigil = InHand(me, Sigil);
        if (sigil != null && opp == OppKind.Aggro && me.Opponent.BoardZone.Count >= 2 && sigil.Cost <= me.RemainingMana)
            return legal.FirstOrDefault(task => IsPlay(task, Sigil));
        IPlayable watchPost = InHand(me, WatchPost);
        if (watchPost != null && opp == OppKind.Aggro && OwnTurn(me) <= 4 && watchPost.Cost <= me.RemainingMana)
            return legal.FirstOrDefault(task => IsPlay(task, WatchPost));
        return null;
    }

    // ---- 克苏恩凑条（阶段 6：副胜线，指导 §2-2/§5 决策点 3） ----

    // 次序：① 子嗣（牌库里有帝国之眼才触发，4 费凑一条）；② 帝国之眼（四条点满才拍——没满就是 10 费白板）；
    // ③ 触须刺鞭（A→B 切换后才换装：每刀凑一条+磨克苏恩费，1 攻的鞭子平时不值得顶掉攻击线的斧）。
    private static PlayerTask CthunLine(Controller me, OppKind opp, PlanFocus focus, IReadOnlyList<PlayerTask> legal)
    {
        IPlayable spawn = InHand(me, Spawn);
        if (spawn != null && !CthunFull(me) && spawn.Cost <= me.RemainingMana && me.DeckZone.Any(card => card.Card.Id == Cthun))
            return legal.FirstOrDefault(task => IsPlay(task, Spawn));
        IPlayable cthun = InHand(me, Cthun);
        if (cthun != null && CthunFull(me) && cthun.Cost <= me.RemainingMana)
            return legal.FirstOrDefault(task => IsPlay(task, Cthun));
        IPlayable whip = InHand(me, Whip);
        if (whip != null && whip.Cost <= me.RemainingMana && me.Hero.Weapon == null
            && (focus == PlanFocus.Combo || InHand(me, Cthun) != null && me.DeckZone.Any(card => card.Card.Id == Cthun)
                || CthunBits(me) >= 2))
            return legal.FirstOrDefault(task => IsPlay(task, Whip));
        return null;
    }

    // ---- 打断（阶段 8：指导 §3 组合技一路，计划层 D 置顶） ----

    // 次序：① 法力燃烧（组合技对手前 5 个费用回合的 -2 水晶）；② 公诉人（T4 起、对手手牌 ≥4 的锁边两张）；
    // ③ 脏鼠（对手手牌 ≥6 的偷进手牌）；④ 信天翁（XL 对手的必找窗口——洗重复拆它的高地条件）；
    // ⑤ 锋鳞（组合技对手前期的抬全场底费；0 费门在手时先放门——攻击线分支在它前面，分支次序保证）；
    // ⑥ 前沿哨所（组合技对手的抽牌税）。
    private PlayerTask Disrupt(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        if (opp != OppKind.Combo) return null;
        int turn = OwnTurn(me);
        if (Affordable(me, legal, ManaBurn) != null && turn <= 5) return First(me, legal, ManaBurn);
        IPlayable prosecutor = Affordable(me, legal, Prosecutor);
        if (prosecutor != null && turn >= 4 && me.Opponent.HandZone.Count >= 4)
            return First(me, legal, Prosecutor);
        IPlayable rat = Affordable(me, legal, Rat);
        if (rat != null && me.Opponent.HandZone.Count >= DisruptHandLine)
            return First(me, legal, Rat);
        IPlayable albatross = Affordable(me, legal, Albatross);
        if (albatross != null && OppMaxDeck(me) > XlDeck)
            return First(me, legal, Albatross);
        IPlayable razorscale = Affordable(me, legal, Razorscale);
        if (razorscale != null && turn <= 5 && !me.HandZone.Any(card => Portals.Contains(card.Card.Id)))
            return First(me, legal, Razorscale);
        IPlayable watchPost = Affordable(me, legal, WatchPost);
        if (watchPost != null && turn <= 5)
            return First(me, legal, WatchPost);
        return null;
    }

    // ---- 抽滤（阶段 3：指导 §4 的锁顶连招与决策点 4/9） ----

    // 次序：① 无底海渊（先把最便宜的两张随从抽走——只许在博学者之前，锁顶之后的海渊抽走的正是底层小牌，
    // 指导常见错误）；② 贪婪需求（抽 3 的中后期过牌主件）；③ 博学者（第 5 个费用回合起、牌库 ≥8 的锁顶）；
    // ④ 欧珀石（攻击攒档：≥2 攻抽 2、≥4 抽 3，0-1 档只在手牌见底时才值）。牌库到停手线或手牌满停手
    // （停手线按对手分级走 PlanRowFor(opp).DeckHold）。
    private static PlayerTask Dig(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        if (me.HandZone.Count >= HandCap || me.DeckZone.Count <= PlanRowFor(opp).DeckHold) return null;
        PlayerTask depths = First(me, legal, Depths);
        if (depths != null && !me.BoardZone.Any(minion => minion.Card.Id == Polkelt)) return depths;
        PlayerTask greed = First(me, legal, Greed);
        if (greed != null) return greed;
        IPlayable polkelt = Affordable(me, legal, Polkelt);
        if (polkelt != null && OwnTurn(me) >= PolkeltTurn && me.DeckZone.Count >= PolkeltDeckLine)
            return First(me, legal, Polkelt);
        IPlayable opal = Affordable(me, legal, Opal);
        if (opal != null && (opal[GameTag.TAG_SCRIPT_DATA_NUM_1] >= 2 || me.HandZone.Count <= 2))
            return First(me, legal, Opal);
        return null;
    }

    // ---- 线以外的局面交给贪心，先拿走会弄坏线的动作 ----

    // 归因教训（防归因三死法）：贪心对出牌只按费用打分、完全不认目标——每条禁令都要想清楚「禁了之后这张牌
    // 去哪」，禁完手里必须还剩合法动作（剩不下就收结束回合，僵局由 StallBreaker 顶上）。
    private PlayerTask Fallback(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        var allowed = new List<PlayerTask>(legal);
        // 布洛克斯加套件与克苏恩件全由线决定：门放对面满场是空结算、武器换装烧旧耐久、帝国之眼没满四条
        // 是白板、雷诺早交浪费回满、潜入/奋战/无界空宇贪心乱指目标会连自己人一起清、滑翔/芬利/咒符/欧珀石/
        // 海渊/博学者/虫害各有时机闸。
        allowed.RemoveAll(task => IsPlay(task) && (Portals.Contains(task.Source?.Card.Id) || task.Source?.Card.Id is Broxigar or Axe or Whip or Pick or Tusk
            || task.Source?.Card.Id is Cthun or Spawn or Reno or Infiltrate or LastStand or Expanse
            or Glide or Sigil or Finley or Opal or Depths or Polkelt or Infestation));
        // 英雄不许拿刀去撞撞不死的随从（换不掉的攻击是白送耐久加自伤；攻击线的英雄攻击都在 HeroAttack 里）。
        allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target is Minion foe
            && foe.Health + (foe.HasDivineShield ? 1 : 0) > me.Hero.AttackDamage);
        // 虫刺的 2 点不许指自己人。
        allowed.RemoveAll(task => IsPlay(task, Worm) && task.Target is ICharacter target
            && (target == me.Hero || target is Minion own && own.Controller == me));
        // 贪婪需求的交易收走（它的价值是抽 3，交易掉就是把过牌主件换废牌）。
        allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.TRADE_CARD && task.Source?.Card.Id == Greed);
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

    private static Minion OnBoard(Controller me, string id) => me.BoardZone.FirstOrDefault(minion => minion.Card.Id == id);

    // 手里这张牌付得起、且合法清单里有它的一次出牌（可以带目标，取第一个）。
    private static IPlayable Affordable(Controller me, IReadOnlyList<PlayerTask> legal, string id)
    {
        IPlayable card = InHand(me, id);
        return card != null && card.Cost <= me.RemainingMana && legal.Any(task => IsPlay(task, id)) ? card : null;
    }

    private static PlayerTask First(Controller me, IReadOnlyList<PlayerTask> legal, string id) =>
        legal.FirstOrDefault(task => IsPlay(task, id));
}
