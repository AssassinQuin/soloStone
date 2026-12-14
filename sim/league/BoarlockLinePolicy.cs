using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// 会「判」的策略：除了自己挑动作，还能给一个局面标答案（该挑哪个动作、用的是哪条规则），给一局记数。
/// 录音策略拿它当老师：老师自己打的时候，和自己不打工、只给网络的局面标答案的时候，走的是同一个 <see cref="Judge"/>。
/// </summary>
public interface IJudging : IPolicy
{
    /// <summary>最近一次判的结果：它自己挑动作时挑的那个，和那一步属于哪条规则。</summary>
    (PlayerTask Task, int Phase) Last { get; }

    (PlayerTask Task, int Phase) Judge(Game game, Controller me, IReadOnlyList<PlayerTask> legal);

    /// <summary>每个决定之后记一次，记到这一局的统计里（8 个数，各自是什么由实现写明）。</summary>
    void Watch(Game game, Controller me, PlayerTask task, int[] stats);
}

/// <summary>
/// 野猪术的线策略：照负责人的赢法打（tracker 第 3 节「负责人的真实赢法」），线上没有规则的局面交给贪心。
/// 它在模拟器里，不在引擎里：点名卡牌 ID 是它的本职，引擎一行不动。
/// <para>线：只弃恩佐斯，梦境之末（BE_017），别的随从不弃；残暴的恐龙统领（UNG_830）当回合下、当回合死（黑暗契约 LOOT_017
/// 或末日仪式 Story_09_RitualofDoom），亡语把弃掉的恩佐斯拉回来；恩佐斯一回合激活两次、四个技能各一次，每个恩佐斯转一轮：
/// 恩佐斯的大军（BE_017t5）拉回恐龙统领、自爆绵羊（GVG_076）、艾尔文野猪（SW_075），恩佐斯的操纵（BE_017t4）打在绵羊上，
/// 三下把它们全炸死（野猪的死加一），恐龙统领的亡语再拉回一个恩佐斯。死满十只野猪装上锯齿符文剑（SW_075t）。</para>
/// <para>规则是看局面判断下一步的，不是一张固定的出牌表：网络走岔一步之后的局面，老师照样标得出答案。</para>
/// <para>阶段（写进样本的 phase，训练按它加权、分阶段报吻合率）：
/// 1 换牌，2 普通出牌（交给贪心），3 弃牌的选择，4 把绵羊或野猪送进墓地，5 起手（下恐龙统领、杀它），6 恩佐斯的激活、技能和目标。</para>
/// <para>每局的统计（<see cref="Watch"/> 写的 8 个数）：0 激活恩佐斯几次，1 操纵打在绵羊上几次，2 见过锯齿符文剑，
/// 3 恩佐斯上过场，4 第一次激活是第几回合，5 墓地里最多有几只野猪，6 弃掉过恩佐斯，7 没用。</para>
/// </summary>
public sealed class BoarlockLinePolicy : IJudging
{
    public const int PhaseMulligan = 1, PhaseOrdinary = 2, PhaseDiscard = 3, PhaseFeed = 4, PhaseSetup = 5, PhaseLoop = 6;

    private const string Nzoth = "BE_017", Call = "BE_017t3", Mastery = "BE_017t4", Army = "BE_017t5", Domain = "BE_017t6";
    private const string Boar = "SW_075", Sword = "SW_075t", Sheep = "GVG_076", Dinomancer = "UNG_830";
    private const string DarkPact = "LOOT_017", Ritual = "Story_09_RitualofDoom", Claw = "END_016", Welding = "TTN_463", Cave = "WON_103",
        Wavefinder = "CATA_490", Fuel = "WW_441", Hand = "BT_300", Fracking = "WW_092", Tomb = "TLC_451", Finley = "TSC_908", Coin = "GAME_005";

    private static readonly string[] Abilities = { Call, Army, Domain, Mastery };

    // 换牌留下的（攻略的留牌率：自爆绵羊 91%、艾尔文野猪 90%、液力压裂 86%、咒怨之墓 85%、恩佐斯 79%；弃掉的是末日仪式 14%、
    // 芬利 13%、时空之爪 14%、黑暗契约 17%、锅炉燃料 20%）。弃恩佐斯的三个出口也留。
    private static readonly string[] Keep = { Nzoth, Sheep, Boar, Dinomancer, Tomb, Fracking, Wavefinder, Cave, Welding };

