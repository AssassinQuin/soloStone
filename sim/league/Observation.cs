using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// 词表：引擎的整张卡表，卡牌 ID 按字符序排好，一张卡的序号就是它在这个次序里的位置。
/// 运行时构造定义（facts 无行的附魔/token，Card.IsRuntimeDefined）不进词表：词表序与冻结模型的卡序对齐，
/// 多一张就整体错位。样本文件里写的是这个序号，网络也按它取向量；训练器只在样本文件的开头读到这份次序，不需要引擎。
/// </summary>
public static class CardIndex
{
    private static readonly Lazy<string[]> Table = new(() => Cards.All.Where(card => !card.IsRuntimeDefined).Select(card => card.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray());

    public static IReadOnlyList<string> Ids => Table.Value;

    public static int Count => Table.Value.Length;

    /// <summary>一张卡的序号；卡表里没有是 -1。</summary>
    public static int Of(string id)
    {
        if (id == null) return -1;
        int at = Array.BinarySearch(Table.Value, id, StringComparer.Ordinal);
        return at < 0 ? -1 : at;
    }
}

/// <summary>
/// 一个做决定的玩家看得见的一切，编成整数行。给网络当输入，也写进样本文件。
/// 只放这个玩家看得见的：自己的手牌（内容和位置）、自己牌库里还剩哪些牌（不看顺序）、双方的墓地、自己弃掉的牌、
/// 双方打过的牌、自己的奥秘是哪几张、双方的场面、英雄、技能、武器、两边的资源（护甲、疲劳、过载、尸体、法力）、
/// 我的卡组行（原型序号、牌数、单卡最多几张）、对方的奥秘张数、回合和先后手、
/// 对方职业的候选卡组（身份、占比，和对方公开的牌对上每套的几张；开 SOLOSTONE_OPP_CLOCK 时另有对手时钟曲线，
/// 候选行的 6–11 格，缺省关时恒零）、我自己这回合答过的场上选择数、我的牌表画像。
/// 对手的手牌、对手牌库的内容和次序、对手的奥秘是哪一张都不读（候选卡组行只读对方打过的牌和墓地，它们是公开的）。
/// 训练那边的测试靠这一点：把这些暗牌任意打乱，输出必须一字不差。
/// <para>行的次序（各段的行数记在属性里，种类由此推出，不另存；合法动作不再占行，单独成张量）：</para>
/// <list type="number">
/// <item>第 0 行：全局。</item>
/// <item>第 1、2 行：我的资源、对方的资源（新，种类 14、15）。</item>
/// <item>第 3 到 8 行：我的英雄、技能、武器，对方的英雄、技能、武器（没有的那一行留空）。</item>
/// <item>第 9 行：我的卡组（新，种类 16）：原型序号在 <see cref="Deck"/>（牌表不在统计文件里是 -1），
/// 牌数和单卡最多几张在 <see cref="Num"/>。</item>
/// <item>候选卡组，固定 <see cref="MaxCandidates"/> 行：对方职业在环境统计文件里的全部原型，次序同文件的 archetypes
/// （见 <see cref="Archetypes"/>）。身份在 <see cref="Deck"/>，第一格是占比，第 2 到 4 格是对方公开的牌对这套牌表的
/// 匹配、排除、未见，第五格是对这套的原型后验（<see cref="Archetypes.Belief"/>，万分比）。不足的行补空。</item>
/// <item>手牌，从左到右，<see cref="Hand"/> 行。</item>
/// <item>我的随从、对方的随从，从左到右，<see cref="Mine"/>、<see cref="Theirs"/> 行。</item>
/// <item>激活计数，固定 <see cref="ActivationRows"/> 行：我这回合答过的、由场上实体引出的选择数（路线 A 0.2(a)）。</item>
/// <item>计数，<see cref="Counts"/> 行：一张卡在一个区域里有几张，一行一个，按卡牌序号升序；后 14 格带这张卡的内容。</item>
/// </list>
/// <para>合法动作单独成张量：<see cref="ActionCount"/> 行，每行 <see cref="Width"/> 个数（排法同旧的动作行），
/// 卡在 <see cref="ActionCard"/>/<see cref="ActionCard2"/>。换牌的决定是 0 行。</para>
/// <para>每一行：<see cref="Card"/> 是这张卡在词表里的序号（没有卡是 -1），<see cref="Card2"/> 是动作行的第二张卡
/// （目标、选项、泰坦的技能），<see cref="Deck"/> 是这一行的原型序号（候选行、我的卡组行之外是 -1），<see cref="Num"/> 是
/// <see cref="Width"/> 个数，各段有自己的排法，写在各个编行的方法上。所有的数都放得进 16 位整数。</para>
/// </summary>
[Flags]
public enum ObservationOverflow
{
    None = 0,
    HandLimit = 1 << 0,
    MyBoardLimit = 1 << 1,
    TheirBoardLimit = 1 << 2,
    CountLimit = 1 << 3,
    ActionLimit = 1 << 4,
    RowLimit = 1 << 5
}

public sealed class Observation
{
    public const int Width = 16;
    /// <summary>全局一行加两边的英雄、技能、武器。</summary>
    public const int HeadRows = 7;
    /// <summary>候选卡组的行数：一个职业的原型多于这个数时 <see cref="Archetypes.Load"/> 直接报错，不截断。</summary>
    public const int MaxCandidates = 8;
    /// <summary>两行资源（新）：我的、对方的。</summary>
    public const int ResourceRows = 2;
    /// <summary>我的卡组（新）：一行。</summary>
    public const int OwnDeckRows = 1;
    /// <summary>头部（全局、资源、英雄、我的卡组）加三行候选卡组。</summary>
    public const int FixedRows = HeadRows + ResourceRows + OwnDeckRows + MaxCandidates;
    /// <summary>激活计数行的行数（恒为 1）。</summary>
    public const int ActivationRows = 1;
    public const int MaxHand = 10, MaxBoard = 7, MaxCounts = 128, MaxActions = 512;
    /// <summary>状态行的上限（动作不占行）：18 固定行 + 手牌 + 两边场面 + 激活 + 计数。</summary>
    public const int MaxRows = FixedRows + MaxHand + MaxBoard * 2 + ActivationRows + MaxCounts;
    /// <summary>卡组画像的长度：49 个数 + 尾部 3 个 0（见 <see cref="Archetypes.Profile"/>）。</summary>
    public const int ProfileLen = 52;
    public const int None = -1;

