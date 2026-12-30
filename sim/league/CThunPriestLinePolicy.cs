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
/// 克苏恩牧的线策略（牌表 3f56c41beaa3，策略 kind 名 line-cthun-priest；注册行在 Policies.cs/Sampling.cs）：
/// 照打法指导（private/train-run/expert-lines/guide-cthun-priest.md）打——全表随从只有巴内斯和克苏恩各一张，
/// 巴内斯/暗影精华从牌库把克苏恩复制上場当「火种」，它站场点满四个技能（全局进度 15），死后永恒奴役/安息/
/// 灵质复活牌把 12/12 全身材复活成「核弹」，此后每次点击按 ×4 结算；金光闪耀/暗影视界/暗中生长/解读手相抽滤
/// 降价，真爱永恒挂 −2 光环，对快攻靠焚火/疯狂药水/暗言术：噬/纳鲁碎片拖进中盘。
/// 它在模拟器里，不在引擎里：点名卡牌 ID 是它的本职，引擎一行不动。
/// 引擎口径按引擎语义写（guide 写的和引擎不一致处，以引擎为准，逐条记录在 CThunPriestProof.cs 头注）：
/// 大地坠饰把选中的牌库随从原件抽进手（不是复制进手——选克苏恩=亲手毁掉暗影精华的确定性）；
/// 麦迪文的胜利 4 伤杀不动 12/12 的克苏恩本体（自清场喂复活只对 1/1、5/5 的复制成立）；
/// 灵质处决给双方的复活牌抓的是「被浆糊时各自的场面」（不是各自坟场的最高费亡者）；
/// 克苏恩的凝视只开「敌方随从」的指名（对面没场面时点凝视白费一跳进度），四技能未点满时引擎自己禁它攻击
/// （OldGodRules.BlocksAttack，攻击分支根本不进合法清单）；
/// 感知宝珠的埋回底发生在回合开始的选择里（答完才抽，顶牌进牌库底，武器 −1 耐久）。
/// <para>线是看局面判断下一步的：网络走岔一步之后的局面，老师照样标得出答案。</para>
/// <para>阶段（写进样本的 phase，训练按它加权、分阶段报吻合率）：
/// 1 换牌，2 普通出牌（交给贪心），3 抽滤（宝珠装备、金光探底、暗影视界/暗中生长/解读手相的发现、
/// 太阳花抽牌、纳鲁碎片的交易、真爱链的保链法术、宝珠埋回底的选择），4 快攻防守（沉默/焚火/疯狂药水/
/// 暗言术：噬），5 大哥组合（永恒奴役/灵质复活牌/安息复活、暗影精华、巴内斯、大地坠饰、流光之赐、
/// 麦迪文的胜利、灵质处决、链断打本体），6 克苏恩技能机（激活与四技能的挑选、凝视的指名），7 斩杀倾泻。</para>
/// <para>每局的统计（<see cref="Watch"/> 写的 8 个数）：0 克苏恩身体首次在我方场上的回合（0=没有），
/// 1 全局进度首次到 15（×4 解锁）的回合（0=没有），2 克苏恩的激活次数，3 首次「进度已满 15 的激活」的回合
/// （0=没有；Watch 在动作前调它是精确的 ×4 点击，在动作后调是完成点击那一跳），4 永恒奴役/安息打出的次数，
/// 5 巴内斯上场的回合（0=没有），6 暗影精华打出的次数，7 灵质处决与灵质复活牌打出的次数。</para>
/// </summary>
public sealed class CThunPriestLinePolicy : IJudging
{
    public const int PhaseMulligan = 1, PhaseOrdinary = 2, PhaseDig = 3, PhaseDefend = 4, PhaseCombo = 5,
        PhaseLoop = 6, PhaseFinish = 7;

    private const string Cthun = "BE_013", Wrath = "BE_013t1", Domain = "BE_013t2", Glare = "BE_013t3", Servants = "BE_013t4";
    private const string Barnes = "KAR_114", Essence = "ICC_235", Servitude = "ICC_213", Rest = "VAC_457", Pendant = "DEEP_026";
    private const string Sphere = "SCH_259", NewFate = "SCH_259t", Illuminate = "TSC_210", Visions = "UNG_029";
    private const string Thrive = "LEG_CS3_028", Palm = "DMF_187", Luminance = "SCH_302", Love = "ETC_335", Sunbloom = "TLC_816";
    private const string Ascent = "FIR_916", Potion = "CFM_603", Devour = "AV_324", Shard = "SW_441", Triumph = "CATA_308";
    private const string Slime = "CAP_805", Ectoplasm = "CAP_805t", Coin = "GAME_005";
    private const string LoveEnchant = "ETC_335e", EctoCapture = "CAP_805e";

