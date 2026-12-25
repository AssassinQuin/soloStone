using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// 奇迹德鲁伊的线策略（牌表 048035783c61）：照打法指导打——预备分期付款下黑市拍卖师（JAIL_718），拍卖师在场后
/// 法术雪球抽牌、法强叠满再燃面，一回合斩不死就下米斯塔·维斯塔（VAC_519）走三回合重放的 B 线。
/// 对局按对手职业分三路（快攻活命、控制抢抽干、组合技抢速度）——line-boarlock 只按镜像调校、对池 29.7% 的教训。
/// 它在模拟器里，不在引擎里：点名卡牌 ID 是它的本职，引擎一行不动。
/// <para>线是看局面判断下一步的，不是一张固定的出牌表：网络走岔一步之后的局面，老师照样标得出答案。</para>
/// <para>阶段（写进样本的 phase，训练按它加权、分阶段报吻合率）：
/// 1 换牌，2 普通出牌（交给贪心），3 摸牌期（水栖/波涛/矿洞和探底、发现的挑选），4 预备并下拍卖师，
/// 5 法术雪球（回费→抽→叠法强→燃面），6 维斯塔窗口，7 快攻防守（清打得死的怪/冻最高攻，在预备之前）。</para>
/// <para>每局的统计（<see cref="Watch"/> 写的 8 个数）：0 拍卖师上场的回合（引擎的回合号，0=没下），1 峰值单回合法术数，
/// 2 贴过法强，3 维斯塔上场的回合（0=没下），4 维斯塔窗口里施放的法术数，5 峰值单回合抽牌数，
/// 6 光子炮台击杀数，7 牌库抽空过。</para>
/// </summary>
public sealed class MiracleDruidLinePolicy : IJudging
{
    public const int PhaseMulligan = 1, PhaseOrdinary = 2, PhaseDig = 3, PhaseSetup = 4, PhaseLoop = 5, PhaseRecast = 6,
        PhaseDefend = 7;

    private const string Auctioneer = "JAIL_718", Vista = "VAC_519", VistaTimer = "VAC_519t3";
    private const string Moonfire = "CS2_008", Ray = "TID_001", Innervate = "EX1_169", Bloom = "SCH_427", Bio = "BOT_054";
    private const string Aquatic = "TSC_654", Waveshaping = "TIME_701", Mine = "AV_295", MineLow = "AV_295a", MineHigh = "AV_295b";
    private const string Augmerchant = "BT_724", Drift = "VAC_428", Roots = "AT_037", RootsDamage = "AT_037a";
    private const string Cannon = "SC_753", Pylons = "SC_755", Gift = "TTN_955", GiftBloom = "TTN_955A", GiftDiscount = "TTN_955B";
    private const string Coin = "GAME_005";
    private const string Reno = "LOE_011", TreeOfLife = "GVG_033", HealingTouch = "CS2_007", HealingBlossom = "DAL_350b";

    /// <summary>法强叠到多少才开烧（指导：法强没叠满不烧；两件改装师加两件顺水漂流正好 +4）。</summary>
    public const int SpellPowerTarget = 4;
    /// <summary>从自己的第几个回合开始预备（指导阶段二：T3 即可开始存，落地窗口 T4-6）。</summary>
    public const int PrepFromTurn = 3;
    /// <summary>维斯塔重放窗口至少要灌进去的法术数（指导错误 7：灌不满就是空响）。</summary>
    public const int MinVistaFeed = 3;
    /// <summary>挖牌停手线：牌库剩这么多张就不再抽（疲劳暴毙），手牌到上限不再抽（溢出）。</summary>
    public const int FatigueHold = 2, HandCap = 10;
    /// <summary>快攻局无脑下拍卖师要活命有把握：英雄有效血不低于这条线、对面全场攻击不超过它，二者同时成立才下。</summary>
    public const int SafeHealth = 15, SafeThreat = 6;
    /// <summary>裸下拍卖师的底线：有效血低于它不交引擎（对面场面再凶也不下）；过了它、下回合斩线又够不死，就交。</summary>
    public const int MinLandHealth = 8;
    /// <summary>预备闸的容差：把剩余法力全存进去后，落地费比下回合法力多这么多以内就预备（再多的差留给下回合回费）。</summary>
    public const int PrepSlack = 2;
    /// <summary>牌库剩这么多张就不再投资引擎：拍卖师的每张法术都在抽牌，没牌库的引擎只是加速疲劳。</summary>
    public const int SecondEngineHold = 3;

    private readonly IPolicy _fallback;
    private Game _game;
    private int _turn = -1, _defendedTurn = -1, _watchTurn = -1, _lastDeck = -1, _spellsTurn, _drawsTurn;
    public string Name => "line-miracle-druid";

