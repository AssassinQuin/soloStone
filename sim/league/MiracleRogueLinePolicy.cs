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
/// <para>阶段（写进样本的 phase，训练按它加权、分阶段报吻合率）：
/// 1 换牌，2 普通出牌（交给贪心），3 抽滤（行骗/挖掘宝藏/垂钓时光/异教地图和它们的探底、发现挑选），
/// 4 快攻防守（掠夺者垫段清场、致聋术沉默、鬼魅收 1 血），5 大件回合（币喂→掠夺者清场→巨怪→掠夺者二连→
/// 回手巨怪→巨人→一件不留→伺机待发开路），6 斩杀倾泻，7 站场（矿锄换装、弯刀）。</para>
/// <para>每局的统计（<see cref="Watch"/> 写的 8 个数）：0 巨怪首次上场的回合（0=没下），1 巨人首次上场的回合
/// （0=没下），2 一件不留首次上场的回合（0=没下），3 暗影步回手巨怪的次数，4 峰值单回合用牌数，
/// 5 峰值单回合抽牌数，6 掠夺者带目标打出的次数（清场连招发动数），7 本局施放法术总数（巨人燃料）。</para>
/// </summary>
public sealed class MiracleRogueLinePolicy : IJudging
{
    public const int PhaseMulligan = 1, PhaseOrdinary = 2, PhaseDig = 3, PhaseDefend = 4, PhaseCombo = 5,
        PhaseFinish = 6, PhaseSetup = 7;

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
    /// <summary>抽滤停手线：牌库剩这么多张不再抽（疲劳暴毙）、手牌到上限不再抽（溢出烧牌）、
    /// 手牌到这条线先甩 0 费牌腾位（指导决策点 7：大回合抽 4+ 张，爆牌=白丢资源）。</summary>
    public const int FatigueHold = 2, HandCap = 10, SpaceHold = 8;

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
        PlayerTask task = Finish(me, legal);
        if (task != null) return (task, PhaseFinish);
        task = Defend(me, opp, legal);
        if (task != null) return (task, PhaseDefend);
        task = Combo(me, legal);
        if (task != null) return (task, PhaseCombo);
        task = Setup(me, legal);
        if (task != null) return (task, PhaseSetup);
        task = Dig(me, legal);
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
        int face = foe.Hero.Health + foe.Hero.Armor;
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

    // ---- 快攻防守（阶段 4：活命第一，指导 §3 快攻一路「清场 > 抽牌」） ----

    // 掠夺者的连击段数=它结算时的 NumCardsPlayedThisTurn−1（引擎口径：PlayCardBlock 付款后它自己已计入），
    // 所以现在打它的段数=当前已用牌数（打下去之后 +1 再 −1）；圣盾要多垫一段；打得死才出手。差一段时先垫
    // 伪造幸运币（币也是一张用过的牌，垫完段数 +1）。致聋术沉默攻最高的威胁（连击那一步沉默先摘圣盾再带
    // 2 伤）。鬼魅攻击收 1 血的无盾怪。
    private static PlayerTask Defend(Controller me, OppKind opp, IReadOnlyList<PlayerTask> legal)
    {
        if (opp != OppKind.Aggro) return null;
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
        // 鬼魅攻击收 1 血（圣盾的留给掠夺者/致聋术）。
        Minion one = me.Opponent.BoardZone.Where(minion => minion.Health <= 1 && !minion.HasDivineShield)
            .OrderByDescending(minion => minion.AttackDamage).FirstOrDefault();
        return one == null ? null : legal.FirstOrDefault(task => IsPlay(task, Ghostly) && task.Target == one);
    }

    // ---- 大件回合（阶段 5：整条线的取胜引擎，指导 §2-2/§4 T6-9/§5-1 排序） ----

