using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// 野猪术 v2 的线策略（牌表 db69f7397791，策略 kind 名 line-boarlock-v2；注册行在 Policies.cs/Sampling.cs）：
/// 照打法指导（private/train-run/expert-lines/guide-boarlock.md）第 8 节的八条改写分支打——对快攻防守开局、
/// 对高新术焊装弃手清场、对组合技竞速、显式计数器（野猪死亡数与恩佐斯当前费用）、资源规划、弃牌安全、
/// 62k 局留牌先验；对奇迹贼/德不加分支（两边数据一致，走默认路径）。
/// 取胜线：凑满 10 只己方艾尔文野猪死亡装 15/3 锯齿符文剑，三刀 45 伤斩杀（指导第 2 节）。
/// 三处引擎口径按引擎语义写（写线必核，guide 第 8 节末）：恩佐斯 BE_017 是激活型——四个技能里「召唤」是发现一只
/// 5+ 费亡语随从落在身旁（引擎 Sets/BE/NzothDreamsEnd.cs，非零售的全体亡语复活）；野猪阈值 10（零售 7，
/// 引擎 Sets/League/SW_075.cs）；末日仪式的「5+ 随从」按结算时场面数、含被消灭那只（引擎
/// Sets/League/Story_09_RitualofDoom.cs，登记 ID 是 CS3_002——不是文件名那个 Story_09_RitualofDoom，v1 线的
/// 常量写错了那个 ID，所以它的仪式分支从不匹配）。
/// 它在模拟器里，不在引擎里：点名卡牌 ID 是它的本职，引擎一行不动。
/// <para>线是看局面判断下一步的：网络走岔一步之后的局面，老师照样标得出答案。</para>
/// <para>阶段（写进样本的 phase，训练按它加权、分阶段报吻合率）：
/// 1 换牌，2 普通出牌（交给贪心），3 抽滤（咒怨之墓/液力压裂/燃料/古尔丹之手/窟穴/芬利和它们的发现、弃牌挑选），
/// 4 快攻防守（亵渎/多米诺/绵羊清铺板、血线压力回血），5 处刑（黑暗契约/末日仪式点己方野猪与统领），
/// 6 恩佐斯循环（激活与四技能的目标），7 站场（恩佐斯 ≤9 费或当回合付得起就下、统领弃过随从才下、魔眼/绵羊/野猪），
/// 8 清场组合（焊装弃手、多米诺点杀、强力裁决拖大回合），9 剑已装（清路再走脸）。</para>
/// <para>每局的统计（<see cref="Watch"/> 写的 8 个数）：0 恩佐斯上场的回合（0=没下），1 第一次激活的回合（0=没激活），
/// 2 激活次数，3 剑装上的回合（0=没装），4 己方野猪死亡的峰值（=死亡数），5 本局弃掉过的随从数峰值，
/// 6 恩佐斯被弃掉过（0/1——只有焊装在统领当得上回收口时才许把它送进弃牌池，统计里留眼睛），7 焊装打过的次数。</para>
/// </summary>
public sealed class BoarlockLinePolicyV2 : IJudging
{
    public const int PhaseMulligan = 1, PhaseOrdinary = 2, PhaseDig = 3, PhaseDefend = 4, PhaseKill = 5,
        PhaseLoop = 6, PhaseSetup = 7, PhaseCombo = 8, PhaseFinish = 9;

    private const string Nzoth = "BE_017", Call = "BE_017t3", Mastery = "BE_017t4", Army = "BE_017t5", Domain = "BE_017t6";
    private const string Boar = "SW_075", Sword = "SW_075t", Sheep = "GVG_076", Dinomancer = "UNG_830", Wavefinder = "CATA_490";
    private const string DarkPact = "LOOT_017", Ritual = "CS3_002", Tomb = "TLC_451", Fracking = "WW_092", Fuel = "WW_441",
        Hand = "BT_300", Cave = "WON_103", Defile = "ICC_041", Domino = "MIS_027", Sentence = "CAP_404",
        Claw = "END_016", Welding = "TTN_463", Finley = "TSC_908", Coin = "GAME_005";

    private static readonly string[] Abilities = { Call, Army, Domain, Mastery };

    /// <summary>野猪亡语装剑的死亡数：引擎口径是 10（零售 7——节奏换算按 10，引擎 Sets/League/SW_075.cs）。</summary>
    public const int SwordDeaths = 10;
    /// <summary>恩佐斯下的费用线（指导分支 5：≤9 费才值得下）——它的费用=15−本局召唤过的亡语随从数；
    /// 当回合付得起时这条线放行（死数少时费用停在 10-15，只等 9 费会把整局等死）。</summary>
    public const int NzothMaxCost = 9;
    /// <summary>血线压力线：有效血低于它时黑暗契约优先回血（指导分支 1），对快攻的活命额度。</summary>
    public const int HealHold = 15, SafeHealth = 15, SafeThreat = 6;
    /// <summary>末日仪式送恶魔的场面线：结算时场面（含被消灭那只）≥5 才召唤 5/5 恶魔（引擎口径，卡文件注）。</summary>
    public const int RitualBoard = 5;
    /// <summary>焊装/多米诺肯花法力的对面场面线：铺板投资 ≥3 只才清（指导分支 2）。</summary>
    public const int ClearBoard = 3, DominoBoard = 3;
    /// <summary>抽滤停手线：牌库剩这么多张不再抽（疲劳）、手牌到上限不再抽（溢出烧牌）。</summary>
    public const int FatigueHold = 2, HandCap = 10;
    /// <summary>魔眼秘术师战吼可弃的牌次序上限：次序号低于它才肯弃（野猪无统领 90、恩佐斯 100，永远不可弃）。</summary>
    public const int WavefinderThrowCutoff = 60;
    /// <summary>恩佐斯循环的轮数上限（v1 实证过的口径）：野猪一只都没死过时出不了剑，只当清场用、每回合至多 2 轮；
    /// 死过野猪后按这一回合操纵打在绵羊上的次数算，上限放宽。</summary>
    public const int FreeCyclesATurn = 2, MaxSheepCyclesATurn = 30;