    public MiracleDruidLinePolicy(IPolicy fallback) => _fallback = fallback;

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) => Judge(game, player, legal).Task;

    /// <summary>最近一次判的结果。录音策略拿它当答案：老师自己打的局面，答案就是它刚才那一步，不重判一遍。</summary>
    public (PlayerTask Task, int Phase) Last { get; private set; }

    public (PlayerTask Task, int Phase) Judge(Game game, Controller me, IReadOnlyList<PlayerTask> legal) => Last = Decide(game, me, legal);

    private (PlayerTask Task, int Phase) Decide(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (!ReferenceEquals(game, _game) || game.Turn != _turn)
        {
            _game = game; _turn = game.Turn; _defendedTurn = -1;
        }
        if (me.Choice?.ChoiceType == ChoiceType.MULLIGAN)
            return (KeepCards(me, legal), PhaseMulligan);
        if (legal.Count != 0 && legal.All(option => option is ChooseTask))
            return Pick(me, legal);
        OppKind opp = OpponentKind(me);
        PlayerTask task = Recast(me, opp, legal);
        if (task != null) return (task, PhaseRecast);
        task = SpellLoop(me, opp, legal);
        if (task != null) return (task, PhaseLoop);
        task = Defend(me, opp, legal);
        if (task != null) { _defendedTurn = game.Turn; return (task, PhaseDefend); }
        task = Setup(me, opp, legal);
        if (task != null) return (task, PhaseSetup);
        task = Dig(me, opp, legal);
        if (task != null) return (task, PhaseDig);
        return (Fallback(me, opp, legal), PhaseOrdinary);
    }

    public void Watch(Game game, Controller me, PlayerTask task, int[] stats)
    {
        if (!ReferenceEquals(game, _game) || game.Turn != _turn)
        {
            _game = game; _turn = game.Turn;
            _watchTurn = game.Turn; _lastDeck = -1; _spellsTurn = 0; _drawsTurn = 0;
        }
        else if (game.Turn != _watchTurn)
        {
            _watchTurn = game.Turn; _lastDeck = -1; _spellsTurn = 0; _drawsTurn = 0;
        }
        if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
        {
            string id = task.Source?.Card.Id;
            bool spell = task.Source?.Card.Type == CardType.SPELL;
            if (spell) stats[1] = Math.Max(stats[1], ++_spellsTurn);
            if (id == Auctioneer && stats[0] == 0) stats[0] = game.Turn;
            if (id == Vista && stats[3] == 0) stats[3] = game.Turn;
            if (spell && WindowOpen(me)) stats[4]++;
            // 光子炮台的击杀在动作结算之后看目标：死了（血尽、待销毁或已离场）才算（指导：消灭随从才给星灵减费）。
            if (id == Cannon && task.Target is Minion hit
                && (hit.Health <= 0 || hit.ToBeDestroyed || hit.Zone != hit.Controller.BoardZone)) stats[6]++;
        }
        // 抽牌数按牌库的张数差记（Watch 在每个动作之后调用，牌库只会因抽牌变少）。
        if (_lastDeck >= 0 && me.DeckZone.Count < _lastDeck) stats[5] = Math.Max(stats[5], _drawsTurn += _lastDeck - me.DeckZone.Count);
        _lastDeck = me.DeckZone.Count;
        if (me.CurrentSpellPower > 0) stats[2] = 1;
        if (me.DeckZone.Count == 0) stats[7] = 1;
    }

    // ---- 对手分类与换牌 ----

    /// <summary>对局按对手职业分三路（指导第 3 节的胜率分档）。猎人/恶魔猎手/萨满/死骑没进指导的数据，
    /// 按职业的常见形态归到最接近的一路；读不到职业（中立英雄）退化成场面节奏判别（对面场面 ≥3 随从 → 快攻）。</summary>
    internal static OppKind OpponentKind(Controller me)
    {
        switch (me.Opponent.HeroClass)
        {
            case CardClass.MAGE or CardClass.WARRIOR or CardClass.HUNTER or CardClass.DEMONHUNTER: return OppKind.Aggro;
            case CardClass.PRIEST or CardClass.WARLOCK or CardClass.PALADIN or CardClass.SHAMAN or CardClass.DEATHKNIGHT: return OppKind.Control;
            case CardClass.DRUID or CardClass.ROGUE: return OppKind.Combo;
            default: return me.Opponent.BoardZone.Count >= 3 ? OppKind.Aggro : OppKind.Control;
        }
    }

    internal enum OppKind { Aggro, Control, Combo }

    /// <summary>换牌留牌表（指导第 3 节 hsmonk 实测）：三张引擎件必留（拍卖师 96%、矿洞 83%、波涛 89%、水栖 82%）；
    /// 快攻加留冻结和清脸牌、换掉送费的生物计划和过载的雷霆绽放；控制/组合技全 ramp。伤害法术和维斯塔全对局都换
    /// （月光射线 52%、维斯塔 49%、2% 留率）。</summary>
    public static bool Keeps(string id, CardClass opponent)
    {
        switch (ClassToKind(opponent))
        {
            case OppKind.Aggro:
                return id is Auctioneer or Mine or Aquatic or Waveshaping or Innervate or Coin
                    || id is Drift or Cannon or Moonfire;
            default:
                return id is Auctioneer or Mine or Aquatic or Waveshaping or Innervate or Coin
                    || id is Bloom or Bio;
        }
    }

    private static OppKind ClassToKind(CardClass heroClass) => heroClass switch
    {
        CardClass.MAGE or CardClass.WARRIOR or CardClass.HUNTER or CardClass.DEMONHUNTER => OppKind.Aggro,
        CardClass.DRUID or CardClass.ROGUE => OppKind.Combo,
        _ => OppKind.Control,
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

    // 挂着的选择里每一个选项和它指的是哪张牌（水栖的探底、波涛的发现）。
    private static List<Option> Options(Game game, IReadOnlyList<PlayerTask> legal)
    {
        var options = new List<Option>();
        foreach (PlayerTask task in legal)
            if (task is ChooseTask pick && pick.Choices.Count != 0 && game.IdEntityDic.TryGetValue(pick.Choices[0], out IPlayable entity))
                options.Add(new Option(task, entity));
        return options;
    }

    // 探底/发现「现在多想要哪张」：拍卖师没下时找引擎件（指导的发现优先级 拍卖师 100 > 改装师 90 > 回费 80 >
    // 燃面 70 > 矿洞 60 > 其他 30），拍卖师在场后改找燃面和回费（指导阶段三：发现优先级改为燃面/回费）。
    private static int Wanted(Controller me, string id)
    {
        bool looping = OnBoard(me, Auctioneer) != null;
        switch (id)
        {
            case Auctioneer when !looping: return 100;
            case Augmerchant when !looping: return 90;
            case Ray: return looping ? 95 : 70;
            case Moonfire: return looping ? 90 : 30;
            case Innervate or Bloom or Bio: return 80;
            case Roots or Cannon: return looping ? 70 : 30;
            case Mine: return 60;
            case Pylons or Drift: return looping ? 60 : 30;
            default: return 30;
        }
    }

    private static (PlayerTask Task, int Phase) Pick(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        List<Option> options = Options(me.Game, legal);
        if (options.Count == 0) return (legal[0], PhaseOrdinary);
        int phase = OnBoard(me, Auctioneer) != null ? PhaseLoop : WindowOpen(me) ? PhaseRecast : PhaseDig;
        return (options.OrderByDescending(option => Wanted(me, option.Id)).ThenBy(option => Cost(option.Entity)).First().Task, phase);
    }

    // ---- 维斯塔（阶段四的 B 线） ----

    /// <summary>维斯塔的重放窗口开没开：它在场，或它的计时附魔还挂在控制者身上（引擎按出牌记录从战吼起记，
    /// 自己死了也照样重放；读点 MistahVistah.Replay 的 VAC_519t3）。</summary>
    private static bool WindowOpen(Controller me) => OnBoard(me, Vista) != null
        || me.AppliedEnchantments?.Any(enchant => enchant.Card.Id == VistaTimer) == true;

    // 维斯塔：一回合斩不死、窗口灌得满（手里法术 ≥3 张、牌库还有货——窗口里的每张法术都触发抽牌，
    // 牌库见底时下它等于提前吃疲劳）、对手不是快攻（5/5 站不住三回合）时下它；
    // 窗口开着就照法术雪球继续灌（引擎到点自己重放，线不用管）。
    private PlayerTask Recast(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        if (WindowOpen(me)) return SpellLoopChoice(me, opp, legal);
        if (opp == OppKind.Aggro) return null;
        IPlayable vista = InHand(me, Vista);
        if (vista == null || vista.Cost > me.RemainingMana) return null;
        if (LethalDamage(me) >= EffectiveHealth(me.Opponent)) return null;
        if (me.DeckZone.Count <= FatigueHold || me.HandZone.Count(card => card.Card.Type == CardType.SPELL) < MinVistaFeed) return null;
        return legal.FirstOrDefault(task => IsPlay(task, Vista));
    }

    // ---- 法术雪球（阶段三：回费 → 抽 → 叠法强 → 燃面，顺序即脚本优先级） ----

    private static PlayerTask SpellLoop(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        if (OnBoard(me, Auctioneer) == null) return null;
        return SpellLoopChoice(me, opp, legal);
    }

    private static PlayerTask SpellLoopChoice(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        // 疲劳闸：拍卖师在场后每张法术多抽一张——本回合凑不齐斩杀而牌库见底，再施法就是一张换一档疲劳。
        // （201102/201100：雪球把 40 血打到 1 却抽空了牌库，接下来被疲劳 1-2-3 和对面直伤磨死。）
        if (me.DeckZone.Count <= FatigueHold && LethalDamage(me) < EffectiveHealth(me.Opponent)) return null;
        PlayerTask task = Ramp(me, opp, legal);
        if (task != null) return task;
        task = BloomRefill(me, legal);
        if (task != null) return task;
        task = DrawChain(me, legal);
        if (task != null) return task;
        task = StackSpellPower(me, legal);
        if (task != null) return task;
        if (HoldBurn(me, opp)) return null;
        return Burn(me, legal);
    }

    // 回费：激活 +1 临时费、生物计划双方 +2 永久水晶（快攻不拍，送对面 2 费是自杀）。只在它能让手里本来
    // 付不起的下一张牌付得起时拍——白抬费用没有意义。
    private static PlayerTask Ramp(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        foreach ((string id, int gain) in new[] { (Innervate, 1), (Bio, 2) })
        {
            if (id == Bio && opp == OppKind.Aggro) continue;
            IPlayable card = InHand(me, id);
            if (card == null || card.Cost > me.RemainingMana) continue;
            if (me.HandZone.Any(other => other.Card.Type == CardType.SPELL && other.Cost > me.RemainingMana
                && other.Cost <= me.RemainingMana + gain))
                return legal.FirstOrDefault(task => IsPlay(task, id));
        }
        return null;
    }

    // 雷霆绽放的「复原 2 费」在本仓引擎是退回已花的法力（EffectContext.RefreshMana：UsedMana 减回去，锁住的水晶不在里面），
    // 回合开始时用它复原不了任何东西——只在花出去 ≥2 点、法力不够下一张牌时当补药拍，一回合至多一次（过载 2 会锁死下回合）。
    private static PlayerTask BloomRefill(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (me.RemainingMana > 1 || me.UsedMana < 2 || me.OverloadOwed != 0) return null;
        // 过载护栏：拍了它下回合就少 2 费，预备好等落地的拍卖师不能被锁死在手里。
        if (BlocksNextTurnLanding(me)) return null;
        return legal.FirstOrDefault(task => IsPlay(task, Bloom));
    }

    // 预备中的拍卖师（PREPARING=当回合刚预备，PREPARED=上回合预备好等落地）下回合落地的费用比
    // 「下回合法力减 2」还高时，这回合的过载就是锁死落地——返回真。两个状态都要查：预备当回合拍的
    // 雷霆照样把落地锁死（201204 T5、201100 T1、201201 T8 三处同病）。
    private static bool BlocksNextTurnLanding(Controller me)
    {
        int nextTurnMana = NextTurnMana(me) - 2;
        return me.HandZone.Any(card => card.Card.Id == Auctioneer && card.Cost > nextTurnMana
            && (card[GameTag.PREPARED] != 0 || card[GameTag.PREPARING] != 0));
    }

    // 下回合的可用法力（过载照扣）；雷霆绽放的护栏再在这个基础上多扣它自己的 2 点过载。
    private static int NextTurnMana(Controller me) => Math.Min(me.BaseMana + 1, 10) - me.OverloadOwed;

    // 抽牌链（每张都触发拍卖师抽牌）：水栖（0 费探底）> 波涛（发现，找什么在 Wanted）> 矿洞（抽最低找燃料）>
    // 生命缚誓者（减费面只在它能救一张付不起的牌时走，否则拿两张自然法术当燃料）。抽前看牌库和手牌。
    private static PlayerTask DrawChain(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (me.HandZone.Count >= HandCap || me.DeckZone.Count <= FatigueHold) return null;
        foreach (string id in new[] { Aquatic, Waveshaping })
        {
            IPlayable card = InHand(me, id);
            if (card == null || card.Cost > me.RemainingMana) continue;
            PlayerTask play = legal.FirstOrDefault(task => IsPlay(task, id));
            if (play != null) return play;
        }
        if (InHand(me, Mine) != null && InHand(me, Mine).Cost <= me.RemainingMana)
        {
            PlayerTask mine = BranchPlay(me, legal, Mine, MineLow);
            if (mine != null) return mine;
        }
        if (InHand(me, Gift) != null && InHand(me, Gift).Cost <= me.RemainingMana)
        {
            PlayerTask discount = DiscountPlay(me, legal);
            if (discount != null) return discount;
            PlayerTask bloom = BranchPlay(me, legal, Gift, GiftBloom);
            if (bloom != null) return bloom;
        }
        return null;
    }

    // 生命缚誓者的减费面：手里有一张差 1 费付不起的法术时走它，把那张牌救下来。
    private static PlayerTask DiscountPlay(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (!me.HandZone.Any(card => card.Card.Type == CardType.SPELL && card.Cost == me.RemainingMana + 1)) return null;
        return BranchPlay(me, legal, Gift, GiftDiscount);
    }

    // 叠法强：顺水漂流（友方 +1，不掉血）和改装师（+1 但打 1 点，随从得活下来）全贴给场上最肉的自己人
    // （拍卖师 4 血吃两下改装师正好活着），叠到 +4 为止；没有自己人可贴就不叠。
    private static PlayerTask StackSpellPower(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (me.CurrentSpellPower >= SpellPowerTarget) return null;
        Minion carrier = me.BoardZone.Where(minion => !minion.Untouchable)
            .OrderByDescending(minion => minion.Health - minion.Damage).FirstOrDefault();
        if (carrier == null) return null;
        PlayerTask drift = legal.FirstOrDefault(task => IsPlay(task, Drift) && task.Target == carrier);
        if (drift != null) return drift;
        return carrier.Health - carrier.Damage > 1
            ? legal.FirstOrDefault(task => IsPlay(task, Augmerchant) && task.Target == carrier) : null;
    }

    // 波闸：对手是控制/组合技（血厚、可能还有雷诺回满）时，法强没叠满、本回合又凑不齐斩杀、引擎还能长大
    // （牌库有货、手里还有抽牌件、手牌没满）——零散烧就是把斩杀线浪费在对面回满之前，忍住等一波整的。
    // 快攻局不禁（对快攻就是抢血）；叠满 +4 或斩杀线够了立即开烧。
    private static bool HoldBurn(Controller me, OppKind opp)
    {
        if (opp == OppKind.Aggro || me.CurrentSpellPower >= SpellPowerTarget) return false;
        if (LethalDamage(me) >= EffectiveHealth(me.Opponent)) return false;
        if (me.DeckZone.Count <= FatigueHold || me.HandZone.Count >= HandCap) return false;
        return me.HandZone.Any(card => card.Card.Id is Aquatic or Waveshaping or Mine or Gift);
    }

    // 燃面（指导的数字表：法强 x 下月光射线 2×(1+x)、月火 (1+x)、根须 (2+x)、炮台 (3+x)）：
    // 月光射线（脸）> 月火（脸）> 根须伤害面（脸）> 光子炮台（打得死的最高攻随从先吃，没有就打脸）。
    private static PlayerTask Burn(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        PlayerTask face = FaceBurn(me, legal, Ray) ?? FaceBurn(me, legal, Moonfire);
        if (face != null) return face;
        PlayerTask roots = legal.FirstOrDefault(task => IsPlay(task, Roots) && Branch(task) == RootsDamage
            && task.Target == me.Opponent.Hero);
        if (roots != null) return roots;
        PlayerTask cannon = legal.Where(task => IsPlay(task, Cannon) && task.Target is Minion minion && minion.Controller != me
                && minion.Health <= 3 + me.CurrentSpellPower)
            .OrderByDescending(task => ((Minion)task.Target).AttackDamage).FirstOrDefault();
        return cannon ?? FaceBurn(me, legal, Cannon);
    }

    private static PlayerTask FaceBurn(Controller me, IReadOnlyList<PlayerTask> legal, string id) =>
        legal.FirstOrDefault(task => IsPlay(task, id) && task.Target == me.Opponent.Hero);

    // 单回合斩杀线（指导第 5 节算式，法强按「叠满后」算）：手里的燃面按费用从低到高吃预算，加起来够不够
    // 对面的有效血量。预算含回费件（激活 +1、生物计划 +2——雪球里它们本来就先拍，快攻局生物计划不算）；
    // 雷霆绽放的复原是退已花的钱，起手算不进去，保守不计。不计维斯塔重放（重放要三回合后对手没杀掉我
    // 才算数，保守）。
    private static int LethalDamage(Controller me)
    {
        int x = Math.Min(SpellPowerTarget, me.CurrentSpellPower
            + me.HandZone.Count(card => card.Card.Id == Drift || card.Card.Id == Augmerchant));
        int budget = me.RemainingMana;
        foreach (string ramp in new[] { Innervate, Bio })
        {
            IPlayable piece = InHand(me, ramp);
            if (piece != null && piece.Cost <= budget && (ramp != Bio || OpponentKind(me) != OppKind.Aggro))
                budget += ramp == Innervate ? 1 : 2;
        }
        int damage = 0;
        foreach (IPlayable card in me.HandZone.Where(card => card.Card.Type == CardType.SPELL
                && (card.Card.Id == Ray || card.Card.Id == Moonfire || card.Card.Id == Roots || card.Card.Id == Cannon))
            .OrderBy(card => card.Cost))
        {
            if (card.Cost > budget) break;
            budget -= card.Cost;
            damage += card.Card.Id switch
            {
                Ray => 2 * (1 + x),
                Moonfire => 1 + x,
                Roots => 2 + x,
                Cannon => 3 + x,
                _ => 0,
            };
        }
        return damage;
    }

    // 有效血量：血 + 甲，外加对面还没打出的雷诺（LOE_011 战吼回满一次）折进去的余量——雷诺还压在对面
    // 牌库或手里时，斩杀线要按「对面回满之后」算，斩到一半被回满反杀是白打（201102：40 血打到 1 被回满）。
    private static int EffectiveHealth(Controller opp)
    {
        int effective = opp.Hero.Health + opp.Hero.Armor;
        if (opp.DeckZone.Any(card => card.Card.Id == Reno) || opp.HandZone.Any(card => card.Card.Id == Reno))
            effective += opp.Hero.Damage;
        return effective;
    }

    // ---- 快攻防守（阶段七，活命第一） ----

    // 快攻局的防守出口，排在预备之前：贪心不解怪不冻结、预备又抢着吞法力，201209（T1 冻一只后 T2-6 防守真空）
    // 和 201204（T4-T9 防守真空被 5 随从磨死）就是这么死的。一回合至多一个防守动作（后面的决定让回预备/摸牌），
    // 免得防守把引擎的落地费吃干；拍卖师能安全落地时让位（落地优先于零散清场——落地才是快攻局的活命线）。
    private PlayerTask Defend(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        if (opp != OppKind.Aggro || _defendedTurn == me.Game.Turn) return null;
        if (OnBoard(me, Auctioneer) != null || WindowOpen(me)) return null;
        IPlayable auctioneer = InHand(me, Auctioneer);
        if (auctioneer != null && auctioneer.Cost <= me.RemainingMana && LandAllowed(me, opp)) return null;
        // 清打得死的最大威胁：炮台 ≤3、根须 ≤2、射线两段 ≤2、月火 ≤1（法强按现值放大）。
        int x = me.CurrentSpellPower;
        Minion target = me.Opponent.BoardZone.Where(minion => minion.Health <= 3 + x)
            .OrderByDescending(minion => minion.AttackDamage).FirstOrDefault();
        if (target != null)
        {
            PlayerTask hit = legal.Where(task => task.Target == target
                    && IsPlay(task, Cannon) && target.Health <= 3 + x
                    || task.Target == target && IsPlay(task, Roots) && Branch(task) == RootsDamage && target.Health <= 2 + x
                    || task.Target == target && IsPlay(task, Ray) && target.Health <= 2 * (1 + x)
                    || task.Target == target && IsPlay(task, Moonfire) && target.Health <= 1 + x)
                .OrderBy(task => Cost(task.Source)).FirstOrDefault();
            if (hit != null) return hit;
        }
        // 冻不住就冻：顺水漂流指敌随从是冻结，冻住最高的没被冻的攻。
        Minion freezer = me.Opponent.BoardZone.Where(minion => !minion.IsFrozen)
            .OrderByDescending(minion => minion.AttackDamage).FirstOrDefault();
        return freezer == null ? null : legal.FirstOrDefault(task => IsPlay(task, Drift) && task.Target == freezer);
    }

    // ---- 预备与落地拍卖师（阶段二） ----

    // 预备的引擎语义（Actions/PrepareRules.cs）：向预备中的牌花 1..cost-1 点法力，费用减「花的+1」，
    // 当回合被 PREPARING 锁住禁打出，下回合按减完的费用打出；每张牌只能预备一次（PREPARED 置 1 后不再合法）。
    // ① 已预备且付得起（加回费也行）→ 当回合下（快攻先看活命）；② 差一点费 → 先拍回费牌，下一个决定落地；
    // ③ 第 3 回合起手里有闲法力 → 预备（9 费花 5 → 下回合 3 费落地），预备闸：全存进去后下回合要付得起
    // （差 ≤ PrepSlack 费也行），付不起就别存——费用拿去清场/挖牌，存一个永远差 2 费的引擎等于空过
    // （201209：T6 对 7 随从还在预备，死时拍卖师还锁在预备里差 2 费）。牌库 ≤ SecondEngineHold 不再投资引擎。
    private static PlayerTask Setup(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        if (OnBoard(me, Auctioneer) != null) return null;
        IPlayable auctioneer = InHand(me, Auctioneer);
        if (auctioneer == null) return null;
        if (me.DeckZone.Count <= SecondEngineHold) return null;
        if (auctioneer.Cost <= me.RemainingMana && auctioneer[GameTag.PREPARING] == 0 && LandAllowed(me, opp))
            return legal.FirstOrDefault(task => IsPlay(task, Auctioneer));
        int rampGain = (InHand(me, Innervate) != null ? 1 : 0) + (InHand(me, Bio) != null && opp != OppKind.Aggro ? 2 : 0);
        if (rampGain > 0 && auctioneer.Cost > me.RemainingMana && auctioneer.Cost <= me.RemainingMana + rampGain)
        {
            PlayerTask piece = legal.FirstOrDefault(task => IsPlay(task, Innervate))
                ?? legal.FirstOrDefault(task => IsPlay(task, Bio) && opp != OppKind.Aggro);
            if (piece != null) return piece;
        }
        if (OwnTurn(me) >= PrepFromTurn && auctioneer[GameTag.PREPARED] == 0 && auctioneer[GameTag.PREPARING] == 0
            && auctioneer.Cost >= 1 && me.RemainingMana >= 1
            && ProjectedLandingCost(auctioneer, me) <= NextTurnMana(me) + PrepSlack)
        {
            // 先拍生物计划再存（指导阶段二）：它的 +2 个水晶抬高这一回合能存进去的法力。
            PlayerTask bio = legal.FirstOrDefault(task => IsPlay(task, Bio) && opp != OppKind.Aggro);
            if (bio != null && bio.Source.Cost <= me.RemainingMana) return bio;
            return legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.PREPARE_CARD && task.Source == auctioneer);
        }
        return null;
    }

    // 把剩余法力全存进预备后，下回合的落地费（引擎语义：费用减「花的+1」，存额以 cost-1 封顶）。
    private static int ProjectedLandingCost(IPlayable auctioneer, Controller me) =>
        auctioneer.Cost - Math.Min(me.RemainingMana, auctioneer.Cost - 1) - 1;

    // 快攻局的落地闸（指导错误 8）：对面没场面，或「有效血 ≥ SafeHealth 且对面全场攻 ≤ SafeThreat」，无脑交引擎；
    // 这两条都不成立时估下回合斩线（未冻结随从的攻 + 武器）：死不了且有效血 ≥ MinLandHealth 也交——
    // 引擎永远锁死在手里是必输局（对照组：赢局形态全是拍卖师落地后的两波燃面）。
    private static bool LandAllowed(Controller me, OppKind opp) => opp != OppKind.Aggro
        || me.Opponent.BoardZone.Count == 0
        || me.Hero.Health + me.Hero.Armor >= SafeHealth && me.Opponent.BoardZone.Sum(minion => minion.AttackDamage) <= SafeThreat
        || me.Hero.Health + me.Hero.Armor >= MinLandHealth && NextTurnThreat(me) < me.Hero.Health + me.Hero.Armor;

    // 对面下回合能打到我脸上的量：未冻结随从的攻 + 武器（引擎的 AttackDamage 只给当前回合的玩家算武器，
    // 估对面的下回合要手动加）。
    private static int NextTurnThreat(Controller me) => me.Opponent.BoardZone.Where(minion => !minion.IsFrozen)
            .Sum(minion => minion.AttackDamage)
        + (me.Opponent.Hero.Weapon?.AttackDamage ?? 0);

    // 自己的第几个回合：game.Turn 两边轮流数（1 是先手第一回合），先手的第 n 回合是 2n-1，后手是 2n。
    private static int OwnTurn(Controller me) => (me.Game.Turn + 1) / 2;

    // ---- 摸牌期（阶段一，拍卖师还没下） ----

    // 生物计划（对手不是快攻时尽早拍：白送自己 2 个水晶，组合技局抢先）> 水栖（0 费探底）> 波涛（1 费发现找引擎件，
    // 找什么在 Wanted）> 矿洞（抽最高费，大概率把 9 费拍卖师摸进手）。手牌到上限、牌库快空就停。
    // 生命缚誓者的减费面这一期不拍（没有减费需求）。
    private static PlayerTask Dig(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        if (OnBoard(me, Auctioneer) != null || WindowOpen(me)) return null;
        if (me.HandZone.Count >= HandCap || me.DeckZone.Count <= FatigueHold) return null;
        if (opp != OppKind.Aggro)
        {
            PlayerTask bio = legal.FirstOrDefault(task => IsPlay(task, Bio));
            if (bio != null && bio.Source.Cost <= me.RemainingMana) return bio;
        }
        foreach (string id in new[] { Aquatic, Waveshaping, Mine })
        {
            IPlayable card = InHand(me, id);
            if (card == null || card.Cost > me.RemainingMana) continue;
            PlayerTask play = id == Mine ? BranchPlay(me, legal, Mine, MineHigh) : legal.FirstOrDefault(task => IsPlay(task, id));
            if (play != null) return play;
        }
        return null;
    }

    // ---- 线以外的局面交给贪心，先拿走会弄坏线的动作 ----

    // 拍卖师没下时不许烧脸（快攻的清怪打怪不打脸，还留着）；维斯塔不空下、拍卖师和预备由上面的阶段管；
    // 回费件不许在拍卖师落地前被贪心烧掉；雷霆绽放不许在没花过钱时拍（复原不了还锁 2 费），预备中的拍卖师
    // 也不许被它锁死落地（PREPARING/PREPARED 两个态都查）；改装师不许打对面（给对面法强）；
    // 生命缚誓者的两个面只在雪球里拍。引擎在场后：疲劳期禁施法（凑不齐斩杀时每张法术都多挨一档疲劳）、
    // 波闸没到时贪心不许零散烧脸；恢复对面英雄的随机法术整把收走（贪心把随机到的生命之树打出去，
    // 对面 1→40，两波斩杀全白挨）。
    private PlayerTask Fallback(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        var allowed = new List<PlayerTask>(legal);
        bool engineDown = OnBoard(me, Auctioneer) != null || WindowOpen(me);
        if (!engineDown)
        {
            // 烧脸燃料整把收走：打对面的脸不行，打自己人身上的更不行（贪心把 0 费的月火算成 10 分的出牌，
            // 比技能和回合都高，会往自己脸上拍）。敌方随从的清场还留着——那是快攻局活命的例外（指导第 3 节）。
            allowed.RemoveAll(task => (IsPlay(task, Ray) || IsPlay(task, Moonfire)
                || IsPlay(task, Roots) && Branch(task) == RootsDamage || IsPlay(task, Cannon))
                && (task.Target == me.Opponent.Hero || task.Target == me.Hero
                    || task.Target is Minion own && own.Controller == me));
            allowed.RemoveAll(task => IsPlay(task, Innervate) || IsPlay(task, Bio));
            allowed.RemoveAll(task => IsPlay(task, Gift));
        }
        else
        {
            // 疲劳闸/波闸的线外延伸：贪心不会数疲劳，也不会等斩杀回合。
            if (me.DeckZone.Count <= FatigueHold && LethalDamage(me) < EffectiveHealth(me.Opponent))
                allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD
                    && task.Source?.Card.Type == CardType.SPELL);
            else if (HoldBurn(me, opp))
                allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD
                    && task.Source?.Card.Type == CardType.SPELL && task.Target == me.Opponent.Hero);
        }
        allowed.RemoveAll(task => IsPlay(task, Vista) || IsPlay(task, Auctioneer));
        allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.PREPARE_CARD);
        allowed.RemoveAll(task => IsPlay(task, Bloom) && (me.UsedMana < 2 || me.OverloadOwed != 0 || BlocksNextTurnLanding(me)));
        allowed.RemoveAll(task => IsPlay(task, Augmerchant) && task.Target is Minion minion && minion.Controller != me);
        allowed.RemoveAll(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && (task.Source?.Card.Id == TreeOfLife
                || (task.Source?.Card.Id == HealingTouch || task.Source?.Card.Id == HealingBlossom)
                    && task.Target == me.Opponent.Hero));
        if (allowed.Count == 0) allowed.Add(legal.First(task => task.PlayerTaskType == PlayerTaskType.END_TURN));
        return _fallback.Choose(me.Game, me, allowed);
    }

    // ---- 小工具 ----

    private static int Cost(IPlayable entity) => entity?.Card.Cost ?? 0;

    private static bool IsPlay(PlayerTask task, string id) => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Card.Id == id;

    // 抉择牌打出时选的那个分支牌：按 ChooseOnePlayables 的次序认（1 起），不猜 a/b 的固定顺序。
    private static string Branch(PlayerTask task) => task.Source?.ChooseOnePlayables != null
        && task.ChooseOne >= 1 && task.ChooseOne <= task.Source.ChooseOnePlayables.Length
        ? task.Source.ChooseOnePlayables[task.ChooseOne - 1].Card.Id : null;

    private static PlayerTask BranchPlay(Controller me, IReadOnlyList<PlayerTask> legal, string id, string branchId) =>
        legal.FirstOrDefault(task => IsPlay(task, id) && Branch(task) == branchId);

    private static IPlayable InHand(Controller me, string id) => me.HandZone.FirstOrDefault(card => card.Card.Id == id);

    private static Minion OnBoard(Controller me, string id) => me.BoardZone.FirstOrDefault(minion => minion.Card.Id == id);
}
