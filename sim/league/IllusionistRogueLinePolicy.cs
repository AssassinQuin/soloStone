using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// 幻觉贼（尤格贼）的线策略（牌表 f83b7bd5a407，策略 kind 名 line-illusionist-rogue；注册行在 Policies.cs/Sampling.cs）：
/// 照打法指导（private/train-run/expert-lines/guide-illusionist-rogue.md）打——碎冰蹒跚者把狗头人幻术师垫成
/// 打出即死，亡语把手里的古神主谋尤格-萨隆搬上场变 1/1，暗影步收回（−2 费）再 8 费打出真身吃战吼的自主额外
/// 回合；尤格在场后每回合点一个技能（疯狂 10 伤 → 头脑双发 → 领域抽 5 → 崛起垫底），原野联络人喂连击抽牌
/// 当节奏兜底，对快攻靠掠夺者垫段清场撑到组合落地。
/// 它在模拟器里，不在引擎里：点名卡牌 ID 是它的本职，引擎一行不动。
/// 引擎口径按引擎语义写（guide 写的和引擎不一致处，以引擎为准）：
/// 幻术师亡语是 37.0.2 新文案——随机手牌随从变 1/1 离手（League/LOOT_412.cs 覆盖了上游套件的旧 CopyTask，
/// guide §2 说「引擎仍是旧文案」已过时）；伺机待发实际减 2 费（EX1_145o 走 CorePreparation.ConfigureDiscount
/// 的 ReduceCost(2)，Expert1CardsGen 注释里的「(3) less」是死注释）；尤格的额外回合是自主回合
/// （AutonomousTurnRules 由引擎替打，线不规划它，也指望不上它精准斩杀——指导决策点 2）。
/// <para>线是看局面判断下一步的：网络走岔一步之后的局面，老师照样标得出答案。</para>
/// <para>计划层（每个决定先评重心再进分支）：三条胜利路径各有 key 牌清单和时钟——搬运线（蹒跚者→幻术师→
/// 暗影步收 1/1 尤格→8 费真身，死线 T5 裸幻术师/T7 完整线）、节奏线（联络人+连击链，T4-6）、斩杀池线
/// （死亡之影洗阴影+疯狂的 10×n，T10+）。重心三档：BoardControl（对铺场快攻：活命第一，守场件阈值放宽、
/// 线接管攻击清威胁，尤格机提前落当保底）、Race（快攻但威胁可清：防守照旧、组合照钟走）、Combo（慢速对手：
/// 攒完全体竞速、疯狂点脸压血线、资源留给尤格机）。发现/探底的想要度按当前路径缺的 key 加权——抽牌优先级
/// 指向缺失 key，不无条件抽。</para>
/// <para>阶段（写进样本的 phase，训练按它加权、分阶段报吻合率）：
/// 1 换牌，2 普通出牌（交给贪心；场面压制重心下攻击由线接管清威胁），3 抽滤（行骗/挖掘宝藏/垂钓时光/异教地图和它们的发现、探底、交易挑选），
/// 4 防守（解件的出手纪律两路通用：掠夺者垫段点杀 ≥2 攻威胁、致聋术沉默 ≥2 攻威胁；鬼魅收 1 血归快攻一路），
/// 5 搬运组合（蹒跚者→幻术师连拍、暗影步回收
/// 1/1 尤格、8 费真身落地、死亡之影对尤格洗阴影），6 尤格技能机（激活与四技能的挑选、疯狂的指名），
/// 7 站场（联络人先落、眼线变废、掠夺者/刀），8 斩杀倾泻（手里和场上的脸伤够斩就全下；断供僵死——
/// 有效血到线以下、连续数个自己回合没有斩杀线——也并进这里全下赌斩杀线；快攻一路的抽滤有每回合限额）。</para>
/// <para>每局的统计（<see cref="Watch"/> 写的 8 个数）：0 尤格上场的回合（0=没下），1 第一次激活的回合（0=没激活），
/// 2 激活次数，3 1/1 尤格首次进场的回合（0=没发生），4 暗影步回收尤格的次数，5 幻术师亡语拉出尤格的回合
/// （0=没发生），6 死亡之影打出的次数，7 尤格的自主额外回合是否发生过（0/1）。</para>
/// </summary>
public sealed class IllusionistRogueLinePolicy : IJudging
{
    public const int PhaseMulligan = 1, PhaseOrdinary = 2, PhaseDig = 3, PhaseDefend = 4, PhaseCarry = 5,
        PhaseLoop = 6, PhaseSetup = 7, PhaseFinish = 8;

    private const string Yogg = "BE_009", Brain = "BE_009t1", Madness = "BE_009t2", Ascent = "BE_009t3", Domain = "BE_009t4";
    private const string Illusionist = "LOOT_412", Shambler = "TID_078", ShambleEnchant = "TID_078e";
    private const string Shadowstep = "EX1_144", Prep = "EX1_145", Death = "ULD_286";
    private const string Demise = "RLK_567", Agent = "CATA_200", Contact = "BAR_317", Plunderer = "DMF_519";
    private const string Cutlass = "DED_004", Pick = "DEEP_014", Swindle = "DMF_515", Map = "TLC_515";
    private const string Treasure = "TOY_510", Fishing = "TSC_916", Ghostly = "RLK_573", Deafen = "JAM_022";
    private const string FakeCoin = "CFM_630", Coin = "GAME_005";

    private static readonly string[] Abilities = { Brain, Madness, Ascent, Domain };

    /// <summary>暗影步后的尤格真身落地线：10−2=8（引擎口径：回手清附魔，回来的是 7/5 本体，Minion.Reset）。</summary>
    public const int YoggReplayCost = 8;
    /// <summary>10 费裸打尤格的回合线（指导 §4：T8+ 起或组合件没了才裸打，平时留给暗影步路线）。</summary>
    public const int RawYoggFromTurn = 8;
    /// <summary>快攻弃线闸（指导决策点 8）：第几个自己回合起、有效血多少以下，没有掠夺者就放弃组合线转节奏打脸。</summary>
    public const int AggroDropTurn = 6, AggroDropHealth = 15;
    /// <summary>疯狂的点名伤害（引擎口径：BE_009t2 固定 10，两边场面加英雄都是合法目标）。</summary>
    public const int MadnessDamage = 10;
    /// <summary>抽滤停手线：牌库剩这么多张不再抽（疲劳暴毙）、手牌到上限不再抽（溢出烧牌）。</summary>
    public const int FatigueHold = 2, HandCap = 10;