    // 行的种类：全局和英雄各行是 0 到 6（种类=种类号，不是行号）；候选行和激活计数行是 12、13，接在旧种类后面，
    // 旧种类的值不动；资源两行、我的卡组行是 14、15、16。旧的种类 11（动作行）随动作成张量而消失。
    public const int KindGlobal = 0, KindMyHero = 1, KindMyPower = 2, KindMyWeapon = 3, KindTheirHero = 4, KindTheirPower = 5,
        KindTheirWeapon = 6, KindHand = 7, KindMyMinion = 8, KindTheirMinion = 9, KindCount = 10,
        KindCandidate = 12, KindActivation = 13, KindMyResource = 14, KindTheirResource = 15, KindOwnDeck = 16;

    // 计数行的区域
    public const int ZoneMyDeck = 1, ZoneMyGraveyard = 2, ZoneTheirGraveyard = 3, ZoneMyDiscarded = 4, ZoneMyPlayed = 5,
        ZoneTheirPlayed = 6, ZoneMySecrets = 7, ZoneOriginalDeck = 8;

    /// <summary>Bytes() 里一行占的字节：卡牌序号和第二张卡各 4 个，deck 4 个，数 16 个各 2 个。</summary>
    public static readonly int RowStride = 8 + Width * 2 + 4;

    public int[] Card { get; private set; }
    public int[] Card2 { get; private set; }
    /// <summary>每一行的原型序号（候选行、我的卡组行之外是 -1）。网络按它取原型的向量，训练器从样本文件重建这个张量。</summary>
    public int[] Deck { get; private set; }
    public short[] Num { get; private set; }      // 行优先，每行 Width 个
    public int[] HandIds { get; private set; }    // 手牌各行的实体号，和手牌的行一一对应
    public int Hand { get; private set; }
    public int Mine { get; private set; }
    public int Theirs { get; private set; }
    public int Counts { get; private set; }
    /// <summary>这是一次换牌决定：手牌段是发到的牌，动作张量是 0 行。</summary>
    public bool Mulligan { get; private set; }
    /// <summary>合法动作单独成张量：动作的行数（换牌是 0），卡在 <see cref="ActionCard"/>/<see cref="ActionCard2"/>，
    /// 每行 <see cref="Width"/> 个数在 <see cref="ActionNum"/>（排法同旧的动作行）。超过 <see cref="MaxActions"/> 的决定
    /// 只留前 <see cref="MaxActions"/> 个并计数（诊断，不是门：价值不读动作，策略只给留下的打分）。</summary>
    public int ActionCount { get; private set; }
    public int[] ActionCard { get; private set; }
    public int[] ActionCard2 { get; private set; }
    public short[] ActionNum { get; private set; }
    /// <summary>我的牌表的画像（<see cref="ProfileLen"/> 个数，Build 算好存住，给样本的 writer 用）：
    /// 调用方传了就用传的（重演转样本从记录的内嵌牌表算），没传就 <see cref="Archetypes.ProfileOf"/> 现算。</summary>
    public short[] MineProfile { get; private set; }
    /// <summary>输入中有信息因固定容量而被截断；每种各占一位，给诊断用。各调用方按自己的需要挑原因。</summary>
    public ObservationOverflow OverflowReasons { get; private set; }
    /// <summary>观察里 id 非空但词表外的行数（状态行加动作行）：①类词表缺失的判点——这些行写 -1，网络看不见它们。
    /// 0 = 词表全覆盖。</summary>
    public int UnindexedCards { get; private set; }
    /// <summary>词表外的卡牌 ID（去重，最多 8 个；诊断和 proof 读）。</summary>
    public IReadOnlyList<string> UnindexedIds { get; private set; } = Array.Empty<string>();
    /// <summary>与旧语义一致：只有动作段被截断才算——NeuralPolicy、Samples、dump-model 都以它为门，
    /// 换牌之外的段（计数、行数）截断只是记录，不改变调用方行为（proofs pin 这一点）。</summary>
    public bool Overflow => (OverflowReasons & ObservationOverflow.ActionLimit) != 0;

    public int Rows => Card.Length;
    public int CountStart => FixedRows + Hand + Mine + Theirs + ActivationRows;

    /// <summary>某一行的第 slot 个数（从 0 数）。</summary>
    public int Num1(int row, int slot) => Num[row * Width + slot];

    public int Kind(int row)
    {
        if (row == 0) return KindGlobal;
        if (row <= ResourceRows) return KindMyResource + row - 1;              // 第 1、2 行：我的资源、对方的资源
        if (row < HeadRows + ResourceRows) return row - ResourceRows;          // 第 3 到 8 行：英雄、技能、武器
        if (row < FixedRows - MaxCandidates) return KindOwnDeck;               // 第 9 行：我的卡组
        if (row < FixedRows) return KindCandidate;                             // 第 10 到 17 行：候选卡组
        row -= FixedRows;
        if (row < Hand) return KindHand;
        row -= Hand;
        if (row < Mine) return KindMyMinion;
        row -= Mine;
        if (row < Theirs) return KindTheirMinion;
        row -= Theirs;
        if (row < ActivationRows) return KindActivation;
        row -= ActivationRows;
        return KindCount;
    }