    // 次序（指导 §5-1 的固定序）：① 伺机待发跟进（挂着就先打一张 ≥2 费法术，不许被 0 费牌吃掉减费）；
    // ② 币喂（0 费法术最前）；③ 掠夺者清场连招（伤害/解场在掠夺者位之前，段数吃满垫牌数）；
    // ④ 巨怪（付得起 + 垫牌料已甩完——连击牌先喂，减费才吃满）；⑤ 掠夺者二连（暗影步收回重打，窗口只有
    // 清完场这一刻）；⑥ 暗影步/街舞起跳回手巨怪（回手再抽 2，手牌没满才收——回手块在手牌满时把随从送进
    // 墓地）；⑦ 巨人；⑧ 一件不留；⑨ 伺机待发开路（有正好差 2 费的 ≥2 费法术）。
    private PlayerTask Combo(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        // ① 伺机待发跟进：减费挂在整手法术上，第一张法术结算后就没了——先打 ≥2 费的那张（按费用从高到高吃）。
        if (PrepUp(me))
        {
            PlayerTask follow = legal.Where(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD
                    && task.Source?.Card.Type == CardType.SPELL && task.Source.Cost >= 2 && task.Source.Cost <= me.RemainingMana)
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
        // ⑦ 巨人：全局施法数已经把它压到 ≤3 费才拍（错误 8）。
        IPlayable giant = InHand(me, Giant);
        if (giant != null && giant.Cost <= me.RemainingMana && giant.Cost <= GiantMaxCost)
            return legal.FirstOrDefault(task => IsPlay(task, Giant));
        // ⑧ 一件不留：本回合抽的牌把它压到 ≤3 费才拍（§4：别按 8 费硬拍）。
        IPlayable leave = InHand(me, Leave);
        if (leave != null && leave.Cost <= me.RemainingMana && leave.Cost <= LeaveMaxCost)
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

    // ---- 抽滤（阶段 3：连击牌链抽牌，指导 §4 T1-5/§5-1 连击排序） ----

    // 行骗（单卡最强过牌）> 挖掘宝藏 > 垂钓时光（探底）> 异教地图（发现找大件）> 鬼魅攻击（只在连击开着时
    // 当抽牌打）。回合第一张先放无连击抽牌（挖掘宝藏/异教地图），每张连击牌都要吃到连击收益（指导 §5-1）。
    // 手牌快满先甩 0 费法术腾位（决策点 7）；牌库见底/手牌满停手；弯刀的 redundancy 交易（决策点 6）。
    private static PlayerTask Dig(Controller me, IReadOnlyList<PlayerTask> legal)
    {
        if (me.DeckZone.Count <= FatigueHold || me.HandZone.Count >= HandCap) return null;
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
        // 自伤闸：伤害法术/点杀不许指自己的脸和自己的随从（贪心不认目标）。
        allowed.RemoveAll(task => (IsPlay(task, Ghostly) || IsPlay(task, Manager) || IsPlay(task, Deafen))
            && (task.Target == me.Hero || task.Target is Minion own && own.Controller == me));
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
    // （币是一张用过的牌，喂掠夺者段数、开连击窗口）；③ 差一枚币就够掠夺者清一段场。
    private static bool CoinWanted(Controller me) =>
        me.HandZone.Any(card => card.Cost == me.RemainingMana + 1)
        || FeedMaterial(me) || SegmentReachable(me);

    // 手里还有付得起的连击牌（巨怪不算——它的减费吃别人，它自己不是连击牌）。
    private static bool FeedMaterial(Controller me) =>
        me.HandZone.Any(card => card.Card.Id != Goliath && ComboCards.Contains(card.Card.Id) && card.Cost <= me.RemainingMana);

    // 差一枚币就够掠夺者清的怪：币 +1 段、掠夺者自己再占一格（结算段数=币后的已用牌数），打下去打 n+1 段。
    private static bool SegmentReachable(Controller me) => InHand(me, Plunderer) != null
        && Killable(me, me.NumCardsPlayedThisTurn + 1) != null;

    // 段数段得死的最高攻怪（掠夺者的目标判据，Defend 与 Combo 共用一套，防对称漂移）。
    private static Minion Killable(Controller me, int segments) => me.Opponent.BoardZone
        .Where(minion => minion.Health + (minion.HasDivineShield ? 1 : 0) <= segments)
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