    /// <summary>BE_013 的 dbfId：坟场死亡事实按它认克苏恩（巴内斯 1/1、精华 5/5 的复制也是这张卡）。</summary>
    public const int CthunDbfId = 132339;
    /// <summary>安息的对面闸（指导决策点 3）：对面坟场最高费亡者不超过这条线才打（超过=3 费给对面复活它的大件）。</summary>
    public const int RestFoeHold = 4;
    /// <summary>灵质处决的场面闸（指导 §4 收官期）：对面场面不少于这个数才打（两边各拿一张复活牌的互换要值得）。</summary>
    public const int SlimeBoardLine = 3;
    /// <summary>麦迪文的胜利全价的场面闸（指导错误 6）：没传奇在场（5 费）时对面满场才打。</summary>
    public const int TriumphBoardLine = 3;
    /// <summary>缺血线：有效血低于它时技能机优先点凝视回血（×1 吸 5、×4 吸 20，指导 §4 T6-9）。</summary>
    public const int GlareHealLine = 15;
    /// <summary>大地坠饰的血线闸（指导 §4 布局期）：有效血低于它才选克苏恩回血——引擎口径是原件抽进手，
    /// 选克苏恩=毁掉暗影精华的确定性，血线健康时绝不选。</summary>
    public const int PendantHealHealth = 20;
    /// <summary>抽滤停手线：牌库剩这么多张不再抽（疲劳暴毙）、手牌到上限不再抽（溢出烧牌）。</summary>
    public const int FatigueHold = 2, HandCap = 10;

    /// <summary>克苏恩的四个技能（引擎 OldGodRules.Catalog("BE_013") 的顺序：愤怒、领域、凝视、仆从）。</summary>
    private static readonly string[] Abilities = { Wrath, Domain, Glare, Servants };

    private readonly IPolicy _fallback;
    private Game _game;
    private int _turn = -1, _spellsThisTurn;
    public string Name => "line-cthun-priest";