    /// <summary>全部内容接成一串字节，用来比对两个局面是不是编成了同一个样子。</summary>
    public byte[] Bytes()
    {
        var bytes = new byte[Card.Length * RowStride];
        for (int row = 0; row < Card.Length; row++)
        {
            BitConverter.GetBytes(Card[row]).CopyTo(bytes, row * RowStride);
            BitConverter.GetBytes(Card2[row]).CopyTo(bytes, row * RowStride + 4);
            BitConverter.GetBytes(Deck[row]).CopyTo(bytes, row * RowStride + 8);
            for (int slot = 0; slot < Width; slot++)
                BitConverter.GetBytes(Num[row * Width + slot]).CopyTo(bytes, row * RowStride + 12 + slot * 2);
        }
        return bytes;
    }

    /// <summary>一行的写法，给日志和检查用。</summary>
    public string Describe(int row)
    {
        string card = Card[row] < 0 ? "-" : CardIndex.Ids[Card[row]];
        string card2 = Card2[row] < 0 ? "" : "/" + CardIndex.Ids[Card2[row]];
        string deck = Deck[row] < 0 ? "" : "/" + Archetypes.Table[Deck[row]].Name;
        var numbers = new int[Width];
        for (int slot = 0; slot < Width; slot++) numbers[slot] = Num[row * Width + slot];
        return $"row {row} kind {Kind(row)} {card}{card2}{deck} [{string.Join(",", numbers)}]";
    }

    private static short Clip(int value) => (short)Math.Clamp(value, short.MinValue, short.MaxValue);

    private static int Flag(bool value) => value ? 1 : 0;