    private readonly IPolicy _fallback;
    private Game _game;
    private int _turn = -1, _sheep;
    public string Name => "line-boarlock-v2";

    public BoarlockLinePolicyV2(IPolicy fallback) => _fallback = fallback;

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) => Judge(game, player, legal).Task;

    /// <summary>最近一次判的结果。录音策略拿它当答案：老师自己打的局面，答案就是它刚才那一步，不重判一遍。</summary>
    public (PlayerTask Task, int Phase) Last { get; private set; }

    public (PlayerTask Task, int Phase) Judge(Game game, Controller me, IReadOnlyList<PlayerTask> legal) => Last = Decide(game, me, legal);

    private (PlayerTask Task, int Phase) Decide(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (!ReferenceEquals(game, _game) || game.Turn != _turn) { _game = game; _turn = game.Turn; _sheep = 0; }
        if (me.Choice?.ChoiceType == ChoiceType.MULLIGAN)
            return (KeepCards(me, legal), PhaseMulligan);
        PlayerTask task = Finish(me, legal);
        if (task != null) return (task, PhaseFinish);
        task = OldGod(game, me, legal);
        if (task != null) return (task, PhaseLoop);
        if (legal.Count != 0 && legal.All(option => option is ChooseTask))
            return Pick(game, me, legal);
        OppKind opp = OpponentKind(me);
        task = Defend(me, opp, legal);
        if (task != null) return (task, PhaseDefend);
        task = Kill(me, opp, legal);
        if (task != null) return (task, PhaseKill);
        task = Setup(me, opp, legal);
        if (task != null) return (task, PhaseSetup);
        task = Combo(me, opp, legal);
        if (task != null) return (task, PhaseCombo);
        task = Dig(me, legal);
        if (task != null) return (task, PhaseDig);
        return (Fallback(game, me, legal), PhaseOrdinary);
    }

    /// <summary>每个决定之后记一次，记到这一局的统计里（各下标是什么见类注释）。</summary>
    public void Watch(Game game, Controller me, PlayerTask task, int[] stats)
    {
        if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Card.Id == Nzoth && stats[0] == 0)
            stats[0] = game.Turn;
        if (task.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD && task.Source?.Card.Id == Nzoth)
        {
            stats[2]++;
            if (stats[1] == 0) stats[1] = game.Turn;
        }
        if (stats[3] == 0 && me.Hero.Weapon?.Card.Id == Sword) stats[3] = game.Turn;
        stats[4] = Math.Max(stats[4], BoarDeaths(me));
        stats[5] = Math.Max(stats[5], DiscardedMinions(me));
        if (Discarded(me, Nzoth)) stats[6] = 1;
        if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Card.Id == Welding) stats[7]++;
    }

    // ---- 对手分类与换牌 ----

    /// <summary>前期场攻优先防守，公开证据足够时按候选牌表的费用曲线调整策略，其他局面采用职业先验。</summary>
    internal static OppKind OpponentKind(Controller me)
    {
        var them = me.Opponent;
        if (OwnTurn(me) <= 6 && them.BoardZone.Count >= 2 && them.BoardZone.Sum(minion => minion.AttackDamage) >= 4)
            return OppKind.Aggro;
        var candidates = Archetypes.ForClass(them.Hero.Card.Class);
        OppKind prior = ClassToKind(them.HeroClass);
        if (candidates.Count == 0) return prior;
        var seen = Archetypes.PublicIds(them);
        if (seen.Count < 2) return prior;
        var belief = Archetypes.Belief(candidates, seen);
        int best = Array.IndexOf(belief, belief.Max());
        var candidate = candidates[best];
        // 一张衍生牌或同一张牌的多次出现都不足以决定整局的打法。
        if (belief[best] < 0.7 || seen.Distinct().Count(candidate.Contains) < 2) return prior;
        return CurveKind(candidate.Profile, prior);
    }

    /// <summary>以牌表费用曲线估计打法，无法判断时沿用对局先验。</summary>
    internal static OppKind CurveKind(short[] p, OppKind prior)
    {
        if (p[0] == 0) return prior;
        int cheapMinions = p[8] + p[9], expensive = p[13] + p[14] + p[20] + p[21];
        if (cheapMinions * 3 >= p[0] && expensive * 6 < p[0]) return OppKind.Aggro;
        if (expensive * 5 >= p[0]) return OppKind.Control;
        if (p[3] * 2 >= p[0] && (p[15] + p[16]) * 4 >= p[0]) return OppKind.Combo;
        if ((p[10] + p[11] + p[12]) * 3 >= p[0]) return OppKind.Midrange;
        return prior;
    }

    internal enum OppKind { Aggro, Control, Combo, Midrange }

    private static OppKind ClassToKind(CardClass heroClass) => heroClass switch
    {
        CardClass.WARRIOR or CardClass.HUNTER or CardClass.DEMONHUNTER => OppKind.Aggro,
        CardClass.MAGE or CardClass.ROGUE or CardClass.DRUID => OppKind.Combo,
        _ => OppKind.Control,
    };

    // 换牌留牌表（指导第 3 节 hsmonk 62k 局先验，分支 7）：一律留——绵羊 90%、野猪 88%、液力压裂 85%、咒怨之墓 81%、
    // 恩佐斯 73%、魔眼 61%；一律扔——芬利 14%、黑暗契约 13%、仪式 15%、燃料 18%、统领 28%、强力裁决 26%。
    // 快攻加留亵渎/多米诺（点杀链）和黑暗契约（回血）；组合技加留强力裁决（碎连招节奏）；控制加留统领/燃料/古尔丹之手/窟穴
    // （XL 对局要点——真人统领 keep 26% 但 XL 局它是核心）。
    public static bool Keeps(string id, CardClass opponent)
    {
        switch (ClassToKind(opponent))
        {
            case OppKind.Aggro:
                return id is Sheep or Boar or Fracking or Tomb or Nzoth or Wavefinder or Coin
                    || id is Defile or Domino or DarkPact;
            case OppKind.Combo:
                return id is Sheep or Boar or Fracking or Tomb or Nzoth or Wavefinder or Coin || id is Sentence;
            default:
                return id is Sheep or Boar or Fracking or Tomb or Nzoth or Wavefinder or Coin
                    || id is Dinomancer or Fuel or Hand or Cave;
        }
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

    // 挂着的选择里每一个选项和它指的是哪张牌（咒怨之墓的发现、窟穴的弃牌、恩佐斯召唤的发现、多米诺的方向）。
    private static List<Option> Options(Game game, IReadOnlyList<PlayerTask> legal)
    {
        var options = new List<Option>();
        foreach (PlayerTask task in legal)
            if (task is ChooseTask pick && pick.Choices.Count != 0 && game.IdEntityDic.TryGetValue(pick.Choices[0], out IPlayable entity))
                options.Add(new Option(task, entity));
        return options;
    }

    // 引出这个选择的那张牌（窟穴、咒怨之墓、恩佐斯的技能、多米诺）；不知道是 null。
    private static string Asking(Game game, Controller me)
    {
        int id = Runner.Pending(game)?.SourceId ?? me.Choice?.SourceId ?? 0;
        return id != 0 && game.IdEntityDic.TryGetValue(id, out IPlayable asking) ? asking.Card.Id : null;
    }

    /// <summary>按 SW_075 的死亡事实统计己方死亡次数，排除弃牌、爆牌等直接进墓地的实体。</summary>
    internal static int BoarDeaths(Controller me)
    {
        int dbfId = Cards.FromId(Boar).AssetId;
        return me.Game.HistoryFacts.Query.Deaths()
            .Count(death => death.ControllerId == me.Id && death.DefinitionKnown && death.DbfId == dbfId);
    }

    /// <summary>距装剑还差几死。装剑的判定权在引擎（亡语自己查历史），线只拿它排优先级。</summary>
    internal static int DeathsLeft(Controller me) => SwordDeaths - BoarDeaths(me);

    // 本局弃掉过的随从数（恐龙统领的亡语从这个池子里捞，魔眼/窟穴的弃牌口在喂它）。
    private static int DiscardedMinions(Controller me) =>
        me.DiscardedEntities.Count(entityId => me.Game.IdEntityDic.TryGetValue(entityId, out IPlayable card) && card.Card.Type == CardType.MINION);

    // ---- 恩佐斯循环（阶段 6） ----

    // 恩佐斯在场：先激活它，技能和目标照下面的次序选。机器照 v1 线实证过的次序（league-boarlock-line proof 钉过八轮到剑），
    // v2 的差别只在入口：恩佐斯从手里按 ≤9 费（或当回合付得起）正着下（Setup），不先弃掉它。装剑以后只为「召唤」
    // 「领域」激活（各一次），不再转——出剑之后死亡数到顶，循环只剩铺场价值；召唤/领域都用尽时接大军（只补尸体），
    // 只剩操纵也不接（操纵重复触发的是自己人的亡语，剑局被它炸输过；下面的激活跳闸已不让这种激活发生，这里兜的是多本体）。
    private PlayerTask OldGod(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (OnBoard(me, Nzoth) == null) return null;
        List<Option> options = Options(game, legal);
        bool abilities = options.Count != 0 && options.All(option => Abilities.Contains(option.Id));
        bool armed = me.Hero.Weapon?.Card.Id == Sword;
        bool cycle = !armed && _sheep < (BoarDeaths(me) > 0 ? MaxSheepCyclesATurn : FreeCyclesATurn);
        if (abilities)
        {
            bool Has(string ability) => options.Any(option => option.Id == ability);
            bool sheepUp = OnBoard(me, Sheep) != null, dinoUp = OnBoard(me, Dinomancer) != null, dinoDead = InGraveyard(me, Dinomancer);
            string plan = armed ? Has(Call) ? Call : Has(Domain) ? Domain : Has(Army) ? Army : null
                : cycle && Has(Mastery) && sheepUp ? Mastery
                : cycle && Has(Army) && dinoDead ? Army
                : Has(Call) ? Call
                : Has(Domain) ? Domain
                : cycle && Has(Mastery) && dinoUp ? Mastery
                : Has(Army) && dinoDead ? Army
                : options[0].Id;
            if (plan == null) return null;   // 挂着的发现必须有人答：流到 Pick，答剩下那一个（没有第二条路，不算死闸）。
            return options.First(option => option.Id == plan).Task;
        }
        string asking = Asking(game, me);
        if (asking == Mastery || asking == Domain || asking == Nzoth)
        {
            // 操纵打亡语最值钱的（绵羊第一，恐龙统领其次）；领域给野猪、再给最弱的，绵羊放最后（它留给操纵）。
            bool mastery = asking == Mastery || asking == Nzoth && options.All(option => option.Entity is Minion minion && minion.HasDeathrattle);
            Option best = mastery
                ? options.OrderByDescending(option => option.Id == Sheep ? 3 : option.Id == Dinomancer ? 2 : 0).ThenByDescending(option => Cost(option.Entity)).FirstOrDefault()
                : options.OrderByDescending(option => option.Id == Boar ? 1 : 0).ThenBy(option => Cost(option.Entity)).FirstOrDefault();
            if (best.Task != null)
            {
                if (mastery && best.Id == Sheep) _sheep++;
                return best.Task;
            }
        }
        // 激活：几个恩佐斯都能激活时，挑没用的技能最多的那个。只用得上的才激活：召唤、领域没用完，或者还能转的时候大军、操纵没用完。
        PlayerTask activate = null;
        int mostLeft = -1;
        foreach (PlayerTask task in legal)
        {
            if (task.PlayerTaskType != PlayerTaskType.ACTIVATE_OLD_GOD || task.Source is not Minion god || god.Card.Id != Nzoth) continue;
            int used = OldGodRules.UsedAbilities(god);     // 四位里依次是召唤、大军、领域、操纵（OldGodRules.Catalog 的次序）
            if ((used & 5) == 5 && (!cycle || (used & 10) == 10)) continue;
            int left = Abilities.Length - System.Numerics.BitOperations.PopCount((uint)used);
            if (left > mostLeft) { mostLeft = left; activate = task; }
        }
        return activate;
    }

    // ---- 挂起选择的挑选（阶段 3/6/8 的续接） ----

    // 不是恩佐斯技能的选择：弃牌口（窟穴）按弃牌次序；发现（咒怨之墓/液力压裂）按「现在多想要哪张」；
    // 恩佐斯「召唤」的发现按同一张想要表（恐龙统领最想被发现——它的亡语捞回弃掉的野猪）。
    private static (PlayerTask, int) Pick(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        List<Option> options = Options(game, legal);
        if (options.Count == 0) return (legal[0], PhaseOrdinary);
        string asking = Asking(game, me);
        if (asking == Domino)
        {
            // 多米诺的方向选择：沿敌随从更弱的一侧连（低血先死，链上伤害递增；没有敌人就随便走）。
            Option dir = options
                .OrderByDescending(option => option.Entity is Minion enemy && enemy.Controller != me ? 1 : 0)
                .ThenBy(option => option.Entity is Minion minion ? minion.Health : 99)
                .First();
            return (dir.Task, PhaseCombo);
        }
        int phase = asking == Call || asking == Army || asking == Domain || asking == Mastery ? PhaseLoop : PhaseDig;
        if (asking == Cave || options.All(option => option.Entity.Zone == me.HandZone))
            return (options.OrderBy(option => ThrowFirst(me, option.Id)).First().Task, phase);
        // 液力压裂的销毁拣选：三选一抽上来，另外两张当场烧掉——offer 里有野猪/统领/恩佐斯/仪式/黑暗契约就必救
        // Wanted 最高的那张（选中=抽上来=免销毁；Wanted 表只答「想要哪张」不答「另外两张会死」，一把压裂把
        // 恩佐斯+亵渎双双烧掉过；处刑器也在烧——仪式和契约是死亡数轨道本体，烧一张少一刀）。
        if (asking == Fracking)
        {
            Option rescue = options.Where(option => option.Id is Boar or Dinomancer or Nzoth or Ritual or DarkPact)
                .OrderByDescending(option => Wanted(me, option.Id)).FirstOrDefault();
            if (rescue.Task != null) return (rescue.Task, phase);
        }
        // 咒怨之墓的发现是回合法力的临时复制，回合末没打就蒸发——只挑当前打得出的（T1 只有 1 费挑 2 费绵羊、
        // 挑 4 费焊装的复制都直接蒸发，发现全浪费）；一张都打不出时维持原样。选项实体带的是实时费用（恩佐斯降价也在内）。
        IEnumerable<Option> candidates = options;
        if (asking == Tomb)
        {
            List<Option> castable = options.Where(option => option.Entity.Cost <= me.RemainingMana).ToList();
            if (castable.Count != 0) candidates = castable;
        }
        return (candidates.OrderByDescending(option => Wanted(me, option.Id)).ThenBy(option => Cost(option.Entity)).First().Task, phase);
    }

    // 要弃牌时的次序，数字小的先弃（指导分支 6：主动弃牌优先锅炉燃料/古尔丹之手——弃了还赚牌；绝不弃恩佐斯；
    // 恐龙统领够近（在场或在手）时野猪可弃——弃了等于先寄存，统领一下场亡语把它们捞回来，10 死乘法器只此一条路）。
    // 对快攻把裁决/亵渎压到仪式之后——魔眼/窟穴的弃牌口不得把它们抢在仪式前扔掉。
    private static int ThrowFirst(Controller me, string id)
    {
        bool dinoNear = DinoNear(me);
        if (id == Fuel) return 0;
        if (id == Hand) return 1;
        if (id == Boar && dinoNear) return 2;
        if (id == Coin) return 3;
        if (id == Sentence || id == Defile) return OpponentKind(me) == OppKind.Aggro ? 8 : 4;
        if (id == Ritual) return 5;
        if (id == Finley) return 6;
        if (id == Tomb) return 7;
        if (id == Fracking) return 8;
        if (id == Domino) return 9;
        if (id == DarkPact) return 10;
        if (id == Claw || id == Welding) return 11;
        if (id == Cave) return 12;
        if (id == Wavefinder) return 13;
        if (id == Sheep) return 20;
        if (id == Dinomancer) return 21;
        if (id == Boar) return 90;   // 统领不在场也不在手：野猪不弃（弃了捞不回）。
        if (id == Nzoth) return 100;
        return 15;
    }

    // 现在多想要哪张（咒怨之墓/液力压裂的发现、恩佐斯「召唤」的发现）：野猪永远第一——牌库里的每一只野猪都是一次死亡配额；
    // 恐龙统领其次（恩佐斯的召唤只发现 5+ 费亡语随从，它是最想被发现的那个）。
    private static int Wanted(Controller me, string id)
    {
        switch (id)
        {
            case Boar: return 100;
            case Dinomancer: return 95;
            case Nzoth: return DeathsLeft(me) <= 4 ? 90 : 40;   // 差的死数少时提前拿恩佐斯养费用
            case Hand: return 70;                                // 弃掉/打出都抽 3
            case Fuel: return 60;                                // 弃掉/打出都抽 2
            case Tomb: return 55;
            case Sheep: return 50;
            case DarkPact: return 45;
            case Wavefinder: return 40;
            case Cave: return 38;
            case Welding: return 36;
            default: return Cards.FromId(id)?.Cost ?? 0;
        }
    }

    // ---- 剑已装（阶段 9：清路再走脸） ----

    // 剑 15/3，每刀都要值 15（指导第 5 节）：走脸够斩就一刀走脸；不够就先砍最大的威胁（15 攻秒任何随从），
    // 没有威胁再走脸。耐久只剩一刀时同理——清掉最大的怪比赌脸稳。
    private static PlayerTask Finish(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (me.Hero.Weapon?.Card.Id != Sword) return null;
        Controller foe = me.Opponent;
        if (me.Hero.Weapon.AttackDamage >= foe.Hero.Health + foe.Hero.Armor)
            return legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target == foe.Hero);
        Minion threat = foe.BoardZone.Where(minion => minion.AttackDamage >= 3)
            .OrderByDescending(minion => minion.AttackDamage).FirstOrDefault();
        if (threat != null)
            return legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target == threat);
        return legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target == foe.Hero);
    }

    // ---- 快攻防守（阶段 4：活命第一，指导分支 1） ----

    // 对快攻的防守出口，排在处刑之前（老师线对海盗战 15% 就是拿连招逻辑打快攻局——真人绵羊 keep 90% 说明赢法是清场活到 T6）。
    // 亵渎/多米诺清 1 血铺板、绵羊下场等对面碰、血线压力时黑暗契约回血优先于凑死数；连招件的下场在 Setup 里各有自己的闸。
    private static PlayerTask Defend(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        // 中速对局只在场攻越过安全线时提前防守，低压时仍可保留组合件。
        if (opp != OppKind.Aggro && !(opp == OppKind.Midrange &&
            me.Opponent.BoardZone.Sum(minion => minion.AttackDamage) > SafeThreat)) return null;
        Controller foe = me.Opponent;
        List<Minion> ones = foe.BoardZone.Where(minion => minion.Health <= 1 && !minion.HasDivineShield).ToList();
        if (ones.Count >= 2)
        {
            // 亵渎：全场 1 伤、有死则重释——对 1 血海盗大军是整板清（指导：对面场面 ≥2 只 1 血→绵羊/亵渎清）。
            PlayerTask defile = legal.FirstOrDefault(task => IsPlay(task, Defile));
            if (defile != null) return defile;
            PlayerTask domino = DominoOnLowest(me, legal, 1);
            if (domino != null) return domino;
            // 绵羊下场：1/1 的身体站着，对面一碰就炸全场 2 伤（指导：有自爆绵羊→T2 打）。
            PlayerTask sheep = legal.FirstOrDefault(task => IsPlay(task, Sheep));
            if (sheep != null) return sheep;
        }
        // 单只 3+ 攻的 1 血威胁（船载火炮这类站场输出点）不满足「铺板 ≥2」的清场闸——多米诺点掉它，拖着不管
        // 就是每回合稳定的 3+ 输血（一把对局里火炮白站了 4 个回合没人管）。
        if (ones.Any(minion => minion.AttackDamage >= 3))
        {
            PlayerTask domino = DominoOnLowest(me, legal, 1);
            if (domino != null) return domino;
        }
        // 血线压力：有效血 <15 且黑暗契约在手→回血优先于凑死数（对快攻它是第二张「绵羊」）。
        if (EffectiveHealth(me) < HealHold)
        {
            Minion target = HealTarget(me);
            if (target != null)
                return legal.FirstOrDefault(task => IsPlay(task, DarkPact) && task.Target == target);
        }
        return null;
    }

    // 回血目标：野猪第一（死 +1 兼回血），其次绵羊（死了炸全场），再挑最弱的自己人——恩佐斯不在候选里
    //（黑暗契约处死目标：残血的恩佐斯克隆被这一发点掉=亲手拆了循环，处刑闸残余的漏点全来自这条）。
    private static Minion HealTarget(Controller me)
    {
        Minion boar = OnBoard(me, Boar);
        if (boar != null) return boar;
        Minion sheep = OnBoard(me, Sheep);
        if (sheep != null) return sheep;
        return me.BoardZone.Where(minion => minion.Card.Id != Nzoth)
            .OrderBy(minion => minion.AttackDamage + minion.Health).FirstOrDefault();
    }

    // ---- 处刑（阶段 5：死亡数是唯一取胜线，每只野猪的死都要发生在处刑器轨道上） ----

    // 黑暗契约点野猪（死 +1 兼回 8 血，指导：有黑暗契约+野猪同在→点掉）；末日仪式是 0 费处刑器——场面 5+（含被消灭
    // 那只）送 5/5 恶魔，差 2 死以内不再等场面；恐龙统领在场且弃牌池里有随从可捞时点死它（亡语捞回——池里有野猪就
    // +1 死，没有也把统领喂给大军做尸体），恩佐斯在场时无条件点死（v1 的「当回合下、当回合死」口径：旧谓词
    // Discarded(Boar) 恒假，是死分支）。
    private static PlayerTask Kill(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        int deaths = BoarDeaths(me);
        if (deaths >= SwordDeaths) return null;   // 剑已到手：不再凑死数
        Minion boar = OnBoard(me, Boar);
        if (boar != null)
        {
            PlayerTask pact = legal.FirstOrDefault(task => IsPlay(task, DarkPact) && task.Target == boar);
            if (pact != null) return pact;
            if (me.BoardZone.MinionCount >= RitualBoard || deaths >= SwordDeaths - 2)
            {
                PlayerTask ritual = legal.FirstOrDefault(task => IsPlay(task, Ritual) && task.Target == boar);
                if (ritual != null) return ritual;
            }
        }
        Minion dino = OnBoard(me, Dinomancer);
        if (dino != null && (DiscardedMinions(me) >= 1 || OnBoard(me, Nzoth) != null))
            return legal.FirstOrDefault(task => IsPlay(task, Ritual) && task.Target == dino)
                ?? legal.FirstOrDefault(task => IsPlay(task, DarkPact) && task.Target == dino);
        return null;
    }

    // ---- 站场（阶段 7：资源规划，指导分支 4/5） ----

    // 恩佐斯 ≤9 费下，或当回合付得起也下（费用=15−亡语召唤数，死数少时停在 10-15——只认 9 费的闸等不到头，
    // 整局就死在等上；出牌任务只在付得起时合法，第二支是把这条口子说破）。对快攻还要活命有把握；
    // 恐龙统领只在弃过随从后下（空转上场是 5 费白板——指导错误 5）；魔眼秘术师 3/6 嘲讽+战吼弃一张（弃牌方向挑抽牌件）；
    // 绵羊/野猪是身体兼亡语件，有法力就下。
    private static PlayerTask Setup(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        PlayerTask nzoth = legal.FirstOrDefault(task => IsPlay(task, Nzoth));
        if (nzoth != null && (InHand(me, Nzoth).Cost <= NzothMaxCost || InHand(me, Nzoth).Cost <= me.RemainingMana)
            && (opp != OppKind.Aggro || EffectiveHealth(me) >= SafeHealth && me.Opponent.BoardZone.Sum(minion => minion.AttackDamage) <= SafeThreat))
            return nzoth;
        PlayerTask dino = legal.FirstOrDefault(task => IsPlay(task, Dinomancer));
        if (dino != null && DiscardedMinions(me) >= 1) return dino;
        PlayerTask wavefinder = WavefinderPlay(me, legal);
        if (wavefinder != null) return wavefinder;
        PlayerTask sheep = legal.FirstOrDefault(task => IsPlay(task, Sheep));
        if (sheep != null) return sheep;
        PlayerTask boar = legal.FirstOrDefault(task => IsPlay(task, Boar));
        if (boar != null) return boar;
        return null;
    }

    // 魔眼秘术师的战吼弃牌方向：按弃牌次序挑（燃料/古尔丹之手在前），且目标不得是 <c>UnsafeDiscardTarget</c> 的禁弃牌
    //（恩佐斯、统领不在场/不在手时的野猪、对快攻的清场件）——Setup 这一层就跳过，别让带禁弃目标的战吼漏出去。
    private static PlayerTask WavefinderPlay(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        bool dinoNear = DinoNear(me);
        return legal.Where(task => IsPlay(task, Wavefinder)
                && ThrowFirst(me, task.ActionTarget?.Card.Id) < WavefinderThrowCutoff
                && !UnsafeDiscardTarget(me, task.ActionTarget?.Card.Id, dinoNear))
            .OrderBy(task => ThrowFirst(me, task.ActionTarget?.Card.Id))
            .FirstOrDefault();
    }

    // ---- 清场组合（阶段 8：对高新术/胀场与组合技，指导分支 2/3） ----

    // 焊装弃手清场：手里顶价是古尔丹之手时=弃 6 费手→全场 6 伤+抽 3（弃牌触发），一回合把对面的场面投资换掉；
    // 多米诺从最脆的随从点开（链上伤害递增）；强力裁决在对面大回合前 +2 费——不是当 2 费丢出去（指导第 5 节）。
    private static PlayerTask Combo(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        if (opp == OppKind.Aggro) return null;
        Controller foe = me.Opponent;
        PlayerTask welding = legal.FirstOrDefault(task => IsPlay(task, Welding));
        // 统领当得上回收口（在场，或在手且这回合点得起）时焊装放行——被弃掉的恩佐斯是随从，进弃牌池统领能捞回
        //（v1 全循环即建于此）；顶价不安全的闸曾把这条清场一大半关在门外。
        if (welding != null && (TopCostSafe(me) || DinoUsable(me)) && foe.BoardZone.Count >= ClearBoard)
            return welding;
        if (foe.BoardZone.Count >= DominoBoard)
        {
            PlayerTask domino = DominoOnLowest(me, legal, 2);
            if (domino != null) return domino;
        }
        PlayerTask sentence = legal.FirstOrDefault(task => IsPlay(task, Sentence));
        if (sentence != null && OwnTurn(me) >= 6 && (foe.HandZone.Count >= 6 || foe.BoardZone.Count >= 4))
            return sentence;
        return null;
    }

    // 多米诺的目标：血 ≥minHealth、没圣盾的最脆随从（1 血的留给亵渎——2 点打 1 血是浪费）。
    private static PlayerTask DominoOnLowest(Controller me, IReadOnlyList<PlayerTask> legal, int minHealth)
    {
        Minion target = me.Opponent.BoardZone.Where(minion => minion.Health >= minHealth && !minion.HasDivineShield)
            .OrderBy(minion => minion.Health).ThenByDescending(minion => minion.AttackDamage)
            .FirstOrDefault();
        return target == null ? null : legal.FirstOrDefault(task => IsPlay(task, Domino) && task.Target == target);
    }

    // ---- 抽滤（阶段 3：抽滤优先于站场，指导分支 3/5） ----

    // 咒怨之墓 0 费每回合必打（对组合技的竞速线：把死亡配额从牌库里捞出来）；液力压裂牌库厚（≥10）才开——
    // 它烧掉另外两张，牌库薄了就是纯损耗（关键件被整把烧掉过、也抽到过 deck=0 疲劳死）；
    // 燃料/古尔丹之手打出抽 2/抽 3；窟穴弃 1 抽 2（弃到燃料=弃 1 抽 4）；芬利只在手牌枯竭且恩佐斯不在手时换牌库底
    // （别把降价中的恩佐斯埋回去）。
    private static PlayerTask Dig(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (me.DeckZone.Count <= FatigueHold || me.HandZone.Count >= HandCap) return null;
        PlayerTask tomb = legal.FirstOrDefault(task => IsPlay(task, Tomb));
        if (tomb != null) return tomb;
        PlayerTask fracking = legal.FirstOrDefault(task => IsPlay(task, Fracking));
        if (fracking != null && me.DeckZone.Count >= 10) return fracking;
        PlayerTask fuel = legal.FirstOrDefault(task => IsPlay(task, Fuel));
        if (fuel != null) return fuel;
        PlayerTask hand = legal.FirstOrDefault(task => IsPlay(task, Hand));
        if (hand != null && me.HandZone.Count <= HandCap - 3) return hand;
        PlayerTask cave = legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.ACTIVATE_LOCATION && task.Source?.Card.Id == Cave);
        if (cave != null && me.HandZone.Count >= 3) return cave;
        PlayerTask finley = legal.FirstOrDefault(task => IsPlay(task, Finley));
        if (finley != null && me.HandZone.Count <= 2 && InHand(me, Nzoth) == null) return finley;
        return null;
    }

    // ---- 线以外的局面交给贪心，先拿走会弄坏线的动作 ----

    // 归因教训（奇迹德修线的三种死法）：贪心对出牌只按费用打分、完全不认目标——每一条禁令都要把「禁了之后这张牌去哪」
    // 想清楚，禁完手里必须还剩合法动作（剩不下就收结束回合）；不许造出「冻住不用」的死闸。
    private PlayerTask Fallback(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        var allowed = new List<PlayerTask>(legal);
        // 焊装弃「最高费」：手里顶价不是燃料/古尔丹之手、统领也当不上回收口时整把收走（弃掉恩佐斯=线断，指导分支 6；
        // 统领在场、或在手且点得起时放行——弃掉的恩佐斯是随从，进弃牌池统领亡语捞回）。爪攻击照旧只看 TopCostSafe：
        // 爪的弃口没有「弃了能捞回」的保险。
        if (!TopCostSafe(me) && !DinoUsable(me))
            allowed.RemoveAll(task => IsPlay(task, Welding));
        if (me.Hero.Weapon?.Card.Id == Claw && !TopCostSafe(me))
            allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK);
        if (InHand(me, Nzoth) != null)
            allowed.RemoveAll(task => IsPlay(task, Claw));
        // 剑已装时爪不许顶剑：15/3 三刀是取胜线本体（Finish 的每一刀都值 15），一副 4 攻爪把它顶掉就是白送三刀。
        if (me.Hero.Weapon?.Card.Id == Sword)
            allowed.RemoveAll(task => IsPlay(task, Claw));
        // 魔眼秘术师的弃牌目标：恩佐斯永不弃；野猪统领不在场/不在手时不弃（弃了捞不回）；对快攻清场件不弃
        //（一个回合里两个战吼把亵渎+裁决一回合扔光、死亡引擎只剩 1 的局面出过）。
        bool dinoNear = DinoNear(me);
        allowed.RemoveAll(task => IsPlay(task, Wavefinder) && UnsafeDiscardTarget(me, task.ActionTarget?.Card.Id, dinoNear));
        // 液力压裂烧牌库底 2 张：牌库不厚（<10）时整把收走——Dig 的闸只管线自己，贪心不能替它开。
        if (me.DeckZone.Count < 10)
            allowed.RemoveAll(task => IsPlay(task, Fracking));
        // 黑暗契约/末日仪式只许点野猪；恐龙统领还要 Kill 会认这发（弃牌池里有随从可捞，或恩佐斯在场）——
        // 不然贪心把活体回收口白点掉。贪心的外泄（点到绵羊/魔眼/芬利）和点野猪的一样多，一发 0 费仪式点掉过
        // 唯一的嘲讽魔眼。回血用途不受影响（Defend 的契约回血在它之前返回）。
        bool nzothUp = OnBoard(me, Nzoth) != null;
        allowed.RemoveAll(task => (IsPlay(task, DarkPact) || IsPlay(task, Ritual))
            && task.Target is Minion minion
            && (minion.Card.Id is not (Boar or Dinomancer)
                || minion.Card.Id == Dinomancer && DiscardedMinions(me) < 1 && !nzothUp));
        // 恩佐斯、统领、强力裁决、芬利的下场只由 Setup/Combo/Dig 决定（贪心会把 15 费恩佐斯白下、统领空转上场、
        // 强力裁决当 2 费丢出去、芬利把恩佐斯埋回牌库底）。
        allowed.RemoveAll(task => IsPlay(task, Nzoth) || IsPlay(task, Dinomancer) || IsPlay(task, Sentence) || IsPlay(task, Finley));
        // 通用自伤闸：任何指向自己英雄的出牌整把收走（自伤血量比输差还多；本牌组没有指脸法术，这是保险丝）。
        allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Target == me.Hero);
        // 恩佐斯的激活只由上面的规则决定：线策略不激活的时候，贪心不能替它激活。
        allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD && task.Source?.Card.Id == Nzoth);
        if (allowed.Count == 0) allowed.Add(legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.END_TURN) ?? legal[0]);
        return _fallback.Choose(game, me, allowed);
    }

    // 魔眼秘术师战吼的不可弃目标：恩佐斯永远不可弃；野猪统领不在场/不在手时不可弃（弃了捞不回）；
    // 对快攻的清场件（亵渎/多米诺/裁决）不可弃——快攻局它们是活命件，弃了就是白送节奏。
    private static bool UnsafeDiscardTarget(Controller me, string id, bool dinoNear) =>
        id == Nzoth
        || id == Boar && !dinoNear
        || OpponentKind(me) == OppKind.Aggro && id is Defile or Domino or Sentence;

    // 恐龙统领够不够近（在场或在手）：够近时把野猪弃进弃牌池是「先寄存」——统领一下场，亡语把它们捞回来站场。
    private static bool DinoNear(Controller me) =>
        OnBoard(me, Dinomancer) != null || InHand(me, Dinomancer) != null;

    // 恐龙统领当不当得上回收口：在场，或在手且这回合点得起——焊装的弃口在它够得着弃牌池时放行。
    private static bool DinoUsable(Controller me) =>
        OnBoard(me, Dinomancer) != null || InHand(me, Dinomancer) is IPlayable dino && dino.Cost <= me.RemainingMana;

    // 手里费用最高的牌是不是「弃了还赚」的：全都是燃料/古尔丹之手（弃掉触发抽 2/3）才算安全——焊装与爪弃的是当前
    // 费用最高的牌（并列时随机），有一张不安全就不能赌（恩佐斯降价后费用实时变，这里按现值看）。
    private static bool TopCostSafe(Controller me)
    {
        if (me.HandZone.Count == 0) return true;
        int top = me.HandZone.Max(card => card.Cost);
        return me.HandZone.Where(card => card.Cost == top).All(card => card.Card.Id is Fuel or Hand);
    }

    // ---- 小工具 ----

    private static int Cost(IPlayable entity) => entity?.Card.Cost ?? 0;

    private static bool IsPlay(PlayerTask task, string id) => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Card.Id == id;

    private static int EffectiveHealth(Controller me) => me.Hero.Health + me.Hero.Armor;

    // 自己的第几个回合：game.Turn 两边轮流数（1 是先手第一回合），先手的第 n 回合是 2n-1，后手是 2n。
    private static int OwnTurn(Controller me) => (me.Game.Turn + 1) / 2;

    private static IPlayable InHand(Controller me, string id) => me.HandZone.FirstOrDefault(card => card.Card.Id == id);

    private static Minion OnBoard(Controller me, string id) => me.BoardZone.FirstOrDefault(minion => minion.Card.Id == id);

    private static bool InGraveyard(Controller me, string id) => me.GraveyardZone.Any(dead => dead.Card.Id == id);

    private static bool Discarded(Controller me, string id) =>
        me.DiscardedEntities.Any(entityId => me.Game.IdEntityDic.TryGetValue(entityId, out IPlayable card) && card.Card.Id == id);
}