    // 计划层的铺场识别（gate 对手是原型级，职业字段分不出暗影牧和 XL 牧）：识别窗内认出洪场就翻快攻一路
    // （影牧的洪场 T8 才成阵，窗比它短，成阵之后的洪场整局都被当慢速打活活咬死）。认出就不回头（PlanLane）。
    private const int PlanFloodTurn = 8, PlanFloodMinions = 2, PlanFloodAttack = 4, PlanFloodFace = 4;
    // 场面压制的门槛（快攻一路）：对面场面威胁（随从攻+武器攻）到这么多，或我的有效血掉到这么多（影牧一轮
    // 爆发 12+，血闸要赶在爆发合上之前过线，不是爆发之后），或对面身板数到 PlanSwarmMinions 只（成长铺场的
    // 攻击和起不来，只数先过线）——重心转 BoardControl：守场件阈值放宽、线接管攻击清威胁、尤格机提前落当保底。
    private const int PlanDyingThreat = 6, PlanDyingHealth = 22;
    // BoardControl 重心下尤格的裸打死线提前到 T7：机子早一回合落地，洪场就早一回合被按住。
    private const int PlanYoggSaveTurn = 7;
    // 解件的出手下限（两路通用，掠夺者的点杀与致聋术的沉默共用）：≥2 攻的威胁才配解件——1 攻杂兵留给
    // 场面交换和鬼魅的收账线（PlanGhostlyAtk），解件打 1/1 杂毛是浪费形态；慢速坐席翻路前也按这条出手，
    // 解件憋到死（整局零出手）比早用亏。
    private const int PlanRemovalAtk = 2;
    // 铺场阵的只数线：对面身板数到这么多就按洪场/压制读——成长铺场（Lynessa 类）的杂毛攻击和永远到不了
    // 威胁线，攻击读不出来，身板数才是它的指纹；XL/巨物慢速阵的大件少、只数也少，进不了这条线。
    private const int PlanSwarmMinions = 4;
    // 断供降级（全下）的闸：有效血压到 AllInHealth 以下、连续 AllInStallTurns 个自己回合手里加场上的脸伤
    // 都够不到对面的有效血（只磨血不涨进度，也没有斩杀件）→ 断供僵死，转全下赌斩杀线。
    private const int AllInHealth = 10, AllInStallTurns = 3;
    // 快攻一路的抽滤限额（每回合）：掉血期连做五笔抽滤空过一整回合是 T2-T4 的死法——限额把剩下的费用
    // 让给防守与站场（Setup/Defend 在抽滤之前已经拿过机会），抽滤匀到多个回合里做。
    private const int AggroDigPerTurn = 2;
    // 场面压制下鬼魅攻击的收账线：1 血怪要 ≥2 攻才动用解件收——1 攻杂兵留给场面交换（线接管的攻击 1 换 1
    // 就能清），解件打 1 费杂毛是解件冻死；Race 重心攻击归贪心，鬼魅照旧收头。
    private const int PlanGhostlyAtk = 2;
    // 慢速一路的抽滤停手线：牌库留这么多张（阴影和领域燃料压在库里，见底=自己拆了复制线）；快攻一路维持 FatigueHold。
    private const int PlanSlowFatigueHold = 8;
    // 竞速压血线（Combo 重心）的疯狂点脸条件：对面场面总攻到这么多以下、有效血压到这么多以下——威胁可扛时
    // 10 伤点脸是每回合的固定竞速收入，把慢速对手压进斩杀线（恩佐斯贼/慢法的输局常差这一两段）。
    private const int PlanMadnessRaceAttack = 3, PlanMadnessRaceFace = 20;
    // 发现/探底的缺失 key 加权：搬运线 key 缺一件上提/已到手压下（重复件发现出来是废牌）；死亡之影与守场件提一半。
    private const int PlanKeyMissing = 12, PlanKeyHave = -20, PlanKeyMissingHalf = 6, PlanKeyHaveHalf = -10;

    private readonly IPolicy _fallback;
    private Game _planGame;
    private bool _planAggroSeen;
    // 断供计账与抽滤限额的计账（各按局与自己的回合序清零——判定只用局面状态，无墙钟/随机，对局日志可复现）。
    private Game _stallGame, _digGame;
    private int _stallSeenTurn, _stallStreak, _digOwn, _digCount;
    public string Name => "line-illusionist-rogue";