    /// <summary>
    /// 编一个决定。legal 是这个玩家此刻的合法清单（只进动作张量，不占状态行）；mineProfile 传了就用传的
    /// （重演转样本从记录的内嵌牌表算画像），没传就 <see cref="Archetypes.ProfileOf"/> 取开局画像，缺失时按可见牌估算。
    /// </summary>
    public static Observation Build(Game game, Controller me, IReadOnlyList<PlayerTask> legal, short[] mineProfile = null)
    {
        Controller them = me.Opponent;
        var cards = new List<int>(128);
        var cards2 = new List<int>(128);
        var decks = new List<int>(128);
        var nums = new List<short>(128 * Width);
        var handIds = new List<int>(MaxHand);
        var n = new short[Width];

        void Add(int card, int card2, int deck = None)
        {
            cards.Add(card);
            cards2.Add(card2);
            decks.Add(deck);
            nums.AddRange(n);
            Array.Clear(n);
        }

        bool mulligan = me.Choice?.ChoiceType == ChoiceType.MULLIGAN;
        var observation = new Observation { Mulligan = mulligan, MineProfile = mineProfile ?? Archetypes.ProfileOf(me) };
        // 词表外的卡（运行时定义、facts 没行的）：序号 -1 并计一次词表缺失，ID 留前 8 个给诊断；排序仍按原序号。
        var unindexedIds = new List<string>();
        int unindexed = 0;
        int Idx(string id)
        {
            if (id == null) return None;
            int at = CardIndex.Of(id);
            if (at < 0)
            {
                unindexed++;
                if (unindexedIds.Count < 8 && !unindexedIds.Contains(id)) unindexedIds.Add(id);
            }
            return at;
        }

        // 第 0 行：回合、先后手；我的场面攻击力、对方的场面攻击力、我能不能打死对方、对方能不能打死我（见 BoardAttack / Lethal），
        // 我的手牌数、牌库数、奥秘数，对方的法力（轮到对方时是现值，否则是下一回合的预估，见 NextTurnMana），对方的水晶数、
        // 手牌数、牌库数、奥秘数，对方的致死（13），两边的随从数。资源行已经有的数不再重复。
        bool myTurn = game.CurrentPlayer.PlayerId == me.PlayerId;
        n[0] = Clip(game.Turn);
        n[1] = (short)Flag(game.FirstPlayer == me);
        n[2] = Clip(BoardAttack(me, myTurn));
        n[3] = Clip(BoardAttack(them, !myTurn));
        n[4] = (short)Flag(Lethal(me, them, myTurn));
        n[5] = Clip(me.HandZone.Count);
        n[6] = Clip(me.DeckZone.Count);
        n[7] = Clip(me.SecretZone.Count);
        n[8] = Clip(myTurn ? NextTurnMana(them) : them.RemainingMana);
        n[9] = Clip(them.BaseMana);
        n[10] = Clip(them.HandZone.Count);
        n[11] = Clip(them.DeckZone.Count);
        n[12] = Clip(them.SecretZone.Count);
        n[13] = (short)Flag(Lethal(them, me, !myTurn));
        n[14] = Clip(me.BoardZone.Count);
        n[15] = Clip(them.BoardZone.Count);
        Add(None, None);

        // 第 1、2 行：我的资源、对方的资源（护甲、疲劳、过载、尸体、法力——都是客户端摆在对方面前的公开数）。
        // 不轮到谁，谁的法力、过载就按下一回合的预估写（对手回合里的 RemainingMana/OverloadLocked 是上一回合的旧值）。
        ResourceRow(me, myTurn, n);
        // 我的资源行 10–15：手里现在出得起的张数、费用不过水晶数的、贵过下一回合水晶数加一的、最贵、最便宜、引擎判可打出的张数。
        // 最贵/最便宜用 -1 当「还没见过」的哨兵：0 是真实费用（0 费牌），拿 0 当初值会把真 0 覆成后面的牌（proof 的 Wisp/无面）。
        int affordable = 0, withinBase = 0, beyondNext = 0, maxCost = -1, minCost = -1, playable = 0;
        foreach (IPlayable held in me.HandZone)
        {
            int cost = held.Cost;
            if (cost <= me.RemainingMana) affordable++;
            if (cost <= me.BaseMana) withinBase++;
            if (cost > Math.Min(10, me.BaseMana + 1)) beyondNext++;
            if (maxCost < 0 || cost > maxCost) maxCost = cost;
            if (minCost < 0 || cost < minCost) minCost = cost;
            if (held.IsPlayableByPlayer) playable++;
        }
        n[10] = Clip(affordable);
        n[11] = Clip(withinBase);
        n[12] = Clip(beyondNext);
        n[13] = Clip(Math.Max(0, maxCost));
        n[14] = Clip(Math.Max(0, minCost));
        n[15] = Clip(playable);
        Add(None, None);
        ResourceRow(them, !myTurn, n); Add(None, None);

        HeroRow(me.Hero, n); Add(Idx(me.Hero.Card.Id), None);
        PowerRow(me.Hero.HeroPower, n); Add(Idx(me.Hero.HeroPower?.Card.Id), None);
        BladeRow(me.Hero.Weapon, n); Add(Idx(me.Hero.Weapon?.Card.Id), None);
        HeroRow(them.Hero, n); Add(Idx(them.Hero.Card.Id), None);
        PowerRow(them.Hero.HeroPower, n); Add(Idx(them.Hero.HeroPower?.Card.Id), None);
        BladeRow(them.Hero.Weapon, n); Add(Idx(them.Hero.Weapon?.Card.Id), None);

        // 我的卡组行：原型序号（Archetypes.OwnDeck 按版本牌表的多重集匹配——近似，见那里）、牌数、单卡最多几张（1 即高地）。
        (int ownArch, int ownSize, int ownCopies) = Archetypes.OwnDeck(me);
        n[0] = Clip(ownSize);
        n[1] = Clip(ownCopies);
        Add(None, None, ownArch);

        // 候选卡组行：对方职业在统计文件里的全部原型，次序同文件（多的原型装载时已报错，这里不会超过八行）。
        // 匹配/排除/未见三个数只来自对方公开的牌（打过的牌和墓地），且只数候选牌表并集里有的卡——衍生牌、偷来的牌不数；
        // 第五格是贝叶斯后验（Archetypes.Belief：先验是占比，公开的牌打分，softmax 归一化，万分比）；
        // 6–11 格是对手时钟曲线（SOLOSTONE_OPP_CLOCK 开，缺省关，见 Archetypes.TurnClock）。
        // 换牌时什么都不公开，三个数都是 0，后验就是归一化的先验——模型据此学按职业的先验。
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(them.Hero.Card.Class);
        List<string> publicIds = null;
        HashSet<string> union = null;
        if (!mulligan && candidates.Count != 0)
        {
            publicIds = Archetypes.PublicIds(them);
            union = new HashSet<string>(candidates.SelectMany(entry => entry.CardIds));
        }
        double[] belief = Archetypes.Belief(candidates, publicIds);
        for (int i = 0; i < MaxCandidates; i++)
        {
            Archetypes.Entry entry = i < candidates.Count ? candidates[i] : null;
            if (entry != null)
            {
                n[0] = (short)entry.Share;
                if (publicIds != null)
                {
                    int match = 0;
                    foreach (string id in publicIds) if (entry.Contains(id)) match++;
                    n[1] = Clip(match);
                    n[2] = Clip(publicIds.Count(id => union.Contains(id)) - match);
                    n[3] = Clip(entry.CardIds.Count(id => !publicIds.Contains(id)));
                }
                n[4] = Clip((int)Math.Round(belief[i] * 10000));
                // 对手时钟曲线（SOLOSTONE_OPP_CLOCK 开；缺省关时这六格恒零，观测与没有这特征时逐位一致）：
                // 6–8 格 p25/p50/p75（回合数，装载时已 Clip 0–99）、9、10 格 19 回合内 / 30 回合未结束的占比
                // （万分比，与第 5 格 belief 同口径）、11 格 has_curve。目录没这条原型的行六格全零（n 已被 Add 清零，
                // 不写即全零，has_curve=0 就是「无先验」的位）。换牌期照常写——那时 belief 退化为先验，曲线正是
                // 唯一可用的对手时序先验。
                if (Archetypes.OppClock && entry.Clock.HasCurve)
                {
                    n[6] = (short)entry.Clock.P25;
                    n[7] = (short)entry.Clock.P50;
                    n[8] = (short)entry.Clock.P75;
                    n[9] = (short)entry.Clock.Le19Share;
                    n[10] = (short)entry.Clock.Ge30Share;
                    n[11] = 1;
                }
            }
            Add(None, None, entry != null ? Archetypes.IndexOf(entry.Name) : None);
        }

        // 手牌，从左到右。换牌时发到的牌列在换牌的选项里。
        List<IPlayable> hand = mulligan
            ? me.Choice.Choices.Select(id => game.IdEntityDic.TryGetValue(id, out IPlayable dealt) ? dealt : null).Where(e => e != null).ToList()
            : me.HandZone.ToList();
        hand.Sort((a, b) => a.ZonePosition.CompareTo(b.ZonePosition));
        if (hand.Count > MaxHand) observation.OverflowReasons |= ObservationOverflow.HandLimit;
        foreach (IPlayable held in hand.Take(MaxHand))
        {
            EntityRow(held, n);
            Add(Idx(held.Card.Id), None);
            handIds.Add(held.Id);
        }
        observation.Hand = handIds.Count;

        if (me.BoardZone.Count > MaxBoard) observation.OverflowReasons |= ObservationOverflow.MyBoardLimit;
        if (them.BoardZone.Count > MaxBoard) observation.OverflowReasons |= ObservationOverflow.TheirBoardLimit;
        foreach (Minion minion in me.BoardZone.Take(MaxBoard)) { EntityRow(minion, n); Add(Idx(minion.Card.Id), None); observation.Mine++; }
        foreach (Minion minion in them.BoardZone.Take(MaxBoard)) { EntityRow(minion, n); Add(Idx(minion.Card.Id), None); observation.Theirs++; }

        // 激活计数：我这回合答过的、由场上实体引出的选择数（路线 A 0.2(a)），单独一行放在对方随从之后、计数段之前。
        n[0] = Clip(me[AnsweredChoicesRules.AnsweredBoardChoices]);
        Add(None, None);

        // 计数：只数看得到内容的区域（对手只给墓地和打过的牌），后 14 格带这张卡的内容（见 CountRow）。
        var grouped = new List<((int Zone, string Id) Key, int Count)>(64);
        var at = new Dictionary<(int, string), int>();
        foreach (var (zone, id, _) in Archetypes.ObservableIds(me))
        {
            if (id == null) continue;
            var key = (zone, id);
            if (at.TryGetValue(key, out int index)) grouped[index] = (key, grouped[index].Count + 1);
            else { at[key] = grouped.Count; grouped.Add((key, 1)); }
        }
        int counted = 0;
        foreach (var ((zone, id), count) in grouped.OrderBy(pair => pair.Key.Zone).ThenBy(pair => CardIndex.Of(pair.Key.Id)))
        {
            if (counted >= MaxCounts)
            {
                observation.OverflowReasons |= ObservationOverflow.CountLimit;
                break;
            }
            CountRow(Cards.FromId(id), zone, count, n);
            Add(Idx(id), None);
            counted++;
        }
        // 保留所有实时区域，剩余行能放下完整的原始牌表才追加，避免尾部截断形成有偏的卡牌集合。
        var original = Archetypes.OriginalRows(me);
        if (original.Length <= MaxCounts - counted)
        {
            foreach (var (card, copies) in original)
            {
                CountRow(card < 0 ? null : Cards.FromId(CardIndex.Ids[card]), ZoneOriginalDeck, copies, n);
                Add(card, None);
                counted++;
            }
        }
        observation.Counts = counted;

        // 合法动作单独成张量，不再占状态行。换牌的决定不带动作：它的答案记成手牌各行的「留 / 不留」。
        if (mulligan)
        {
            observation.ActionCard = Array.Empty<int>();
            observation.ActionCard2 = Array.Empty<int>();
            observation.ActionNum = Array.Empty<short>();
        }
        else
        {
            int opened = Runner.Pending(game)?.SourceId ?? me.Choice?.SourceId ?? 0;
            IPlayable opener = opened != 0 && game.IdEntityDic.TryGetValue(opened, out IPlayable asking) ? asking : null;
            int count = Math.Min(legal.Count, MaxActions);
            var actionCard = new int[count];
            var actionCard2 = new int[count];
            var actionNum = new short[count * Width];
            for (int i = 0; i < count; i++)
            {
                (string acting, string second) = ActionRow(game, me, legal[i], opener, n);
                actionCard[i] = Idx(acting);
                actionCard2[i] = Idx(second);
                n.CopyTo(actionNum, i * Width);
                Array.Clear(n);
            }
            observation.ActionCard = actionCard;
            observation.ActionCard2 = actionCard2;
            observation.ActionNum = actionNum;
            observation.ActionCount = count;
            if (legal.Count > MaxActions) observation.OverflowReasons |= ObservationOverflow.ActionLimit;
        }

        if (cards.Count > MaxRows) observation.OverflowReasons |= ObservationOverflow.RowLimit;
        observation.Card = cards.ToArray();
        observation.Card2 = cards2.ToArray();
        observation.Deck = decks.ToArray();
        observation.Num = nums.ToArray();
        observation.HandIds = handIds.ToArray();
        observation.UnindexedIds = unindexedIds;
        observation.UnindexedCards = unindexed;
        return observation;
    }