    // 要弃牌又没有恩佐斯可弃时的次序，数字小的先弃：抽牌的和用不上的法术在前，随从在后。
    private static readonly (string Id, int Order)[] ThrowOrder = {
        (Nzoth, 0), (Hand, 1), (Fuel, 2), ("CAP_404", 3), (Claw, 4), ("MIS_027", 5), ("ICC_041", 6), (Fracking, 7), (Tomb, 8),
        (DarkPact, 9), (Ritual, 10), (Welding, 11), (Cave, 12), (Wavefinder, 13), (Finley, 20), (Boar, 30), (Sheep, 40), (Dinomancer, 50),
    };

    private readonly IPolicy _fallback;
    private Game _game;
    private int _turn = -1, _sheep;
    public string Name => "line-boarlock";

    public BoarlockLinePolicy(IPolicy fallback) => _fallback = fallback;

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) => Judge(game, player, legal).Task;

    /// <summary>最近一次判的结果。录音策略拿它当答案：老师自己打的局面，答案就是它刚才那一步，不重判一遍。</summary>
    public (PlayerTask Task, int Phase) Last { get; private set; }

    public (PlayerTask Task, int Phase) Judge(Game game, Controller me, IReadOnlyList<PlayerTask> legal) => Last = Decide(game, me, legal);

    private (PlayerTask Task, int Phase) Decide(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (!ReferenceEquals(game, _game) || game.Turn != _turn) { _game = game; _turn = game.Turn; _sheep = 0; }
        if (me.Choice?.ChoiceType == ChoiceType.MULLIGAN)
            return (KeepCards(me, legal), PhaseMulligan);
        PlayerTask task = OldGod(game, me, legal);
        if (task != null) return (task, PhaseLoop);
        if (legal.Count != 0 && legal.All(option => option is ChooseTask))
            return Pick(game, me, legal);
        task = Setup(game, me, legal);
        if (task != null) return (task, PhaseSetup);
        task = Feed(game, me, legal);
        if (task != null) return (task, PhaseFeed);
        return (Fallback(game, me, legal), PhaseOrdinary);
    }

    public void Watch(Game game, Controller me, PlayerTask task, int[] stats)
    {
        if (task.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD && task.Source?.Card.Id == Nzoth)
        {
            stats[0]++;
            if (stats[4] == 0) stats[4] = game.Turn;
        }
        if (task is ChooseTask pick && pick.Choices.Count == 1 && game.IdEntityDic.TryGetValue(pick.Choices[0], out IPlayable chosen)
            && chosen is Minion && chosen.Card.Id == Sheep && chosen.Zone == me.BoardZone)
            stats[1]++;
        if (me.Hero.Weapon?.Card.Id == Sword) stats[2] = 1;
        if (OnBoard(me, Nzoth) != null) stats[3] = 1;
        stats[5] = Math.Max(stats[5], me.GraveyardZone.Count(dead => dead.Card.Id == Boar));
        if (Discarded(me, Nzoth)) stats[6] = 1;
    }

    // 换牌：该留的（和硬币）都留下，其余都换掉。合法清单里每一项是一种留法，找出正好是这一种的。
    public static bool Keeps(string id) => Keep.Contains(id) || id == Coin;

    private static PlayerTask KeepCards(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        var wanted = new List<int>();
        foreach (int id in me.Choice.Choices)
            if (me.Game.IdEntityDic.TryGetValue(id, out IPlayable card) && Keeps(card.Card.Id)) wanted.Add(id);
        wanted.Sort();
        return legal.OfType<ChooseTask>().First(task => task.Choices.OrderBy(id => id).SequenceEqual(wanted));
    }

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

    // 挂着的选择里每一个选项和它指的是哪张牌。
    private static List<Option> Options(Game game, IReadOnlyList<PlayerTask> legal)
    {
        var options = new List<Option>();
        foreach (PlayerTask task in legal)
            if (task is ChooseTask pick && pick.Choices.Count != 0 && game.IdEntityDic.TryGetValue(pick.Choices[0], out IPlayable entity))
                options.Add(new Option(task, entity));
        return options;
    }

    // 引出这个选择的那张牌（恩佐斯的技能、要目标的法术、弃牌的战吼）；不知道是 null。
    private static string Asking(Game game, Controller me)
    {
        int id = Runner.Pending(game)?.SourceId ?? me.Choice?.SourceId ?? 0;
        return id != 0 && game.IdEntityDic.TryGetValue(id, out IPlayable asking) ? asking.Card.Id : null;
    }

    // 恩佐斯在场：先激活它，技能和目标照下面的次序选。别的局面不管。
    // 循环什么时候停：野猪死过的时候每一轮野猪的死加一，死满十只装上剑，装上剑以后只为「召唤」「领域」激活（各一次），不再转；
    // 野猪一只都没死过时循环出不了剑（2026-12-14：一只野猪都没死过的 400 多局，循环转到一个回合 300 个动作的上限），
    // 只当清场用，每回合至多 <see cref="FreeCyclesATurn"/> 轮。轮数按这一回合操纵打在绵羊上的次数算。
    public const int FreeCyclesATurn = 2, MaxSheepCyclesATurn = 30;

    private PlayerTask OldGod(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        List<Option> options = Options(game, legal);
        bool abilities = options.Count != 0 && options.All(option => Abilities.Contains(option.Id));
        bool armed = me.Hero.Weapon?.Card.Id == Sword;
        bool cycle = !armed && _sheep < (me.GraveyardZone.Any(dead => dead.Card.Id == Boar) ? MaxSheepCyclesATurn : FreeCyclesATurn);
        if (abilities)
        {
            bool Has(string ability) => options.Any(option => option.Id == ability);
            bool sheepUp = OnBoard(me, Sheep) != null, dinoUp = OnBoard(me, Dinomancer) != null, dinoDead = InGraveyard(me, Dinomancer);
            string plan = armed ? Has(Call) ? Call : Has(Domain) ? Domain : options[0].Id
                : cycle && Has(Mastery) && sheepUp ? Mastery
                : cycle && Has(Army) && dinoDead ? Army
                : Has(Call) ? Call
                : Has(Domain) ? Domain
                : cycle && Has(Mastery) && dinoUp ? Mastery
                : Has(Army) && dinoDead ? Army
                : options[0].Id;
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

    private static int Cost(IPlayable entity) => entity?.Card.Cost ?? 0;

    // 不是恩佐斯的选择：在一手牌里挑一张弃掉，就按弃牌的次序；发现、三选一抽牌之类，按「现在多想要哪张」挑。
    private static (PlayerTask, int) Pick(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        List<Option> options = Options(game, legal);
        if (options.Count == 0) return (legal[0], PhaseOrdinary);
        if (options.All(option => option.Entity.Zone == me.HandZone))
            return (options.OrderBy(option => ThrowFirst(option.Id)).First().Task, PhaseDiscard);
        return (options.OrderByDescending(option => Wanted(me, option.Id)).ThenBy(option => Cost(option.Entity)).First().Task, PhaseOrdinary);
    }

    private static int ThrowFirst(string id)
    {
        foreach (var (card, order) in ThrowOrder)
            if (card == id) return order;
        return 15;
    }

    // 现在多想要哪张：线还缺的组件在前，恩佐斯弃掉以后恐龙统领和杀它的牌在前，之后的抽牌、出口。
    private static int Wanted(Controller me, string id)
    {
        bool discarded = Discarded(me, Nzoth);
        switch (id)
        {
            case Nzoth when !discarded && InHand(me, Nzoth) == null: return 100;
            case Dinomancer when discarded && OnBoard(me, Dinomancer) == null: return 95;
            case Welding or Cave or Wavefinder when InHand(me, Nzoth) != null && !discarded: return 90;
            case Sheep when !InGraveyard(me, Sheep): return 85;
            case Boar: return 75;
            case DarkPact or Ritual when discarded: return 65;
            case Dinomancer: return 60;
            case Hand: return 50;
            case Fracking: return 48;
            case Fuel: return 45;
            case Tomb: return 42;
            default: return Cards.FromId(id)?.Cost ?? 0;
        }
    }

    private static bool IsPlay(PlayerTask task, string id) => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Card.Id == id;
    private static bool Killer(string id) => id == DarkPact || id == Ritual;
    private static IPlayable InHand(Controller me, string id) => me.HandZone.FirstOrDefault(card => card.Card.Id == id);
    private static Minion OnBoard(Controller me, string id) => me.BoardZone.FirstOrDefault(minion => minion.Card.Id == id);
    private static bool InGraveyard(Controller me, string id) => me.GraveyardZone.Any(dead => dead.Card.Id == id);
    private static bool Discarded(Controller me, string id) =>
        me.DiscardedEntities.Any(entityId => me.Game.IdEntityDic.TryGetValue(entityId, out IPlayable card) && card.Card.Id == id);
    private static int KillersInHand(Controller me) => me.HandZone.Count(card => Killer(card.Card.Id));

    // 起手：恩佐斯弃掉了，恐龙统领在手上、杀它的牌也在、这一回合的法力两样都够，就下恐龙统领；
    // 它已经在场上，就杀它。下出去以后它一死，亡语把恩佐斯拉回来，下面就是循环。
    private static PlayerTask Setup(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (!Discarded(me, Nzoth)) return null;
        Minion dino = OnBoard(me, Dinomancer);
        if (dino != null)
            return legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && Killer(task.Source?.Card.Id) && task.Target == dino);
        PlayerTask summon = legal.FirstOrDefault(task => IsPlay(task, Dinomancer));
        if (summon == null) return null;
        int left = me.RemainingMana - summon.Source.Cost;
        if (InHand(me, Ritual) != null || InHand(me, DarkPact) is IPlayable pact && pact.Cost <= left) return summon;
        return null;
    }

    // 把绵羊或野猪送进墓地（循环要它们死过）：用 0 费的末日仪式；黑暗契约要等手里有恐龙统领、或者杀它的牌不止这一张。
    private static PlayerTask Feed(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (OnBoard(me, Nzoth) != null) return null;
        Minion sheep = OnBoard(me, Sheep), boar = OnBoard(me, Boar);
        if (sheep == null && boar == null) return null;
        bool Targets(PlayerTask task) => task.Target == sheep || task.Target == boar;
        PlayerTask ritual = legal.FirstOrDefault(task => IsPlay(task, Ritual) && Targets(task));
        if (ritual != null) return ritual;
        if (InHand(me, Dinomancer) != null || KillersInHand(me) >= 2)
            return legal.FirstOrDefault(task => IsPlay(task, DarkPact) && Targets(task));
        return null;
    }

    // 线以外的出牌交给贪心，先拿走会弄坏线的动作：时空之爪的攻击会弃掉手里费用最高的牌，那得是恩佐斯或者不是随从；
    // 飞翼焊装同理；恩佐斯还没弃掉时不下恐龙统领；线还活着（恩佐斯在手上或者弃掉了、还没回来）时不把杀它的牌乱用掉。
    private PlayerTask Fallback(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        var allowed = new List<PlayerTask>(legal);
        IPlayable top = me.HandZone.OrderByDescending(card => card.Cost).ThenBy(card => card.ZonePosition).FirstOrDefault();
        bool safe = top == null || top.Card.Type != CardType.MINION || top.Card.Id == Nzoth;
        bool nzothInHand = InHand(me, Nzoth) != null;
        bool alive = OnBoard(me, Nzoth) == null && (nzothInHand || Discarded(me, Nzoth));
        if (me.Hero.Weapon?.Card.Id == Claw && !safe)
            allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK);
        if (!nzothInHand && !safe)
            allowed.RemoveAll(task => IsPlay(task, Welding));
        if (!Discarded(me, Nzoth) && game.Turn <= 16)
            allowed.RemoveAll(task => IsPlay(task, Dinomancer));
        if (alive)
            allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && Killer(task.Source?.Card.Id));
        // 恩佐斯的激活只由上面的规则决定：线策略不激活的时候，贪心不能替它激活（贪心把这种动作当成普通动作照做）。
        allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD && task.Source?.Card.Id == Nzoth);
        if (allowed.Count == 0) allowed.Add(legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.END_TURN) ?? legal[0]);
        return _fallback.Choose(game, me, allowed);
    }
}