    public CThunPriestLinePolicy(IPolicy fallback) => _fallback = fallback;

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) => Judge(game, player, legal).Task;

    /// <summary>最近一次判的结果。录音策略拿它当答案：老师自己打的局面，答案就是它刚才那一步，不重判一遍。</summary>
    public (PlayerTask Task, int Phase) Last { get; private set; }

    public (PlayerTask Task, int Phase) Judge(Game game, Controller me, IReadOnlyList<PlayerTask> legal) => Last = Decide(game, me, legal);

    private (PlayerTask Task, int Phase) Decide(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (!ReferenceEquals(game, _game) || game.Turn != _turn) { _game = game; _turn = game.Turn; _spellsThisTurn = 0; }
        if (me.Choice?.ChoiceType == ChoiceType.MULLIGAN)
            return (KeepCards(me, legal), PhaseMulligan);
        PlayerTask task = Loop(game, me, legal);
        if (task != null) return (task, PhaseLoop);
        if (legal.Count != 0 && legal.All(option => option is ChooseTask))
            return PickTask(game, me, legal);
        OppKind opp = OpponentKind(me);
        task = Finish(me, legal);
        if (task != null) return (task, PhaseFinish);
        task = Defend(me, opp, legal);
        if (task != null) return (task, PhaseDefend);
        task = Combo(me, legal);
        if (task != null) return (task, PhaseCombo);
        task = Dig(me, legal);
        if (task != null) return (task, PhaseDig);
        return (Fallback(me, legal), PhaseOrdinary);
    }

    /// <summary>每个决定之后记一次，记到这一局的统计里（各下标是什么见类注释）。</summary>
    public void Watch(Game game, Controller me, PlayerTask task, int[] stats)
    {
        if (!ReferenceEquals(game, _game) || game.Turn != _turn) { _game = game; _turn = game.Turn; _spellsThisTurn = 0; }
        if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
        {
            string id = task.Source?.Card.Id;
            if (task.Source?.Card.Type == CardType.SPELL) _spellsThisTurn++;
            if (id == Barnes && stats[5] == 0) stats[5] = game.Turn;
            if (id == Essence) stats[6]++;
            if (id is Servitude or Rest) stats[4]++;
            if (id is Slime or Ectoplasm) stats[7]++;
        }
        if (task.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD && task.Source?.Card.Id == Cthun)
        {
            stats[2]++;
            if (CthunRules.Progress(me) == 15 && stats[3] == 0) stats[3] = game.Turn;
        }
        if (stats[0] == 0 && me.BoardZone.Any(minion => minion.Card.Id == Cthun)) stats[0] = game.Turn;
        if (stats[1] == 0 && CthunRules.Progress(me) == 15) stats[1] = game.Turn;
    }

    // ---- 对手分类与换牌 ----

    /// <summary>对局按对手职业分两路（指导第 3 节的胜率分档）：猎/瞎/萨/法是快攻铺场一路（解场回血拖中盘，
    /// 额外留疯狂药水和纳鲁碎片），其余是组合技/控场一路（竞速抢 ×4 复活体，可留一张暗影精华）。
    /// 战士/骑士/德/牧/术/贼没按快攻数据，全按控场一路（指导对中速/控场=标准线）。</summary>
    internal static OppKind OpponentKind(Controller me) => ClassToKind(me.Opponent.HeroClass);

    internal enum OppKind { Aggro, Control }

    private static OppKind ClassToKind(CardClass heroClass) => heroClass switch
    {
        CardClass.HUNTER or CardClass.DEMONHUNTER or CardClass.SHAMAN or CardClass.MAGE => OppKind.Aggro,
        _ => OppKind.Control,
    };

    // 换牌留牌表（指导第 3 节 hsmonk 296+1373 局留牌表）：通用必留——感知宝珠(99%)、巴内斯(96%)、金光闪耀(95%)、
    // 真爱永恒(83%)、暗中生长(77%)、大地坠饰(88%)、焚火飞升(54%)、暗影视界(78%)、解读手相(67%)；
    // 快攻额外留疯狂药水(40%)和纳鲁碎片；组合技/控场留一张暗影精华(29%)；一律换——安息(27%)、墓晨太阳花(16%)、
    // 暗言术：噬(18%)、灵质处决(18%)、克苏恩(3%，手内胜率 24% 全表最低)、麦迪文的胜利、流光之赐、永恒奴役。
    public static bool Keeps(string id, CardClass opponent)
    {
        if (id is Coin) return true;
        return ClassToKind(opponent) == OppKind.Aggro
            ? id is Sphere or Barnes or Illuminate or Love or Thrive or Pendant or Ascent or Visions or Palm or Potion or Shard
            : id is Sphere or Barnes or Illuminate or Love or Thrive or Pendant or Ascent or Visions or Palm or Essence;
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

    // 挂着的选择里每一个选项和它指的是哪张牌（宝珠的回合开始选择、金光的探底、暗影视界/暗中生长/解读手相/
    // 永恒奴役的发现、克苏恩的技能挑选、凝视的指名）。
    private static List<Option> Options(Game game, IReadOnlyList<PlayerTask> legal)
    {
        var options = new List<Option>();
        foreach (PlayerTask task in legal)
            if (task is ChooseTask pick && pick.Choices.Count != 0 && game.IdEntityDic.TryGetValue(pick.Choices[0], out IPlayable entity))
                options.Add(new Option(task, entity));
        return options;
    }

    // 引出这个选择的那张牌（发现/探底是新式决定，旧式选择看 Choice 的 SourceId）；不知道就是 null。
    private static string Asking(Game game, Controller me)
    {
        int id = Runner.Pending(game)?.SourceId ?? me.Choice?.SourceId ?? 0;
        return id != 0 && game.IdEntityDic.TryGetValue(id, out IPlayable asking) ? asking.Card.Id : null;
    }

    private static int EffectiveHealth(Controller me) => me.Hero.Health + me.Hero.Armor;

    private static IPlayable InHand(Controller me, string id) => me.HandZone.FirstOrDefault(card => card.Card.Id == id);

    private static List<IPlayable> DeckMinions(Controller me) =>
        me.DeckZone.Where(card => card.Card.Type == CardType.MINION).ToList();

    // 牌库随从是不是只剩克苏恩（暗影精华/巴内斯的随机必中的判据，指导错误 2）。
    private static bool DeckAllCthun(Controller me)
    {
        List<IPlayable> minions = DeckMinions(me);
        return minions.Count != 0 && minions.All(card => card.Card.Id == Cthun);
    }

    // 我方坟场是不是躺着克苏恩（死亡事实按 dbf 认——巴内斯 1/1、精华 5/5、流光的复制都算）。
    private static bool MyDeadCthun(Controller me) => me.Game.HistoryFacts.Query.Deaths()
        .Any(death => death.ControllerId == me.Id && death.DefinitionKnown && death.DbfId == CthunDbfId);

    // 对面坟场最高费的亡者（安息是双刃：它会替对面把它的最高费亡者拉回来，指导决策点 3）。
    private static int OppMaxDeadCost(Controller me) => me.Game.HistoryFacts.Query.Deaths()
        .Where(death => death.ControllerId == me.Opponent.Id)
        .Select(death => death.CostAtDeath).DefaultIfEmpty(0).Max();

    // 灵质复活牌抓的亡者里有没有克苏恩（引擎口径：抓的是被浆糊时各自的场面，附魔 CAP_805e 记着每张卡）。
    private static bool CapturesCthun(IPlayable ectoplasm) => ectoplasm.AppliedEnchantments?.Any(enchant =>
        enchant.Card.Id == EctoCapture && enchant.CapturedCard?.Id == Cthun) == true;

    // 复活链断没断（指导决策点 1 的例外：链断了才轮到 10 费裸打本体）。灵质复活牌只在手里数（它是打出去才有的）。
    private static bool ChainBroken(Controller me)
    {
        bool revivalLeft = me.HandZone.Concat(me.DeckZone).Any(card => card.Card.Id is Servitude or Rest or Slime)
            || me.HandZone.Any(card => card.Card.Id == Ectoplasm);
        bool copyLeft = me.DeckZone.Any(card => card.Card.Id == Cthun)
            && me.HandZone.Concat(me.DeckZone).Any(card => card.Card.Id is Essence or Barnes);
        return !revivalLeft && !copyLeft;
    }

    // 真爱永恒挂没挂着（减费光环是挂在控制者身上的 ETC_335e，引擎口径）。
    private static bool LoveUp(Controller me) =>
        me.AppliedEnchantments?.Any(enchantment => enchantment.Card.Id == LoveEnchant) == true;

    // ---- 克苏恩技能机（阶段 6） ----

    // 克苏恩在场就点：一回合一体一次（引擎把激活计入攻击次数，CanActivate 拦住第二次）；
    // 四技能没用完时它不能攻击（引擎 BlocksAttack），攻击分支根本不在合法清单里。
    // 激活之后引擎开「还剩哪些技能」的选择，挑选按指导 §4 的次序：缺血点凝视回血、能点杀的凝视、愤怒、
    // 仆从铺墙、领域养随从；进度满 15（×4）时愤怒/仆从升到最高档。×4 的判据是 CthunRules.Progress(me)==15
    // （指导决策点 4）。
    private PlayerTask Loop(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        List<Option> options = Options(game, legal);
        if (options.Count != 0)
        {
            // 技能挑选的选择（选项是 BE_013t1/t2/t6/t4 四张技能牌）。
            if (options.All(option => Abilities.Contains(option.Id)))
                return options.OrderByDescending(option => AbilityRank(me, option.Id)).First().Task;
            return null;
        }
        // 几只克苏恩都能激活时，挑没用完的技能最多的那只（进度是全局的，点谁都涨；先把一只点满好让它解禁攻击）。
        PlayerTask activate = null;
        int mostLeft = -1;
        foreach (PlayerTask task in legal)
        {
            if (task.PlayerTaskType != PlayerTaskType.ACTIVATE_OLD_GOD || task.Source is not Minion god || god.Card.Id != Cthun) continue;
            int left = Abilities.Length - System.Numerics.BitOperations.PopCount((uint)OldGodRules.UsedAbilities(god));
            if (left > mostLeft) { mostLeft = left; activate = task; }
        }
        return activate;
    }

    // 技能的挑选次序（指导 §4）：凝视要对面有随从才有意义（引擎只开敌方随从的指名，空点=白费一跳进度，
    // 常见错误里没写但引擎口径如此）；缺血或能点杀时最优先；愤怒永不空发（对面脸兜底）；仆从要随从位；
    // 领域要有别的友方随从可养。
    private static int AbilityRank(Controller me, string id)
    {
        int mult = CthunRules.Progress(me) == 15 ? 4 : 1;
        return id switch
        {
            Glare => me.Opponent.BoardZone.Count == 0 ? 0
                : EffectiveHealth(me) <= GlareHealLine ? 7
                : me.Opponent.BoardZone.Any(minion => minion.Health <= 5 * mult) ? 5 : 3,
            Wrath => mult == 4 ? 6 : 4,
            Servants => me.BoardZone.SlotCount >= Game.MAX_MINIONS_ON_BOARD ? 0
                : mult == 4 || me.Opponent.BoardZone.Count >= 3 ? 5 : 3,
            Domain => me.BoardZone.Count >= 2 ? (mult == 4 ? 4 : 2) : 0,
            _ => 0,
        };
    }

    // ---- 挂起选择的挑选（阶段 3/5/6 的续接） ----

    // 凝视的指名：打会死的最高攻（打不死才退而求其次）。
    private static int GlareTargetScore(Minion minion) =>
        (minion.Health <= 5 * (CthunRules.Progress(minion.Controller) == 15 ? 4 : 1) ? 1000 : 0)
        + minion.AttackDamage * 10 + minion.Health;

    // 感知宝珠的回合开始选择（指导 §4 布局期）：顶牌是克苏恩 → 新的命运埋回底（留在牌库里给精华/巴内斯供
    // 确定性，也免得 10 费牌上手）；别的顶牌照常抽。埋一次 −1 耐久，武器没耐久就不埋。
    private static PlayerTask SpherePick(Controller me, List<Option> options)
    {
        Option fate = options.FirstOrDefault(option => option.Id == NewFate);
        if (me.DeckZone.TopCard.Card.Id == Cthun && me.Hero.Weapon?.Durability > 0 && fate.Entity != null)
            return fate.Task;
        return options.FirstOrDefault(option => option.Id != NewFate).Task ?? options[0].Task;
    }

    private static (PlayerTask, int) PickTask(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        List<Option> options = Options(game, legal);
        if (options.Count == 0) return (legal[0], PhaseOrdinary);
        if (options.All(option => Abilities.Contains(option.Id)))
            return (options.OrderByDescending(option => AbilityRank(me, option.Id)).First().Task, PhaseLoop);
        if (Asking(game, me) == Sphere)
            return (SpherePick(me, options), PhaseDig);
        // 凝视的指名：选项全是敌方的随从（永恒奴役发现的是我方亡者，选项的归属在我这边，不会撞上）。
        if (options.All(option => option.Entity is Minion minion && minion.Controller != me))
            return (options.OrderByDescending(option => GlareTargetScore((Minion)option.Entity)).First().Task, PhaseLoop);
        int phase = Asking(game, me) == Servitude ? PhaseCombo : PhaseDig;
        return (options.OrderByDescending(option => Wanted(me, option.Id)).ThenBy(option => Cost(option.Entity)).First().Task, phase);
    }

    // 发现/探底「现在多想要哪张」（指导 §4 布局期 + 决策点 6）：暗影精华最想要（+1 复活链），安息其次；
    // 巴内斯是坠饰发现里的第一选择（多一张发条，且原件抽进手不伤牌库里的克苏恩）；克苏恩只在缺血时才
    // 值得抽上手（引擎口径：原件进手，毁掉精华的确定性）；剩下的按抽滤价。
    private static int Wanted(Controller me, string id) => id switch
    {
        Essence => 100,
        Rest => 95,
        Barnes => 90,
        Cthun => EffectiveHealth(me) <= PendantHealHealth ? 80 : 5,
        Triumph => 60,
        Love => 55,
        Visions or Thrive => 50,
        Illuminate or Palm => 48,
        Sunbloom => 42,
        Luminance => 30,
        Devour or Potion => 25,
        Shard => 20,
        Coin => 15,
        _ => Cards.FromId(id)?.Cost ?? 0,
    };

    // ---- 斩杀倾泻（阶段 7） ----

    // 场上没被用掉的攻加起来够斩就打脸（×4 解锁后的克苏恩 12 攻是主力；四技能没点满时引擎自己禁它攻击，
    // 那部分攻根本不会出现在场上）。
    private static PlayerTask Finish(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        Controller foe = me.Opponent;
        int face = foe.Hero.Health + foe.Hero.Armor;
        int board = me.BoardZone.Where(minion => minion.AttackDamage > 0 && !minion.IsExhausted).Sum(minion => minion.AttackDamage);
        if (board < face) return null;
        return legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && task.Target == foe.Hero)
            ?? legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK && task.Target == foe.Hero);
    }

    // ---- 快攻防守（阶段 4：活命第一，指导 §3 快攻一路） ----

    // 纳鲁碎片：对面有圣盾/亡语先沉默（后面焚火/噬都好结算，指导决策点 8）；焚火飞升：快攻对面 2+ 随从就挂
    // （伤害在手里每回合升 1 档、第三回合自己弃掉——控制局对面满 3 随从也值得在弃掉前用掉一次）；
    // 疯狂药水：抢 ≤2 攻的打手（要一个随从位）；暗言术：噬：对面 3+ 随从时垫在最能吃的自己人身上
    // （全场其他随从各掉 1 血、它吃回总量），没有自己人且对面两只以上 1 血时才点对面。
    private static PlayerTask Defend(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        var foes = me.Opponent.BoardZone;
        if (foes.Any(minion => minion.HasDivineShield || minion.HasDeathrattle))
        {
            PlayerTask shard = legal.FirstOrDefault(task => IsPlay(task, Shard));
            if (shard != null) return shard;
        }
        int ascentLine = opp == OppKind.Aggro ? 2 : 3;
        if (foes.Count >= ascentLine)
        {
            PlayerTask ascent = legal.FirstOrDefault(task => IsPlay(task, Ascent));
            if (ascent != null) return ascent;
        }
        if (opp != OppKind.Aggro) return null;
        if (me.BoardZone.SlotCount < Game.MAX_MINIONS_ON_BOARD)
        {
            Minion steal = foes.Where(minion => minion.AttackDamage <= 2)
                .OrderByDescending(minion => minion.AttackDamage).FirstOrDefault();
            if (steal != null)
            {
                PlayerTask potion = legal.FirstOrDefault(task => IsPlay(task, Potion) && task.Target == steal);
                if (potion != null) return potion;
            }
        }
        if (foes.Count >= 3)
        {
            Minion carrier = me.BoardZone.OrderByDescending(minion => minion.Health).FirstOrDefault();
            if (carrier != null)
            {
                PlayerTask devour = legal.FirstOrDefault(task => IsPlay(task, Devour) && task.Target == carrier);
                if (devour != null) return devour;
            }
            Minion weakest = foes.OrderBy(minion => minion.Health).First();
            if (carrier == null && foes.Count(minion => minion.Health == 1) >= 2)
            {
                PlayerTask devour = legal.FirstOrDefault(task => IsPlay(task, Devour) && task.Target == weakest);
                if (devour != null) return devour;
            }
        }
        return null;
    }

    // ---- 大哥组合（阶段 5：整条线的取胜引擎，指导 §2/§4 组合期） ----

    // 次序：① 永恒奴役（坟里有克苏恩就复活，发现的选择在 Wanted 里钉死克苏恩）；② 灵质复活牌（抓着克苏恩才打）；
    // ③ 安息（我坟有克苏恩 + 对面坟最高费 ≤4 才打——它是双刃，指导决策点 3）；④ 暗影精华（牌库随从只剩克苏恩
    // 才打，7 费必出 5/5 克苏恩，指导错误 2）；⑤ 巴内斯（牌库还有克苏恩就下，1/1 克苏恩落地）；⑥ 大地坠饰
    // （牌库有巴内斯找巴内斯，缺血才找克苏恩——引擎口径是原件抽进手）；⑦ 流光之赐（给没圣盾的克苏恩，其次
    // 巴内斯——圣盾保技能机 + 1/1 复制也是技能机）；⑧ 麦迪文的胜利（传奇在场 1 费清对面，5 费对面满场才打；
    // 引擎口径：4 伤杀不动 12/12 本体，自清场喂复活只对 1/1、5/5 的复制成立）；⑨ 灵质处决（对面满 3 随从）；
    // ⑩ 链断打本体（指导决策点 1 的例外）。
    private static PlayerTask Combo(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        bool slot = me.BoardZone.SlotCount < Game.MAX_MINIONS_ON_BOARD;
        IPlayable servitude = InHand(me, Servitude);
        if (slot && servitude != null && servitude.Cost <= me.RemainingMana && MyDeadCthun(me))
            return legal.FirstOrDefault(task => IsPlay(task, Servitude));
        IPlayable ectoplasm = InHand(me, Ectoplasm);
        if (slot && ectoplasm != null && ectoplasm.Cost <= me.RemainingMana && CapturesCthun(ectoplasm))
            return legal.FirstOrDefault(task => IsPlay(task, Ectoplasm));
        IPlayable rest = InHand(me, Rest);
        if (slot && rest != null && rest.Cost <= me.RemainingMana && MyDeadCthun(me) && OppMaxDeadCost(me) <= RestFoeHold)
            return legal.FirstOrDefault(task => IsPlay(task, Rest));
        IPlayable essence = InHand(me, Essence);
        if (slot && essence != null && essence.Cost <= me.RemainingMana && DeckAllCthun(me))
            return legal.FirstOrDefault(task => IsPlay(task, Essence));
        IPlayable barnes = InHand(me, Barnes);
        if (slot && barnes != null && barnes.Cost <= me.RemainingMana && me.DeckZone.Any(card => card.Card.Id == Cthun))
            return legal.FirstOrDefault(task => IsPlay(task, Barnes));
        IPlayable pendant = InHand(me, Pendant);
        if (pendant != null && pendant.Cost <= me.RemainingMana
            && me.DeckZone.Any(card => card.Card.Type == CardType.MINION)
            && (me.DeckZone.Any(card => card.Card.Id == Barnes)
                || me.DeckZone.Any(card => card.Card.Id == Cthun) && EffectiveHealth(me) <= PendantHealHealth))
            return legal.FirstOrDefault(task => IsPlay(task, Pendant));
        Minion shieldTarget = me.BoardZone.FirstOrDefault(minion => minion.Card.Id == Cthun && !minion.HasDivineShield)
            ?? me.BoardZone.FirstOrDefault(minion => minion.Card.Id == Barnes && !minion.HasDivineShield);
        IPlayable luminance = InHand(me, Luminance);
        if (slot && shieldTarget != null && luminance != null && luminance.Cost <= me.RemainingMana)
            return legal.FirstOrDefault(task => IsPlay(task, Luminance) && task.Target == shieldTarget);
        PlayerTask triumph = TriumphCard(me, legal);
        if (triumph != null) return triumph;
        IPlayable slime = InHand(me, Slime);
        if (slime != null && slime.Cost <= me.RemainingMana && me.Opponent.BoardZone.Count >= SlimeBoardLine)
            return legal.FirstOrDefault(task => IsPlay(task, Slime));
        IPlayable cthun = InHand(me, Cthun);
        if (slot && cthun != null && cthun.Cost <= me.RemainingMana && ChainBroken(me))
            return legal.FirstOrDefault(task => IsPlay(task, Cthun));
        return null;
    }

    // 麦迪文的胜利：传奇在场（引擎口径：巴内斯也算传奇）1 费、对面有随从就值得清；5 费只在对面满场时打。
    // 引擎的 4 伤杀不动 12/12 的本体——「自清场送克苏恩进坟场喂复活」只对 1/1、5/5 的复制成立，且要进度
    // 已满 15、手里攥着复活件才值得献祭。
    private static PlayerTask TriumphCard(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        foreach (PlayerTask task in legal.Where(task => IsPlay(task, Triumph)))
        {
            var foes = me.Opponent.BoardZone;
            if (task.Source.Cost <= 1 && foes.Count != 0) return task;
            if (task.Source.Cost > 1 && foes.Count >= TriumphBoardLine) return task;
            if (foes.Count == 0 && CthunRules.Progress(me) == 15 && task.Source.Cost <= 1
                && me.BoardZone.Any(minion => minion.Card.Id == Cthun && minion.Health <= 4)
                && (InHand(me, Servitude) != null || InHand(me, Rest) != null))
                return task;
        }
        return null;
    }

    // ---- 抽滤（阶段 3：指导 §4 布局期 + §4 收官期手牌打空） ----

    // 真爱链（指导决策点 5）：挂着真爱永恒而本回合一张法术都没打过 → 先补一张便宜的（某回合零法术就断，
    // 复活本身是法术天然续上）。金光闪耀 0 费探底随时打（选中法术 −3 费，选择的挑选在 Wanted：暗影精华 100、
    // 安息 95）；感知宝珠没武器就装；真爱永恒手里还有两张法术才挂；暗影视界/暗中生长发现牌库里的法术复制；
    // 解读手相全场法术 −1；墓晨太阳花抽 2；纳鲁碎片没沉默目标就交易掉换一张。
    private PlayerTask Dig(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (LoveUp(me) && _spellsThisTurn == 0)
        {
            PlayerTask keep = legal.Where(task => IsPlay(task) && task.Source.Card.Type == CardType.SPELL
                    && task.Source.Cost <= me.RemainingMana
                    && (task.Source.Card.Id is Illuminate or Visions or Thrive or Palm or Sunbloom or Shard or Potion))
                .OrderBy(task => Cost(task.Source)).FirstOrDefault();
            if (keep != null) return keep;
        }
        if (me.Hero.Weapon == null)
        {
            PlayerTask sphere = legal.FirstOrDefault(task => IsPlay(task, Sphere));
            if (sphere != null) return sphere;
        }
        PlayerTask illuminate = legal.FirstOrDefault(task => IsPlay(task, Illuminate));
        if (illuminate != null) return illuminate;
        if (me.HandZone.Count >= HandCap || me.DeckZone.Count <= FatigueHold) return null;
        if (me.HandZone.Count(card => card.Card.Type == CardType.SPELL && card.Card.Id != Love) >= 2)
        {
            PlayerTask love = legal.FirstOrDefault(task => IsPlay(task, Love));
            if (love != null) return love;
        }
        if (me.DeckZone.Any(card => card.Card.Type == CardType.SPELL))
        {
            PlayerTask discover = legal.FirstOrDefault(task => IsPlay(task, Visions))
                ?? legal.FirstOrDefault(task => IsPlay(task, Thrive));
            if (discover != null) return discover;
        }
        PlayerTask palm = legal.FirstOrDefault(task => IsPlay(task, Palm));
        if (palm != null) return palm;
        PlayerTask sunbloom = legal.FirstOrDefault(task => IsPlay(task, Sunbloom));
        if (sunbloom != null) return sunbloom;
        if (!me.Opponent.BoardZone.Any(minion => minion.HasDivineShield || minion.HasDeathrattle) && !me.HandZone.IsFull)
            return legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.TRADE_CARD && task.Source?.Card.Id == Shard);
        return null;
    }

    // ---- 线以外的局面交给贪心，先拿走会弄坏线的动作 ----

    // 归因教训（防归因三死法）：贪心对出牌只按费用打分、完全不认目标——每条禁令都要想清楚「禁了之后这张牌
    // 去哪」，禁完手里必须还剩合法动作（剩不下就收结束回合）。这条清单对快攻/控场两路是同一份，两边不漂移。
    private PlayerTask Fallback(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        var allowed = new List<PlayerTask>(legal);
        // 组合件全由 Combo/Defend 决定：贪心会裸打克苏恩本体（位置管理的第一原则，指导决策点 1）、空库打精华
        // （错误 2）、不看对面坟场打安息（错误 3）、不看时机打灵质处决（错误 7）、坠饰抽克苏恩原件上手（引擎口径，
        // 毁掉确定性）、流光之赐乱指目标、麦迪文的胜利连自己人一起清（错误 6）、真爱永恒挂错时机当回合就断
        // （决策点 5）、纳鲁碎片空沉默、焚火在升级中就撒零头、暗言术：噬给对面回血。这些禁完贪心还剩
        // 金光/暗影视界/暗中生长/解读手相/太阳花/疯狂药水、英雄技能和结束回合，没有「冻住不用」的死闸。
        allowed.RemoveAll(task => IsPlay(task, Cthun) || IsPlay(task, Barnes) || IsPlay(task, Essence)
            || IsPlay(task, Servitude) || IsPlay(task, Rest) || IsPlay(task, Pendant) || IsPlay(task, Slime)
            || IsPlay(task, Ectoplasm) || IsPlay(task, Luminance) || IsPlay(task, Triumph)
            || IsPlay(task, Love) || IsPlay(task, Shard) || IsPlay(task, Ascent) || IsPlay(task, Devour));
        // 英雄技能是牧师的惩击型恢复：指对面的脸和随从全是给对面回血，整把收走（治自己的照打）。
        allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.HERO_POWER
            && (task.Target == me.Opponent.Hero || task.Target is Minion foeMinion && foeMinion.Controller != me));
        // 克苏恩的激活只由技能机决定：线不点的时候，贪心不能替它点（贪心给这类动作 9 分，比结束回合高）。
        allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.ACTIVATE_OLD_GOD);
        if (allowed.Count == 0) allowed.Add(legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.END_TURN) ?? legal[0]);
        PlayerTask pick = _fallback.Choose(me.Game, me, allowed);
        // 僵局兜底：贪心想空过，盘面就真没事干了——组合件被禁/抽滤停手之后一路空过到疲劳死是这条线
        // 输掉僵局的方式（高胜探针的四败全是 t37 之后的僵局疲劳死），停手线以下不许空过，有产出动作就近打一个。
        return pick.PlayerTaskType == PlayerTaskType.END_TURN ? StallBreaker(me, legal) ?? pick : pick;
    }

    // 僵局兜底：抽滤停手线以下（牌库快见底、没有值得等的下一回合）才生效，贪心想结束回合时拿它顶上。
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
}