    /// <summary>一个座位的场面攻击力：能攻击的随从的攻击合计（沉睡、冻结、攻击 0 的不算；轮到它时还要没用过），英雄带着
    /// 武器再加武器的攻击。现在 = 轮到这个座位（只算这回合还能出手的），下一回合 = 不看过用过。</summary>
    private static int BoardAttack(Controller side, bool now)
    {
        int sum = 0;
        foreach (Minion minion in side.BoardZone)
            if (!minion.IsDormant && !minion.IsFrozen && minion.AttackDamage > 0 && (!now || !minion.IsExhausted))
                sum += minion.AttackDamage;
        if (side.Hero.Weapon != null && side.Hero.Weapon.AttackDamage > 0 && (!now || !side.Hero.IsExhausted))
            sum += side.Hero.Weapon.AttackDamage;
        return sum;
    }

    /// <summary>这个座位的场面攻击力能不能越过嘲讽打死对方英雄（对方场上有嘲讽就不算；看英雄的生命加护甲）。</summary>
    private static bool Lethal(Controller side, Controller other, bool now)
    {
        foreach (Minion minion in other.BoardZone)
            if (minion.HasTaunt && !minion.IsDormant) return false;
        return BoardAttack(side, now) >= other.Hero.Health + other.Hero.Armor;
    }

    /// <summary>一个座位下一回合开始时的剩余法力：水晶数加一（至多 10）减去这回合欠的过载（回合开始时过载锁上、
    /// 用掉的和临时法力清零，见 Game.MainRessources）。</summary>
    private static int NextTurnMana(Controller player) =>
        Math.Max(0, Math.Min(10, player.BaseMana + 1) - player.OverloadOwed);