    public IllusionistRogueLinePolicy(IPolicy fallback) => _fallback = fallback;

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) => Judge(game, player, legal).Task;

    /// <summary>最近一次判的结果。录音策略拿它当答案：老师自己打的局面，答案就是它刚才那一步，不重判一遍。</summary>
    public (PlayerTask Task, int Phase) Last { get; private set; }

    public (PlayerTask Task, int Phase) Judge(Game game, Controller me, IReadOnlyList<PlayerTask> legal) => Last = Decide(game, me, legal);

    private (PlayerTask Task, int Phase) Decide(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (me.Choice?.ChoiceType == ChoiceType.MULLIGAN)
            return (KeepCards(me, legal), PhaseMulligan);
        // 计划层先于一切分支：这局对手是哪一路、这一手按什么重心打。
        OppKind opp = PlanLane(game, me);
        PlanFocus focus = EvaluatePlan(me, opp);
        TrackStall(me);
        PlayerTask task = OldGod(game, me, legal);
        if (task != null) return (task, PhaseLoop);
        if (legal.Count != 0 && legal.All(option => option is ChooseTask))
            return PickTask(game, me, legal, focus);
        task = Finish(me, legal);
        if (task != null) return (task, PhaseFinish);
        task = StalledAllIn(me, legal);
        if (task != null) return (task, PhaseFinish);
        task = Defend(me, opp, focus, legal);
        if (task != null) return (task, PhaseDefend);
        task = Setup(me, legal);
        if (task != null) return (task, PhaseSetup);
        task = Carry(me, opp, focus, legal);
        if (task != null) return (task, PhaseCarry);
        task = Dig(me, opp, legal);
        if (task != null) return (task, PhaseDig);
        task = PlanAttack(me, focus, legal);
        if (task != null) return (task, PhaseOrdinary);
        return (Fallback(me, opp, focus, legal), PhaseOrdinary);
    }

    /// <summary>每个决定之后记一次，记到这一局的统计里（各下标是什么见类注释）。</summary>
    public void Watch(Game game, Controller me, PlayerTask task, int[] stats)
    {
        if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
        {
            string id = task.Source?.Card.Id;
            if (id == Yogg && stats[0] == 0) stats[0] = game.Turn;
            if (id == Shadowstep && IsOneYogg(task.Target as Minion)) stats[4]++;
            // 打出幻术师之后 1/1 尤格已经在场：亡语这一跳拉的就是它（引擎口径：随机手牌随从变 1/1 离手）。
            if (id == Illusionist && stats[5] == 0 && me.BoardZone.Any(IsOneYogg)) stats[5] = game.Turn;
            if (id == Death) stats[6]++;
        }
        if (task.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD && task.Source?.Card.Id == Yogg)
        {
            stats[2]++;
            if (stats[1] == 0) stats[1] = game.Turn;
        }
        if (stats[3] == 0 && me.BoardZone.Any(IsOneYogg)) stats[3] = game.Turn;
        // 自主回合是引擎替打的（AI_MAKES_DECISIONS_FOR_PLAYER）：它发生过就是取胜引擎跑通了一眼。
        if (AutonomousTurnRules.HasUsed(me)) stats[7] = 1;
    }

    // ---- 计划层：对手路与重心 ----

    /// <summary>对局按对手分两路：快攻铺场一路（清场撑组合）与慢速组合一路（竞速抢尤格）。局内用的先验是
    /// <see cref="PlayKind"/>（按对局形态修正职业二值）加开局铺场识别；换牌留牌表（Keeps）另走
    /// <see cref="ClassToKind"/> 的职业快攻先验——留牌管起手，这里的分类管打路。</summary>
    internal static OppKind OpponentKind(Controller me)
    {
        OppKind kind = PlayKind(me.Opponent.HeroClass);
        if (kind == OppKind.Combo && IsFlood(me)) return OppKind.Aggro;
        return kind;
    }

    internal enum OppKind { Aggro, Combo }

    internal enum PlanFocus { BoardControl, Race, Combo }

    /// <summary>这一手按什么重心打（计划层统一评估，只用局面状态，不引墙钟/随机——对局日志字节可复现）：
    /// 慢速一路竞速攒体；快攻一路按威胁与血线分场面压制与照表竞速。</summary>
    internal static PlanFocus EvaluatePlan(Controller me, OppKind opp)
    {
        if (opp != OppKind.Aggro) return PlanFocus.Combo;
        int threat = me.Opponent.BoardZone.Sum(minion => minion.AttackDamage) + (me.Opponent.Hero.Weapon?.AttackDamage ?? 0);
        return threat >= PlanDyingThreat || EffectiveHealth(me) <= PlanDyingHealth
            || me.Opponent.BoardZone.Count >= PlanSwarmMinions ? PlanFocus.BoardControl : PlanFocus.Race;
    }

    /// <summary>这一局盯住的对手路：铺场型一旦认出就不回头——洪场快攻在中盘继续咬脸，中盘转慢线等于停防。</summary>
    internal OppKind PlanLane(Game game, Controller me)
    {
        if (!ReferenceEquals(game, _planGame)) { _planGame = game; _planAggroSeen = false; }
        if (!_planAggroSeen && IsFlood(me)) _planAggroSeen = true;
        return _planAggroSeen ? OppKind.Aggro : OpponentKind(me);
    }

    // 局内的职业先验（guide §7 对局表按职业分档 + meta 原型形态）：法（XL 高奇术/慢法）、牧（大任务线/XL 牧）、
    // 术、贼（恩佐斯/镜像）、死骑是慢速组合一路；狂野的萨/猎/德/战/瞎/骑开局就铺场。影牧这类洪场牧和快法由
    // 铺场识别翻到快攻路。
    private static OppKind PlayKind(CardClass heroClass) => heroClass switch
    {
        CardClass.MAGE or CardClass.PRIEST or CardClass.WARLOCK or CardClass.ROGUE or CardClass.DEATHKNIGHT => OppKind.Combo,
        _ => OppKind.Aggro,
    };

    // 铺场识别（窗内判定，两路）：脸伤前置的一路——脸已掉 ≥PlanFloodFace 血、对面 ≥PlanFloodMinions 只且
    // 合计 ≥PlanFloodAttack 攻（被咬过的铺场才是洪场的指纹；纯威胁翻会把 XL 巨人阵这类场攻过线的慢速大件阵
    // 误翻进快攻路）；只数的一路——身板数到 PlanSwarmMinions 只（成长铺场的攻击和起不来，只数是它唯一的
    // 指纹）。慢速对手（大任务线牧、XL 高奇术）窗内不铺这种场，不满足这两条。
    private static bool IsFlood(Controller me) => OwnTurn(me) <= PlanFloodTurn
        && me.Opponent.BoardZone.Count >= PlanFloodMinions
        && (me.Hero.Damage >= PlanFloodFace
            && me.Opponent.BoardZone.Sum(minion => minion.AttackDamage) >= PlanFloodAttack
            || me.Opponent.BoardZone.Count >= PlanSwarmMinions);

    // 抽滤停手线按对手路分级（资源冻死归因：抽见底=自己把复制线拆了）；快攻一路维持 FatigueHold（活命局用不着深挖）。
    internal static int PlanFatigueHold(OppKind opp) => opp == OppKind.Aggro ? FatigueHold : PlanSlowFatigueHold;

    // ---- 对手分类（换牌用）与留牌表 ----

    // 换牌按职业两路（指导 §3/§7 的胜率分档，留牌表按职业先验）：萨/猎/法/德是快攻铺场一路（清场撑组合），
    // 牧/术/贼内战/死骑是组合技控场一路（竞速抢尤格）；战士/恶魔猎手/骑士没进指导的对局表，按狂野里这三个
    // 职业的常见形态（海盗战、快攻骑、瞎）归到快攻一路。
    private static OppKind ClassToKind(CardClass heroClass) => heroClass switch
    {
        CardClass.SHAMAN or CardClass.HUNTER or CardClass.MAGE or CardClass.DRUID
            or CardClass.WARRIOR or CardClass.DEMONHUNTER or CardClass.PALADIN => OppKind.Aggro,
        _ => OppKind.Combo,
    };

    // 换牌留牌表（指导第 3 节 hsmonk 1,575 局留牌表）：通用必留——蹒跚者、尤格、挖掘宝藏、矿锄、行骗；
    // 视情况留里数据倾向留的——联络人（保留 91%）、弯刀（69%）、幻术师（63%，对快攻不配套时不留）；
    // 快攻额外留掠夺者和致聋术（清场两件）；一律换——暗影步、垂钓时光、鬼魅攻击、伪造幸运币、古神的眼线、
    // 致聋术/掠夺者（非快攻）、伺机待发、异教地图、死亡之影（起手换，中盘再找）、殒命暗影。
    public static bool Keeps(string id, CardClass opponent)
    {
        if (id is Coin) return true;
        return ClassToKind(opponent) == OppKind.Aggro
            ? id is Shambler or Yogg or Treasure or Pick or Swindle or Contact or Cutlass or Plunderer or Deafen
            : id is Shambler or Yogg or Treasure or Pick or Swindle or Contact or Cutlass or Illusionist;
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

    // ---- 选择与计数 ----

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

    // 挂着的选择里每一个选项和它指的是哪张牌（垂钓时光的探底、异教地图的发现与补选、眼线的变形、疯狂的指名）。
    private static List<Option> Options(Game game, IReadOnlyList<PlayerTask> legal)
    {
        var options = new List<Option>();
        foreach (PlayerTask task in legal)
            if (task is ChooseTask pick && pick.Choices.Count != 0 && game.IdEntityDic.TryGetValue(pick.Choices[0], out IPlayable entity))
                options.Add(new Option(task, entity));
        return options;
    }

    // 引出这个选择的那张牌（探底/发现/变形是新式决定，疯狂指名是旧式 Choice）；不知道就是 null。
    private static string Asking(Game game, Controller me)
    {
        int id = Runner.Pending(game)?.SourceId ?? me.Choice?.SourceId ?? 0;
        return id != 0 && game.IdEntityDic.TryGetValue(id, out IPlayable asking) ? asking.Card.Id : null;
    }

    // 1/1 尤格：搬运线的中转站（幻术师亡语把 7/5 本体变成的 1/1；暗影步只收它，其他目标全是亏账）。
    private static bool IsOneYogg(Minion minion) => minion != null && minion.Card.Id == Yogg
        && minion.AttackDamage == 1 && minion.Health == 1;

    private static int EffectiveHealth(Controller me) => me.Hero.Health + me.Hero.Armor;

    // 自己的第几个回合：game.Turn 两边轮流数（1 是先手第一回合），先手的第 n 回合是 2n-1，后手是 2n。
    private static int OwnTurn(Controller me) => (me.Game.Turn + 1) / 2;

    private static IPlayable InHand(Controller me, string id) => me.HandZone.FirstOrDefault(card => card.Card.Id == id);

    private static Minion OnBoard(Controller me, string id) => me.BoardZone.FirstOrDefault(minion => minion.Card.Id == id);

    // ---- 尤格技能机（阶段 6） ----

    // 尤格在场就点：一回合一体一次（引擎把激活计入攻击次数，CanActivate 拦住第二次）；
    // 有四个技能没用完时它不能攻击（引擎 OldGodRules.BlocksAttack），攻击分支根本不会出现在合法清单里，
    // 线不用（也不能）替贪心收攻击。激活之后引擎开「还剩哪些技能」的选择，挑选按指导 §2-2 的次序：
    // 疯狂（斩杀/解场，对面有活口或脸够斩）→ 头脑（手里有法术才配双发）→ 领域（牌库有法术才不白点）→ 崛起垫底。
    private PlayerTask OldGod(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        List<Option> options = Options(game, legal);
        if (options.Count != 0)
        {
            // 技能挑选的选择（选项是 BE_009t1..t4 四张技能牌）。
            if (options.All(option => Abilities.Contains(option.Id)))
                return options.OrderByDescending(option => AbilityRank(me, option.Id)).First().Task;
            // 疯狂的指名选择交 PickTask（只打对面）；别的选择不归技能机。
            return null;
        }
        // 几个尤格都能激活时，挑没用完的技能最多的那个。
        PlayerTask activate = null;
        int mostLeft = -1;
        foreach (PlayerTask task in legal)
        {
            if (task.PlayerTaskType != PlayerTaskType.ACTIVATE_OLD_GOD || task.Source is not Minion god || god.Card.Id != Yogg) continue;
            int left = Abilities.Length - System.Numerics.BitOperations.PopCount((uint)OldGodRules.UsedAbilities(god));
            if (left > mostLeft) { mostLeft = left; activate = task; }
        }
        return activate;
    }

    // 技能的挑选次序（指导 §2-2/§5-5）：疯狂永远先点（10 伤放哪都值）；头脑要手里有法术可双发；领域要牌库
    // 还有法术可抽；崛起垫底（把手里法术升档是最后的手段）。
    private static int AbilityRank(Controller me, string id) => id switch
    {
        Madness => 4,
        Brain => me.HandZone.Any(card => card.Card.Type == CardType.SPELL) ? 3 : 0,
        Domain => me.DeckZone.Any(card => card.Card.Type == CardType.SPELL) ? 2 : 0,
        Ascent => 1,
        _ => 0,
    };

    // ---- 挂起选择的挑选（阶段 3/6/7 的续接） ----

    // 疯狂的指名：只打对面（脸够斩先斩脸；Combo 重心且对面威胁可扛、血线已压低时点脸竞速；其余点攻击最高的
    // 活随从，没有活随从打脸）；选项里的自己人和自己的脸永远不选（疯狂的 10 伤打自己人=白送对面一段斩杀）。
    private static (PlayerTask, int) PickTask(Game game, Controller me, IReadOnlyList<PlayerTask> legal, PlanFocus focus)
    {
        List<Option> options = Options(game, legal);
        if (options.Count == 0) return (legal[0], PhaseOrdinary);
        if (options.All(option => Abilities.Contains(option.Id)))
            return (options.OrderByDescending(option => AbilityRank(me, option.Id)).First().Task, PhaseLoop);
        // 疯狂的指名这一类「场上有英雄和随从」的目标选择才走只打对面的分支：候选是两边场面上的活体——探底/发现
        // 的候选是不在场的卡牌实体（垂钓时光给的三张都是自己人的随从卡，两边场面都没有它），不设门它会把 target
        // 落到空的 face 上提名 null（动作非法）。
        if (options.All(option => option.Entity is Hero
            || option.Entity is Minion minion
                && (me.BoardZone.Contains(minion) || me.Opponent.BoardZone.Contains(minion))))
        {
            Option face = options.FirstOrDefault(option => option.Entity == me.Opponent.Hero);
            if (face.Entity != null && EffectiveHealth(me.Opponent) <= MadnessDamage) return (face.Task, PhaseLoop);
            // 竞速压血线（Combo 重心）：对面威胁可扛、血线已压低时，疯狂的 10 伤点脸是每回合的固定收入。
            if (face.Entity != null && focus == PlanFocus.Combo
                && me.Opponent.BoardZone.Sum(minion => minion.AttackDamage) <= PlanMadnessRaceAttack
                && EffectiveHealth(me.Opponent) <= PlanMadnessRaceFace)
                return (face.Task, PhaseLoop);
            Option threat = options.Where(option => option.Entity is Minion minion && minion.Controller != me)
                .OrderByDescending(option => ((Minion)option.Entity).AttackDamage)
                .ThenByDescending(option => ((Minion)option.Entity).Health).FirstOrDefault();
            Option target = threat.Id != null ? threat : face;
            if (target.Entity != null) return (target.Task, PhaseLoop);
            // 门内凑不出对面目标（对面英雄和对面活随从都不在选项里）不提名：到这里 target.Task 是 null，
            // 提名出去就是非法动作——落回下面按想要度挑（选项本身全在合法清单里）。
        }
        if (Asking(game, me) == Agent)
            return (options.OrderBy(option => TransformWorst(me, option.Id)).ThenBy(option => Cost(option.Entity)).First().Task, PhaseSetup);
        return (options.OrderByDescending(option => Wanted(me, option.Id)).ThenBy(option => Cost(option.Entity)).First().Task, PhaseDig);
    }

    // 现在多想要哪张（垂钓时光的探底、异教地图的发现与补选）：组合件最想要，过牌件其次；再按计划层的缺失 key
    // 加权重排——抽牌优先级指向当前路径缺的 key（暗影步不在基表里，缺它时靠这条把它提到废牌前面）。
    private static int Wanted(Controller me, string id) => PlanKeyBonus(me, id) + id switch
    {
        Yogg => 100,
        Illusionist => 95,
        Shambler => 90,
        Death => 80,
        Swindle => 70,
        Contact => 65,
        Treasure => 60,
        Fishing => 55,
        Map => 50,
        Plunderer => 45,
        Deafen => 40,
        Cutlass => 38,
        Pick => 36,
        FakeCoin or Coin => 30,
        Prep => 28,
        Ghostly => 26,
        Demise => 24,
        _ => Cards.FromId(id)?.Cost ?? 0,
    };

    // 缺失 key 加权：搬运线 key（尤格/幻术师/蹒跚者/暗影步）缺一件大幅上提、已到手大幅下压——重复件发现出来
    // 是废牌，把手里的件再「想要」一遍只会让发现空转；死亡之影与守场件（掠夺者/致聋术）提一半。在场上的同算已到手。
    internal static int PlanKeyBonus(Controller me, string id)
    {
        bool have = InHand(me, id) != null || OnBoard(me, id) != null;
        return id switch
        {
            Yogg or Illusionist or Shambler or Shadowstep => have ? PlanKeyHave : PlanKeyMissing,
            Death or Plunderer or Deafen => have ? PlanKeyHaveHalf : PlanKeyMissingHalf,
            _ => 0,
        };
    }

    // 眼线战吼的变形次序，数字小的先变（指导 §4：把冗余法术换成幸运币凑组合费）：重复的 0-1 费垫牌先变
    // （第 2 张伺机待发/暗影步/鬼魅/垂钓），币变币不亏，殒命暗影在有更好的法术可跟时是废件；组合件和抽滤
    // 核心（返回 50）永不变——变形把尤格/幻术师变成币等于拆线。
    private static int TransformWorst(Controller me, string id)
    {
        int copies = me.HandZone.Count(card => card.Card.Id == id);
        return id switch
        {
            Prep when copies > 1 => 10,
            Shadowstep when copies > 1 => 11,
            FakeCoin or Coin => 12,
            Ghostly when copies > 1 => 13,
            Fishing when copies > 1 => 14,
            Map when copies > 1 => 15,
            Treasure when copies > 1 => 16,
            Plunderer when copies > 1 => 17,
            Demise => 30,
            Ghostly => 36,
            Fishing => 37,
            Treasure => 38,
            Plunderer => 41,
            Deafen => 42,
            Map => 43,
            Cutlass => 44,
            Pick => 45,
            _ => 50,
        };
    }

    // 手里有没有可以放心变成币的牌（眼线的战吼必变形，引擎不提供「不变形」的出口）。
    private static bool TransformFuel(Controller me) =>
        me.HandZone.Where(card => card.Card.Id != Agent).Any(card => TransformWorst(me, card.Card.Id) < 40);

    // ---- 斩杀倾泻（阶段 8） ----

    // 手里和场上的全部脸伤（鬼魅的张数 + 没砍过的刀 + 没累过的随从攻）：Finish 判斩杀、断供识别判
    // 「够不到对面的血」共用这一本账。疯狂的 10×n 不在这里算——技能机每回合先点疯狂，点完之后这里的账
    // 自然把它记进去了。
    private static int LethalPool(Controller me)
    {
        int heroHit = me.Hero.NumAttacksThisTurn == 0 ? me.Hero.AttackDamage : 0;
        return me.HandZone.Count(card => card.Card.Id == Ghostly) + heroHit
            + me.BoardZone.Where(minion => minion.AttackDamage > 0 && !minion.IsExhausted).Sum(minion => minion.AttackDamage);
    }

    // 手里加场上的脸伤够斩就全下（指导 §4 收官期的斩杀判据的简化版）。
    private static PlayerTask Finish(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        Controller foe = me.Opponent;
        if (LethalPool(me) < foe.Hero.Health + foe.Hero.Armor) return null;
        return legal.FirstOrDefault(task => IsPlay(task, Ghostly) && task.Target == foe.Hero)
            ?? legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target == foe.Hero)
            ?? legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK && task.Target == foe.Hero);
    }

    // ---- 断供降级（全下，并进斩杀倾泻的账） ----

    // 每个自己回合记一次账：有效血在 AllInHealth 以下、而手里加场上的脸伤连对面的有效血都够不到
    // （只磨血不涨进度，也没有斩杀件）连续 AllInStallTurns 个回合 → 断供僵死。判定只用局面状态，
    // 无墙钟/随机，对局日志可复现。
    private void TrackStall(Controller me)
    {
        int own = OwnTurn(me);
        if (ReferenceEquals(me.Game, _stallGame) && own == _stallSeenTurn) return;
        _stallGame = me.Game;
        _stallSeenTurn = own;
        _stallStreak = EffectiveHealth(me) <= AllInHealth && LethalPool(me) < EffectiveHealth(me.Opponent)
            ? _stallStreak + 1 : 0;
    }

    // 断供后的全下：先把手里的脸伤全部打出去（随从和刀都打脸），再按「最便宜的先倒」把可打的牌倒尽——
    // 断供局的胜利只剩斩杀线，资源压在手里就是白输（僵死的形态：只剩武器+技能+联络人磨血，拖到死）。
    // 打了也白打的件（HoldBack）照旧扣住；倒完剩下的动作交回正常分支。
    private PlayerTask StalledAllIn(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (_stallStreak < AllInStallTurns) return null;
        PlayerTask hit = legal.FirstOrDefault(task =>
            (task.PlayerTaskType is PlayerTaskType.MINION_ATTACK or PlayerTaskType.HERO_ATTACK)
            && task.Target == me.Opponent.Hero);
        if (hit != null) return hit;
        return legal.Where(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && !HoldBack(me, task)
                && !(task.Target == me.Hero || task.Target is Minion own && own.Controller == me))
            .OrderBy(task => Cost(task.Source)).ThenBy(task => task.Source?.Card.Id ?? "", StringComparer.Ordinal)
            .FirstOrDefault();
    }

    // 全下也倒不出去的件：伺机待发单打是白费、殒命暗影打出本体等于把 0 费牌扔进无底洞、暗影步与死亡之影
    // 都要正经目标（回 1/1 尤格/洗场上的尤格）、眼线的战吼必变形（变形核心件=拆线）；手里有武器时两把刀
    // 都不换（白拆耐久）。这几件由正常分支（Carry/Setup/Fallback 的闸）管。
    private static bool HoldBack(Controller me, PlayerTask task) => task.Source?.Card.Id is Prep or Demise or Shadowstep or Death or Agent
        || task.Source?.Card.Id is Cutlass or Pick && me.Hero.Weapon != null;

    // ---- 防守（阶段 4：活命第一，指导 §3 快攻一路；解件的出手纪律两路通用） ----

    // 掠夺者的连击段数=本回合垫过的牌数（引擎口径：结算时它自己已计入 NumCardsPlayedThisTurn，段数是那个数减一），
    // 圣盾要多垫一段；打得死才出手，差一段就先垫伪造幸运币（币本来就是 0 费垫牌）。解件的出手纪律两路通用
    // （慢速坐席翻路前解件整局零出手的死法）：可击杀、可沉默的 ≥2 攻威胁就换掉——1 攻杂兵不配解件
    // （PlanRemovalAtk），留给场面交换和鬼魅的收账线；鬼魅收 1 血只归快攻一路（慢速一路的鬼魅当抽牌走 Dig）。
    private static PlayerTask Defend(Controller me, OppKind opp, PlanFocus focus, IReadOnlyList<PlayerTask> legal)
    {
        Minion target = me.Opponent.BoardZone
            .Where(minion => minion.AttackDamage >= PlanRemovalAtk
                && minion.Health + (minion.HasDivineShield ? 1 : 0) <= me.NumCardsPlayedThisTurn)
            .OrderByDescending(minion => minion.AttackDamage).ThenByDescending(minion => minion.Health).FirstOrDefault();
        PlayerTask plunder = target == null ? null : legal.FirstOrDefault(task => IsPlay(task, Plunderer) && task.Target == target);
        if (plunder != null) return plunder;
        // 垫币凑段：掠夺者还在手里、差的那一两段币补得上时，先垫币，下一个决定掠夺者收人（下限同样管凑段）。
        int coins = me.HandZone.Count(card => card.Card.Id is FakeCoin or Coin);
        bool reachable = me.Opponent.BoardZone.Any(minion =>
        {
            int cost = minion.Health + (minion.HasDivineShield ? 1 : 0);
            return minion.AttackDamage >= PlanRemovalAtk && cost > me.NumCardsPlayedThisTurn
                && cost <= me.NumCardsPlayedThisTurn + coins;
        });
        if (reachable && InHand(me, Plunderer) != null)
            return legal.FirstOrDefault(task => IsPlay(task, FakeCoin) || IsPlay(task, Coin));
        // 致聋术：≥2 攻的威胁就出手，两路一样（换掉威胁源，不是憋到死——沉默连成长附魔一起剥掉），攻最高的先沉默。
        Minion noisy = me.Opponent.BoardZone.Where(minion => minion.AttackDamage >= PlanRemovalAtk)
            .OrderByDescending(minion => minion.AttackDamage).FirstOrDefault();
        if (noisy != null)
        {
            PlayerTask silence = legal.FirstOrDefault(task => IsPlay(task, Deafen) && task.Target == noisy);
            if (silence != null) return silence;
        }
        if (opp != OppKind.Aggro) return null;
        // 鬼魅攻击收 1 血（圣盾的留给掠夺者/致聋术；场面压制下 1 攻杂兵不吃它——留给场面交换，见 PlanGhostlyAtk）。
        Minion one = me.Opponent.BoardZone.Where(minion => minion.Health <= 1 && !minion.HasDivineShield
                && (focus != PlanFocus.BoardControl || minion.AttackDamage >= PlanGhostlyAtk))
            .OrderByDescending(minion => minion.AttackDamage).FirstOrDefault();
        return one == null ? null : legal.FirstOrDefault(task => IsPlay(task, Ghostly) && task.Target == one);
    }

    // ---- 场面压制的攻击接管（BoardControl 重心，阶段 2 记账） ----

    // 贪心只按攻击/血算交换，不认「清了这只每轮少咬几口脸」——洪场对局里它的 2/1 撞脸比 1 换 1 的清场分高，
    // 对面的铺场于是原样站到中盘。BoardControl 重心下线接管攻击：能杀对面随从的攻击里挑杀掉的攻最高的下手
    // （1 换 1 也值——每清一只，对面的脸伤时钟就慢一拍）；一只都杀不动就全部打脸。尤格本体不拿去换杂毛
    // （它是取胜引擎，攻击走打脸），只对 BoardControl 接管，Race/Combo 的攻击照旧归贪心；接管只从合法清单里挑，
    // 凑不出就交回贪心。
    private static PlayerTask PlanAttack(Controller me, PlanFocus focus, IReadOnlyList<PlayerTask> legal)
    {
        if (focus != PlanFocus.BoardControl) return null;
        PlayerTask best = null;
        int bestAtk = -1;
        foreach (PlayerTask task in legal)
        {
            if (task.PlayerTaskType != PlayerTaskType.MINION_ATTACK) continue;
            if (task.Target is not Minion defender || defender.Controller == me) continue;
            if (task.Source is not Minion attacker || attacker.Card.Id == Yogg) continue;
            if (attacker.AttackDamage < defender.Health + (defender.HasDivineShield ? 1 : 0)) continue;
            if (defender.AttackDamage > bestAtk) { bestAtk = defender.AttackDamage; best = task; }
        }
        return best ?? legal.FirstOrDefault(task =>
            (task.PlayerTaskType is PlayerTaskType.MINION_ATTACK or PlayerTaskType.HERO_ATTACK) && task.Target == me.Opponent.Hero);
    }

    // ---- 站场（阶段 7：联络人先落、眼线变废、掠夺者/刀） ----

    // 原野联络人先落场（指导 §4：联络人先下，连击牌后打——它吃每一张战吼/连击牌）；古神的眼线只在手里有
    // 可变的冗余牌时下（战吼必变形，引擎没有「不变形」的出口，手里只剩核心件时下它是拆线）；掠夺者当 2/1
    // 身板站场（连击段的清场在 Defend，这里只许无目标的裸下——连击开着时打谁由 Defend 说，不许随手点）；
    // 疾速矿锄随时换装（指导：T2 换矿锄，英雄攻击触发抽牌），黑水弯刀只在没武器时装。
    private static PlayerTask Setup(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        PlayerTask contact = legal.FirstOrDefault(task => IsPlay(task, Contact));
        if (contact != null) return contact;
        PlayerTask agent = legal.FirstOrDefault(task => IsPlay(task, Agent));
        if (agent != null && TransformFuel(me)) return agent;
        PlayerTask plunderer = legal.FirstOrDefault(task => IsPlay(task, Plunderer) && task.Target == null);
        if (plunderer != null) return plunderer;
        PlayerTask pick = legal.FirstOrDefault(task => IsPlay(task, Pick));
        if (pick != null) return pick;
        return me.Hero.Weapon == null ? legal.FirstOrDefault(task => IsPlay(task, Cutlass)) : null;
    }

    // ---- 搬运组合（阶段 5：整条线的取胜引擎，指导 §2-1/§4 组合期） ----

    // 次序：① 暗影步收回 1/1 尤格（回收后 8 费当回合付得起才收——收了打不出等于白送一回合场面）；
    // ② 8 费真身落地（回手清掉了 1/1 附魔，Minion.Reset，落地的是 7/5 本体，战吼给自主额外回合）；
    // ③ 弃线闸（对快攻 T6 血线 15 以下又没有掠夺者 → 组合线让位给节奏打脸，指导决策点 8——已到手的尤格
    // 不受它管，①②在闸之前）；④ 10 费裸打（T8+、组合件已经不在手里，或场面压制重心下 T7 保底死线——机子
    // 落地才按得住洪场）；⑤ 蹒跚者→幻术师连拍（手里除组合件——先拍的蹒跚者
    // 和幻术师自己——外只剩尤格才开：亡语抽的是打出幻术师那刻的手牌随从池，蹒跚者那时已离手，多一只杂毛
    // 才是二选一赌命，指导错误 1/决策点 1；能连拍就连拍，
    // 拖一回合等于把组合整体推迟，指导错误 2）；⑥ 死亡之影对场上的尤格洗阴影（对快攻不花 4 费做长线，指导
    // 决策点 4；伺机待发只配它的 4→2，指导决策点 6）。蹒跚者的附魔不挑回合（引擎口径：挂到下一个亡语随从
    // 打出为止），但它只在连拍凑得齐时才打。
    private PlayerTask Carry(Controller me, OppKind opp, PlanFocus focus, IReadOnlyList<PlayerTask> legal)
    {
        // ① 暗影步收回 1/1 尤格。
        Minion small = me.BoardZone.FirstOrDefault(IsOneYogg);
        if (small != null && InHand(me, Shadowstep) != null && YoggReplayCost <= me.RemainingMana)
            return legal.FirstOrDefault(task => IsPlay(task, Shadowstep) && task.Target == small);
        // ② 8 费真身落地。
        IPlayable yogg = InHand(me, Yogg);
        if (yogg != null && yogg.Cost <= me.RemainingMana && yogg.Cost <= YoggReplayCost)
            return legal.FirstOrDefault(task => IsPlay(task, Yogg));
        // ③ 弃线闸：剩下的组合动作（裸打、连拍、死亡之影）对快攻让位。
        if (opp == OppKind.Aggro && OwnTurn(me) >= AggroDropTurn && EffectiveHealth(me) <= AggroDropHealth
            && InHand(me, Plunderer) == null && OnBoard(me, Plunderer) == null)
            return null;
        // ④ 10 费裸打。
        if (yogg != null && yogg.Cost <= me.RemainingMana && (OwnTurn(me) >= RawYoggFromTurn
            || focus == PlanFocus.BoardControl && OwnTurn(me) >= PlanYoggSaveTurn
            || InHand(me, Illusionist) == null && InHand(me, Shambler) == null))
            return legal.FirstOrDefault(task => IsPlay(task, Yogg));
        // ⑤ 蹒跚者→幻术师连拍。
        IPlayable illusionist = InHand(me, Illusionist);
        if (illusionist != null && InHand(me, Yogg) != null && OnlyYoggBeyond(me))
        {
            IPlayable shambler = InHand(me, Shambler);
            if (shambler != null && shambler.Cost + Math.Max(0, illusionist.Card.Cost - 1) <= me.RemainingMana)
                return legal.FirstOrDefault(task => IsPlay(task, Shambler));
            if (EnchantUp(me) && illusionist.Cost <= me.RemainingMana)
                return legal.FirstOrDefault(task => IsPlay(task, Illusionist));
        }
        // ⑥ 死亡之影（伺机待发 4→2 由下一个决定接上）。
        Minion yoggUp = OnBoard(me, Yogg);
        IPlayable shadow = InHand(me, Death);
        if (opp != OppKind.Aggro && yoggUp != null && shadow != null)
        {
            if (shadow.Cost <= me.RemainingMana)
            {
                Minion target = me.BoardZone.Where(minion => minion.Card.Id == Yogg)
                    .OrderByDescending(minion => minion.Health).ThenByDescending(minion => minion.AttackDamage).First();
                return legal.FirstOrDefault(task => IsPlay(task, Death) && task.Target == target);
            }
            if (InHand(me, Prep) != null && shadow.Card.Cost - 2 <= me.RemainingMana)
                return legal.FirstOrDefault(task => IsPlay(task, Prep));
        }
        return null;
    }

    // 手里除组合件（先拍的蹒跚者、幻术师自己）外的随从是不是恰好一只尤格：亡语的随机池是打出幻术师那一刻的
    // 手牌随从，蹒跚者那时候已经在场上；别的杂毛留在池里才是二选一赌命。
    private static bool OnlyYoggBeyond(Controller me) =>
        me.HandZone.Any(card => card.Card.Id == Yogg)
        && me.HandZone.Where(card => card.Card.Type == CardType.MINION && card.Card.Id is not (Illusionist or Shambler))
            .All(card => card.Card.Id == Yogg);

    // 蹒跚者的附魔还挂在身上没有（挂到下一个亡语随从打出为止，没有「本回合」限制——引擎口径）。
    private static bool EnchantUp(Controller me) =>
        me.AppliedEnchantments?.Any(enchantment => enchantment.Card.Id == ShambleEnchant) == true;

    // ---- 抽滤（阶段 3：连击牌链抽牌，指导 §2-3/§4 布局期） ----

    // 行骗（单卡最强过牌）> 挖掘宝藏 > 垂钓时光（探底，连击抽 1）> 异教地图（发现找组合件）> 鬼魅攻击
    // （只在连击开着时当抽牌打：没连击的 1 伤不是抽牌的理由）> 黑水弯刀的交易（重复刀或矿锄已装时换减费）。
    // 停手线按对手路分级（PlanFatigueHold）；快攻一路另有每回合限额（AggroDigPerTurn）——掉血期把整回合
    // 做成抽滤串是死法，限额把费用让给防守与站场，抽滤匀到多个回合里做。
    private PlayerTask Dig(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        if (DigCapped(me, opp)) return null;
        if (me.DeckZone.Count <= PlanFatigueHold(opp) || me.HandZone.Count >= HandCap) return null;
        foreach (string id in new[] { Swindle, Treasure, Fishing, Map })
        {
            PlayerTask play = legal.FirstOrDefault(task => IsPlay(task, id));
            if (play != null) return Counted(me, play);
        }
        if (me.IsComboActive)
        {
            Minion one = me.Opponent.BoardZone.FirstOrDefault(minion => minion.Health <= 1 && !minion.HasDivineShield);
            PlayerTask ghostly = one != null
                ? legal.FirstOrDefault(task => IsPlay(task, Ghostly) && task.Target == one)
                : legal.FirstOrDefault(task => IsPlay(task, Ghostly) && task.Target == me.Opponent.Hero);
            if (ghostly != null) return Counted(me, ghostly);
        }
        if (TradeWanted(me))
            return Counted(me, legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.TRADE_CARD
                && task.Source?.Card.Id == Cutlass));
        return null;
    }

    // 抽滤的每回合计数（限额的读点在 DigCapped）：换回合/换局清零。
    private bool DigCapped(Controller me, OppKind opp) => opp == OppKind.Aggro
        && ReferenceEquals(me.Game, _digGame) && _digOwn == OwnTurn(me) && _digCount >= AggroDigPerTurn;

    private PlayerTask Counted(Controller me, PlayerTask task)
    {
        if (!ReferenceEquals(me.Game, _digGame) || _digOwn != OwnTurn(me))
        {
            _digGame = me.Game;
            _digOwn = OwnTurn(me);
            _digCount = 0;
        }
        _digCount++;
        return task;
    }

    // 交易判据（指导决策点 7）：弯刀在手里有第二张，或矿锄已经装上——这时弯刀是冗余件，换一张+随机法术减 1 费。
    private static bool TradeWanted(Controller me) =>
        me.HandZone.Count(card => card.Card.Id == Cutlass) > 1 || me.Hero.Weapon?.Card.Id == Pick;

    // 币只在「正好差这一费」能兑现成出牌时垫（组合同窗、行骗/死亡之影落地）；白垫是把费用烧进空气。
    // 殒命暗影在手里时也一样：0 费币是它跟的第一个法术，跟掉等于把它变成第二张币（留个眼睛，不额外设闸）。
    private static bool CoinEnables(Controller me) =>
        me.HandZone.Any(card => card.Cost == me.RemainingMana + 1);

    // ---- 线以外的局面交给贪心，先拿走会弄坏线的动作 ----

    // 归因教训（防归因三死法）：贪心对出牌只按费用打分、完全不认目标——每条禁令都要想清楚「禁了之后这张牌
    // 去哪」，禁完手里必须还剩合法动作（剩不下就收结束回合）；这里没有对称分支（单一无条件清单），两边不漂移。
    private PlayerTask Fallback(Controller me, OppKind opp, PlanFocus focus, IReadOnlyList<PlayerTask> legal)
    {
        var allowed = new List<PlayerTask>(legal);
        // 组合件只由 Carry/Setup 决定：贪心会把幻术师裸下（亡语随机拉杂毛，指导错误 1）、蹒跚者单拍（错误 2）、
        // 尤格提前裸打（弃线闸管不到它）、死亡之影洗 1 费杂毛（错误 6，收益趋近于零）。
        allowed.RemoveAll(task => IsPlay(task, Yogg) || IsPlay(task, Illusionist) || IsPlay(task, Shambler) || IsPlay(task, Death));
        // 暗影步只许指向 1/1 尤格（Carry 的一跳）；联络人/蹒跚者被它收走全是亏账（错误 3）。禁完贪心还剩
        // 结束回合和其余出牌，没有「冻住不用」的死闸。
        allowed.RemoveAll(task => IsPlay(task, Shadowstep) && !IsOneYogg(task.Target as Minion));
        // 伺机待发只在 Carry 里配死亡之影（错误 7：给 1 费法术是净亏节奏）；殒命暗影永不主动打出——它的
        // 滞留形态自己跟第一个法术变形（HandEntryTask 在进手时挂形态），打出本体等于把 0 费牌扔进无底洞。
        allowed.RemoveAll(task => IsPlay(task, Prep) || IsPlay(task, Demise));
        // 自伤闸：伤害法术/连击点杀不许指自己的脸和自己的随从（贪心不认目标）。
        allowed.RemoveAll(task => (IsPlay(task, Ghostly) || IsPlay(task, Deafen) || IsPlay(task, Plunderer))
            && (task.Target == me.Hero || task.Target is Minion own && own.Controller == me));
        // 解件的 ≥2 攻下限（PlanRemovalAtk）同样管贪手：致聋术/掠夺者不许点 1 攻杂毛（浪费形态）。
        allowed.RemoveAll(task => (IsPlay(task, Deafen) || IsPlay(task, Plunderer))
            && task.Target is Minion chaff && chaff.AttackDamage < PlanRemovalAtk);
        // 场面压制重心下鬼魅不收 1 攻杂毛（同 Defend 的 PlanGhostlyAtk——留给场面交换）。
        if (focus == PlanFocus.BoardControl)
            allowed.RemoveAll(task => IsPlay(task, Ghostly) && task.Target is Minion weak && weak.AttackDamage < PlanGhostlyAtk);
        // 抽滤限额也扣住贪手里的抽滤件（贪心按费用打分，不认限额——不扣它就把限额绕过去了）。
        if (DigCapped(me, opp))
            allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD
                && task.Source?.Card.Id is Swindle or Treasure or Fishing or Map);
        // 伪造幸运币只在能补上「正好差一费」的牌时垫；黑水弯刀的交易只在冗余刀/矿锄已装时走（1 费是实价）。
        allowed.RemoveAll(task => (IsPlay(task, FakeCoin) || IsPlay(task, Coin)) && !CoinEnables(me));
        allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.TRADE_CARD && !TradeWanted(me));
        // 武器不换：装了新刀=白拆旧耐久（矿锄换弯刀那一次走 Setup 的换装闸）。
        if (me.Hero.Weapon != null)
            allowed.RemoveAll(task => IsPlay(task, Cutlass));
        // 尤格的激活只由技能机决定：线不点的时候，贪心不能替它点（贪心给这类动作 9 分，比结束回合高）。
        allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD);
        // 眼线的战吼必变形：手里没有可变的冗余牌时不下（变形会把尤格/幻术师变成币）。
        allowed.RemoveAll(task => IsPlay(task, Agent) && !TransformFuel(me));
        if (allowed.Count == 0) allowed.Add(legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.END_TURN) ?? legal[0]);
        return _fallback.Choose(me.Game, me, allowed);
    }

    // ---- 小工具 ----

    private static int Cost(IPlayable entity) => entity?.Card.Cost ?? 0;

    private static bool IsPlay(PlayerTask task, string id) => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Card.Id == id;
}