    /// <summary>
    /// 一行资源（我的、对方的）：0 护甲（Character.Armor），1 疲劳计数（Hero.Fatigue：已经疲劳过的次数，
    /// 上一次疲劳打了这么多点，下一次是它加一——Actions/Draw.cs），2 欠的过载（下一回合才锁上的那部分，
    /// Controller.OverloadOwed），3 已锁的过载（Controller.OverloadLocked），4 尸体（控制者身上的 CORPSES，
    /// 见 Actions/CorpseRules.cs），5 水晶数（BaseMana），6 剩余法力（RemainingMana），7 临时法力（TemporaryMana），
    /// 8 本局用掉的尸体（CORPSES_SPENT_THIS_GAME），9 本局锁过的法力合计（OverloadThisGame）；
    /// 对方那行的 10–15 为 0，我这行由 Build 填手牌的可打性。
    /// 两边都编：护甲、疲劳、过载、尸体都是客户端摆在对方面前的公开数；尸体的可见性按 wiki 的 Corpse 页核实过
    /// （死骑的计数随时可见，别的职业出了死骑牌才显示，总数等于对面公开的随从死亡数）——两格都是
    /// 公开信息，对方的两格编真值，不写 0。
    /// 轮到这个座位（now）时 3、6、7 是现值；不轮到时它上一回合的剩余法力和已锁过载是旧值，按下一回合开局写：
    /// 6 是水晶数加一减欠的过载（<see cref="NextTurnMana"/>），3 是欠的过载（开局锁上），7 是 0（开局清零）。
    /// </summary>
    private static void ResourceRow(Controller player, bool now, short[] n)
    {
        Hero hero = player.Hero;
        n[0] = Clip(hero.Armor);
        n[1] = Clip(hero.Fatigue);
        n[2] = Clip(player.OverloadOwed);
        n[3] = Clip(now ? player.OverloadLocked : player.OverloadOwed);
        n[4] = Clip(player[GameTag.CORPSES]);
        n[5] = Clip(player.BaseMana);
        n[6] = Clip(now ? player.RemainingMana : NextTurnMana(player));
        n[7] = Clip(now ? player.TemporaryMana : 0);
        n[8] = Clip(player[GameTag.CORPSES_SPENT_THIS_GAME]);
        n[9] = Clip(player.OverloadThisGame);
    }

    /// <summary>
    /// 一张卡的定义的关键字位（实体行第 6 格和计数行第 7 格同一套，共享这一个源头）：嘲讽 1、圣盾 2、潜行 8、
    /// 亡语 32、战吼 64、奥秘 128、突袭 256、冲锋 512、风怒 1024、剧毒 2048、吸血 4096、复生 8192、传说 16384。
    /// 冻结 4 和被沉默 16 是场上随从的状态，卡的定义里没有（实体行自己另加）；计数行按定义读，这两位恒 0。
    /// 16 位放不进一个 16 位有符号的 short：行里拆成低 8 位（第 6 格）和高 8 位（右移 8，实体行第 13 格、计数行第 12 格）。
    /// </summary>
    internal static int KeywordBits(Card card) =>
        Flag(card.Taunt) * 1 | Flag(card.DivineShield) * 2 | Flag(card.Stealth) * 8
        | Flag(card.Deathrattle) * 32 | Flag(card[GameTag.BATTLECRY] == 1) * 64 | Flag(card.IsSecret) * 128
        | Flag(card.Rush) * 256 | Flag(card.Charge) * 512 | Flag(card.Windfury) * 1024 | Flag(card.Poisonous) * 2048
        | Flag(card.LifeSteal) * 4096 | Flag(card[GameTag.REBORN] == 1) * 8192 | Flag(card[GameTag.ELITE] == 1) * 16384;

    /// <summary>
    /// 一个实体的一行（手牌、场上的随从、英雄、技能）：
    /// 0 卡的类型，1 职业，2 费用（手里和技能是现在的费用），3 攻击，4 生命，5 生命上限（受到的伤害是 5 减 4），
    /// 6 关键字的低 8 位（嘲讽 1、圣盾 2、冻结 4、潜行 8、被沉默 16、亡语 32、战吼 64、奥秘 128），13 关键字的高 8 位
    /// （突袭 256、冲锋 512、风怒 1024、剧毒 2048、吸血 4096、复生 8192、传说 16384 各右移 8；不在场上的实体从
    /// <see cref="KeywordBits"/> 的定义位起，场上的随从读现在的值，加上的、被沉默的都对），
    /// 7 状态（免疫 1、沉睡 2、用过了 4、现在能行动 8、待销毁 16、在手里并且出得起 32、现在能打出 64、带着武器 128、
    /// 带着附魔 2048——只放随局面变的战术位；卡的类型（法术、武器、地标）第 0 格已有，可收集、引擎有行为、多职业是卡的常量，不进观测），
    /// 8 位置（手牌和场面从左数，从 1 起），9 这回合行动过几次（随从的攻击、技能的使用），10 古神用过的技能（四位），
    /// 11 古神现在能不能激活，12 种族，14 卡牌本来的费用，15 英雄技能的伤害加成（英雄行）或法强（随从行）。
    /// </summary>
    private static void EntityRow(IPlayable entity, short[] n)
    {
        Card card = entity.Card;
        var minion = entity as Minion;
        var hero = entity as Hero;
        var power = entity as HeroPower;
        var character = entity as Character;
        bool onBoard = minion != null && minion.Zone != null && minion.Zone.Type == Zone.PLAY;
        bool inHand = entity.Zone != null && entity.Zone.Type == Zone.HAND;
        n[0] = (short)card.Type;
        n[1] = (short)card.Class;
        n[2] = Clip(entity.Cost);
        if (character != null)
        {
            n[3] = Clip(character.AttackDamage);
            n[4] = Clip(character.Health);
            n[5] = Clip(character.BaseHealth);
        }
        // 场上的随从读现在的值（加上的、被沉默的都对）；不在场上的从卡的定义起（KeywordBits），实体上另有的一起并上。
        int keyword = minion != null
            ? Flag(minion.HasTaunt) * 1 | Flag(minion.HasDivineShield) * 2 | Flag(character.IsFrozen) * 4 | Flag(minion.HasStealth) * 8
                | Flag(minion.IsSilenced) * 16 | Flag(minion.HasDeathrattle) * 32 | Flag(minion.HasBattleCry) * 64 | Flag(card.IsSecret) * 128
                | Flag(minion.IsRush) * 256 | Flag(minion.HasCharge) * 512 | Flag(character.HasWindfury) * 1024
                | Flag(minion.Poisonous) * 2048 | Flag(minion.HasLifeSteal) * 4096 | Flag(entity[GameTag.REBORN] == 1) * 8192
                | Flag(card[GameTag.ELITE] == 1) * 16384
            : KeywordBits(card)
                | Flag(character?.IsFrozen == true) * 4 | Flag(entity.HasDeathrattle) * 32
                | Flag(character?.HasWindfury == true) * 1024 | Flag(entity.HasLifeSteal) * 4096
                | Flag(entity[GameTag.REBORN] == 1) * 8192;
        n[6] = Clip(keyword & 255);
        n[13] = Clip(keyword >> 8);
        bool acts = onBoard && minion.CanAttack || hero != null && hero.CanAttack
            || power != null && !power.IsExhausted && power.Cost <= entity.Controller.RemainingMana;
        n[7] = Clip(Flag(character?.IsImmune == true) * 1 | Flag(minion?.IsDormant == true) * 2 | Flag(entity.IsExhausted) * 4 | Flag(acts) * 8
            | Flag(entity.ToBeDestroyed) * 16 | Flag(inHand && entity.Cost <= entity.Controller.RemainingMana) * 32 | Flag(entity.IsPlayableByPlayer) * 64
            | Flag(hero?.Weapon != null) * 128
            | Flag(entity.AppliedEnchantments != null && entity.AppliedEnchantments.Count != 0) * 2048);
        n[8] = Clip(entity.ZonePosition);
        n[9] = Clip(minion != null ? minion.NumAttacksThisTurn : power != null ? entity.Controller.HeroPowerActivationsThisTurn : 0);
        n[10] = Clip(minion != null ? OldGodRules.UsedAbilities(minion) : 0);
        n[11] = (short)Flag(onBoard && OldGodRules.CanActivate(minion.Controller, minion));
        n[12] = Clip(card[GameTag.CARDRACE]);
        n[14] = Clip(card.Cost);
        n[15] = Clip(hero != null ? hero.HeroPowerDamage : onBoard ? minion.SpellPower : 0);
    }

    /// <summary>
    /// 计数行的一行（一张卡在一个区域里的合计）：0 区域、1 张数照旧；后 14 格带这张卡的内容（读卡的定义）：
    /// 2 卡的类型（CARDTYPE），3 职业，4 费用，5 攻击，6 生命（武器是耐久），7 关键字位的低 8 位（和实体行第 6 格同一套，
    /// <see cref="KeywordBits"/>），8 种族，9 传说（RARITY == LEGENDARY），10 可收集，11 引擎有行为（Implemented），
    /// 12 关键字位的高 8 位，13–15 为 0。
    /// </summary>
    private static void CountRow(Card card, int zone, int count, short[] n)
    {
        n[0] = (short)zone;
        n[1] = Clip(count);
        if (card == null) return;
        n[2] = (short)card.Type;
        n[3] = (short)card.Class;
        n[4] = Clip(card.Cost);
        n[5] = Clip(card[GameTag.ATK]);
        n[6] = Clip(card[GameTag.HEALTH]);
        int keyword = KeywordBits(card);
        n[7] = Clip(keyword & 255);
        n[8] = Clip(card[GameTag.CARDRACE]);
        n[9] = (short)Flag(card.Rarity == Rarity.LEGENDARY);
        n[10] = (short)Flag(card.Collectible);
        n[11] = (short)Flag(card.Implemented);
        n[12] = Clip(keyword >> 8);
    }

    private static void HeroRow(Hero hero, short[] n) => EntityRow(hero, n);

    private static void PowerRow(HeroPower power, short[] n)
    {
        if (power != null) EntityRow(power, n);
    }

    /// <summary>武器行：攻击、耐久、耐久上限；关键字位（风怒、剧毒、吸血都是高位）按实体行的拆法放在 13 格（右移 8），
    /// 6 格是 0；没有武器时整行留空。</summary>
    private static void BladeRow(Weapon weapon, short[] n)
    {
        if (weapon == null) return;
        n[0] = (short)weapon.Card.Type;
        n[1] = (short)weapon.Card.Class;
        n[2] = Clip(weapon.Card.Cost);
        n[3] = Clip(weapon.AttackDamage);
        n[4] = Clip(weapon.Durability);
        n[5] = Clip(weapon.Card[GameTag.HEALTH]);
        n[13] = Clip((Flag(weapon.Card[GameTag.WINDFURY] == 1 || weapon.Card[GameTag.MEGA_WINDFURY] == 1) * 1024
            | Flag(weapon.Poisonous || weapon.Card.Poisonous) * 2048 | Flag(weapon.HasLifeSteal || weapon.Card.LifeSteal) * 4096) >> 8);
        n[8] = 1;
        n[14] = Clip(weapon.Card.Cost);
    }

    /// <summary>动作行里的关键字，压成 16 位：亡语 1、嘲讽 2、圣盾 4、冻结 8、被沉默 16、现在能攻击 32、用过了 64、古神用过的技能乘 128。</summary>
    private static short Marks(IPlayable entity)
    {
        if (entity is not Minion minion) return (short)(entity is Hero hero && hero.IsFrozen ? 8 : 0);
        int marks = Flag(minion.HasDeathrattle) * 1 | Flag(minion.HasTaunt) * 2 | Flag(minion.HasDivineShield) * 4 | Flag(minion.IsFrozen) * 8
            | Flag(minion.IsSilenced) * 16 | Flag(minion.CanAttack) * 32 | Flag(minion.IsExhausted) * 64;
        return Clip(marks | OldGodRules.UsedAbilities(minion) * 128);
    }

    /// <summary>一个实体和做决定的人的关系：0 没有，1 我的手牌，2 我的随从，3 我的英雄，4 对方的随从，5 对方的英雄，7 别的（技能牌、发现的选项、不在场上的）。</summary>
    private static int Relation(Controller me, IPlayable entity)
    {
        if (entity == null) return 0;
        // 判「谁家的」按 PlayerId 不按引用：合法清单的任务绑着原局面实体、局面本身可能是那份局面的快照克隆
        // （采样钩子的决定带快照、重试路径的 walked 也带），克隆保实体号不保对象引用。
        bool mine = entity.Controller.PlayerId == me.PlayerId;
        if (entity is Hero) return mine ? 3 : 5;
        if (entity is Minion && entity.Zone != null && entity.Zone.Type == Zone.PLAY) return mine ? 2 : 4;
        return mine && entity.Zone != null && entity.Zone.Type == Zone.HAND ? 1 : 7;
    }

    /// <summary>一个实体是谁的：0 没有，1 我，2 对方（按 PlayerId 判，见 <see cref="Relation"/> 的理由）。</summary>
    private static int Side(Controller me, IPlayable entity) =>
        entity == null ? 0 : entity.Controller.PlayerId == me.PlayerId ? 1 : 2;

    /// <summary>
    /// 动作的一行 16 个数（现在进 <see cref="ActionNum"/>，不再占状态行）：返回两张卡的 ID（<see cref="ActionCard"/> 是做出动作的那张卡
    /// （一个选择是选中的那张，发射星舰是那艘船），第二张是 <see cref="ActionCard2"/>（打谁、泰坦的哪个技能；一个选择是
    /// 引出这个选择的那张牌，比如恩佐斯的技能、要目标的法术）），词表序号由 Build 经 Idx 查（词表外的卡在那里计）。
    /// 0 动作的种类（引擎的编号加一），1 来源和我是什么关系（见 <see cref="Relation"/>），2 目标和我是什么关系，
    /// 3 来源的费用，4 来源的攻击，5 来源的生命，6 来源的关键字（见 <see cref="Marks"/>），7 目标的攻击，8 目标的生命，
    /// 9 目标的生命上限，10 目标的关键字，11 这一击能不能打死目标，12 攻击的一方能不能活着，13 二选一的下标或泰坦技能的下标，
    /// 14 目标是谁的，15 来源是谁的。
    /// </summary>
    private static (string Card, string Card2) ActionRow(Game game, Controller me, PlayerTask task, IPlayable opener, short[] n)
    {
        // 重演的合法动作仍引用执行中的实体，动作特征与状态行都从同一份动作前快照取。
        IPlayable AtDecision(IPlayable entity) => entity != null && game.IdEntityDic.TryGetValue(entity.Id, out var captured)
            ? captured : entity;
        IPlayable source = AtDecision(task.Source), picked = AtDecision(task.ActionTarget);
        Card sourceCard = source?.Card, pickedCard = picked?.Card;
        switch (task)
        {
            case ChooseTask choose:
                source = opener;
                sourceCard = opener?.Card;
                picked = choose.Choices.Count != 0 && game.IdEntityDic.TryGetValue(choose.Choices[0], out IPlayable option) ? option : null;
                pickedCard = picked?.Card;
                break;
            case TitanTask titan:
                picked = null;
                pickedCard = titan.Ability;
                n[13] = Clip(titan.Index);
                break;
            case LaunchStarshipTask ship:
                source = null;
                sourceCard = ship.Ship;
                break;
            case HeroPowerTask when source == null:
                source = me.Hero.HeroPower;
                sourceCard = source?.Card;
                break;
        }
        // 二选一的牌：打出去的是选中的那一张。
        if (task is PlayCardTask && task.ChooseOne != 0 && source?.ChooseOnePlayables is IPlayable[] options)
        {
            int at = task.ChooseOne - 1;
            if (at < 0 || at >= options.Length) at = task.ChooseOne;
            if (at >= 0 && at < options.Length) { source = options[at]; sourceCard = source.Card; }
            n[13] = Clip(task.ChooseOne);
        }
        n[0] = (short)((int)task.PlayerTaskType + 1);
        n[1] = (short)Relation(me, source);
        n[2] = (short)Relation(me, picked);
        if (source != null)
        {
            n[3] = Clip(source.Cost);
            if (source is Character attacker) { n[4] = Clip(attacker.AttackDamage); n[5] = Clip(attacker.Health); }
            n[6] = Marks(source);
        }
        if (picked is Character target)
        {
            n[7] = Clip(target.AttackDamage);
            n[8] = Clip(target.Health);
            n[9] = Clip(target is Minion defender ? defender.BaseHealth : target.Health + target.Damage);
            n[10] = Marks(target);
        }
        if (task.PlayerTaskType == PlayerTaskType.MINION_ATTACK && source is Minion mine && picked is Character enemy)
        {
            n[11] = (short)Flag(mine.AttackDamage >= enemy.Health + (enemy.HasDivineShield ? 999 : 0));
            n[12] = (short)Flag(enemy.AttackDamage < mine.Health && !(enemy is Minion venom && venom.Poisonous));
        }
        n[14] = (short)Side(me, picked);
        n[15] = (short)Side(me, source);
        return task is ChooseTask ? (pickedCard?.Id, sourceCard?.Id) : (sourceCard?.Id, pickedCard?.Id);
    }
}
