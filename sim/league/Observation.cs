using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// 词表：引擎的整张卡表，卡牌 ID 按字符序排好，一张卡的序号就是它在这个次序里的位置。
/// 样本文件里写的是这个序号，网络也按它取向量；训练器只在样本文件的开头读到这份次序，不需要引擎。
/// </summary>
public static class CardIndex
{
    private static readonly Lazy<string[]> Table = new(() => Cards.All.Select(card => card.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray());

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
/// 双方打过的牌、自己的奥秘是哪几张、双方的场面、英雄、技能、武器、法力、奥秘的张数、回合和先后手、
/// 对方职业的候选卡组（身份、占比，和对方公开的牌对上每套的几张）、我自己这回合答过的场上选择数。
/// 对手的手牌、对手牌库的内容和次序、对手的奥秘是哪一张都不读（候选卡组行只读对方打过的牌和墓地，它们是公开的）。
/// 训练那边的测试靠这一点：把这些暗牌任意打乱，输出必须一字不差。
/// <para>行的次序（各段的行数记在属性里，种类由此推出，不另存）：</para>
/// <list type="number">
/// <item>第 0 行：全局。</item>
/// <item>第 1 到 6 行：我的英雄、技能、武器，对方的英雄、技能、武器（没有的那一行留空）。</item>
/// <item>候选卡组，固定 <see cref="MaxCandidates"/> 行：对方职业在环境统计文件里的全部原型，次序同文件的 archetypes
/// （见 <see cref="Archetypes"/>）。身份在 <see cref="Deck"/>，第一格是占比，第 2 到 4 格是对方公开的牌对这套牌表的
/// 匹配、排除、未见，第五格是对这套的原型后验（<see cref="Archetypes.Belief"/>，万分比）。</item>
/// <item>手牌，从左到右，<see cref="Hand"/> 行。</item>
/// <item>我的随从、对方的随从，从左到右，<see cref="Mine"/>、<see cref="Theirs"/> 行。</item>
/// <item>激活计数，固定 <see cref="ActivationRows"/> 行：我这回合答过的、由场上实体引出的选择数（路线 A 0.2(a)）。</item>
/// <item>计数，<see cref="Counts"/> 行：一张卡在一个区域里有几张，一行一个，按卡牌序号升序。</item>
/// <item>合法动作，<see cref="Actions"/> 行，和合法清单的次序相同。换牌的决定不带这一段。</item>
/// </list>
/// <para>每一行：<see cref="Card"/> 是这张卡在词表里的序号（没有卡是 -1），<see cref="Card2"/> 是动作行的第二张卡
/// （目标、选项、泰坦的技能），<see cref="Deck"/> 是这一行的原型序号（候选行之外是 -1），<see cref="Num"/> 是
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
    public const int MaxCandidates = 3;
    /// <summary>头部加三行候选卡组。</summary>
    public const int FixedRows = HeadRows + MaxCandidates;
    /// <summary>激活计数行的行数（恒为 1）。</summary>
    public const int ActivationRows = 1;
    public const int MaxHand = 10, MaxBoard = 7, MaxCounts = 64, MaxActions = 96, MaxRows = 196;
    public const int None = -1;

    // 行的种类：0 到 6 是头部各行（种类=行号）；候选行和激活计数行是 12、13，接在旧种类后面，旧种类的值不动。
    public const int KindGlobal = 0, KindMyHero = 1, KindMyPower = 2, KindMyWeapon = 3, KindTheirHero = 4, KindTheirPower = 5,
        KindTheirWeapon = 6, KindHand = 7, KindMyMinion = 8, KindTheirMinion = 9, KindCount = 10, KindAction = 11,
        KindCandidate = 12, KindActivation = 13;

    // 计数行的区域
    public const int ZoneMyDeck = 1, ZoneMyGraveyard = 2, ZoneTheirGraveyard = 3, ZoneMyDiscarded = 4, ZoneMyPlayed = 5,
        ZoneTheirPlayed = 6, ZoneMySecrets = 7;

    /// <summary>Bytes() 里一行占的字节：卡牌序号和第二张卡各 4 个，deck 4 个，数 16 个各 2 个。</summary>
    public static readonly int RowStride = 8 + Width * 2 + 4;

    public int[] Card { get; private set; }
    public int[] Card2 { get; private set; }
    /// <summary>每一行的原型序号（候选行之外是 -1）。网络按它取原型的向量，训练器从样本文件重建这个张量。</summary>
    public int[] Deck { get; private set; }
    public short[] Num { get; private set; }      // 行优先，每行 Width 个
    public int[] HandIds { get; private set; }    // 手牌各行的实体号，和手牌的行一一对应
    public int Hand { get; private set; }
    public int Mine { get; private set; }
    public int Theirs { get; private set; }
    public int Counts { get; private set; }
    public int Actions { get; private set; }
    /// <summary>这是一次换牌决定：手牌段是发到的牌，没有动作段。</summary>
    public bool Mulligan { get; private set; }
    /// <summary>输入中有信息因固定容量而被截断；每种各占一位，给诊断用。各调用方按自己的需要挑原因。</summary>
    public ObservationOverflow OverflowReasons { get; private set; }
    /// <summary>与旧语义一致：只有动作段被截断才算——NeuralPolicy、Samples、dump-model 都以它为门，
    /// 换牌之外的段（计数、行数）截断只是记录，不改变调用方行为（proofs pin 这一点）。</summary>
    public bool Overflow => (OverflowReasons & ObservationOverflow.ActionLimit) != 0;

    public int Rows => Card.Length;
    public int CountStart => FixedRows + Hand + Mine + Theirs + ActivationRows;
    public int ActionStart => CountStart + Counts;

    /// <summary>某一行的第 slot 个数（从 0 数）。</summary>
    public int Num1(int row, int slot) => Num[row * Width + slot];

    public int Kind(int row)
    {
        if (row < HeadRows) return row;
        if (row < FixedRows) return KindCandidate;
        row -= FixedRows;
        if (row < Hand) return KindHand;
        row -= Hand;
        if (row < Mine) return KindMyMinion;
        row -= Mine;
        if (row < Theirs) return KindTheirMinion;
        row -= Theirs;
        if (row < ActivationRows) return KindActivation;
        row -= ActivationRows;
        return row < Counts ? KindCount : KindAction;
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

    public static Observation Build(Game game, Controller me, IReadOnlyList<PlayerTask> legal)
    {
        Controller them = me.Opponent;
        var cards = new List<int>(96);
        var cards2 = new List<int>(96);
        var decks = new List<int>(96);
        var nums = new List<short>(96 * Width);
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
        var observation = new Observation { Mulligan = mulligan };

        // 第 0 行：回合、先后手；两边依次是剩下的法力、水晶数、手牌数、牌库数、奥秘数，我自己的临时法力排在自己的水晶数后面；
        // 最后是我过载锁住的、两边的随从数。
        n[0] = Clip(game.Turn);
        n[1] = (short)Flag(game.FirstPlayer == me);
        n[2] = Clip(me.RemainingMana);
        n[3] = Clip(me.BaseMana);
        n[4] = Clip(me.TemporaryMana);
        n[5] = Clip(me.HandZone.Count);
        n[6] = Clip(me.DeckZone.Count);
        n[7] = Clip(me.SecretZone.Count);
        n[8] = Clip(them.RemainingMana);
        n[9] = Clip(them.BaseMana);
        n[10] = Clip(them.HandZone.Count);
        n[11] = Clip(them.DeckZone.Count);
        n[12] = Clip(them.SecretZone.Count);
        n[13] = Clip(me.OverloadLocked);
        n[14] = Clip(me.BoardZone.Count);
        n[15] = Clip(them.BoardZone.Count);
        Add(None, None);

        HeroRow(me.Hero, n); Add(CardIndex.Of(me.Hero.Card.Id), None);
        PowerRow(me.Hero.HeroPower, n); Add(CardIndex.Of(me.Hero.HeroPower?.Card.Id), None);
        BladeRow(me.Hero.Weapon, n); Add(CardIndex.Of(me.Hero.Weapon?.Card.Id), None);
        HeroRow(them.Hero, n); Add(CardIndex.Of(them.Hero.Card.Id), None);
        PowerRow(them.Hero.HeroPower, n); Add(CardIndex.Of(them.Hero.HeroPower?.Card.Id), None);
        BladeRow(them.Hero.Weapon, n); Add(CardIndex.Of(them.Hero.Weapon?.Card.Id), None);

        // 候选卡组行：对方职业在统计文件里的全部原型，次序同文件（多的原型装载时已报错，这里不会超过三行）。
        // 匹配/排除/未见三个数只来自对方公开的牌（打过的牌和墓地），且只数候选牌表并集里有的卡——衍生牌、偷来的牌不数；
        // 第五格是贝叶斯后验（Archetypes.Belief：先验是占比，公开的牌打分，softmax 归一化，万分比）。
        // 换牌时什么都不公开，三个数都是 0，后验就是归一化的先验——模型据此学按职业的先验。
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(them.Hero.Card.Class);
        List<string> publicIds = null;
        HashSet<string> union = null;
        if (!mulligan && candidates.Count != 0)
        {
            // 公开的牌按实体去重：打完就进墓地的牌（法术、耗尽的武器、死掉的随从）在打牌历史和墓地里是
            // 同一个实例，只算一次证据；墓地里没打过的牌（弃牌、烧牌、从牌库销毁）照样公开。
            HashSet<int> playedEntities = new HashSet<int>(them.PlayHistory.Select(entry => entry.SourceId));
            publicIds = them.PlayHistory.Select(entry => entry.SourceCard?.Id)
                .Concat(them.GraveyardZone.Where(dead => !playedEntities.Contains(dead.Id)).Select(dead => dead.Card.Id))
                .Where(id => id != null).ToList();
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
            Add(CardIndex.Of(held.Card.Id), None);
            handIds.Add(held.Id);
        }
        observation.Hand = handIds.Count;

        if (me.BoardZone.Count > MaxBoard) observation.OverflowReasons |= ObservationOverflow.MyBoardLimit;
        if (them.BoardZone.Count > MaxBoard) observation.OverflowReasons |= ObservationOverflow.TheirBoardLimit;
        foreach (Minion minion in me.BoardZone.Take(MaxBoard)) { EntityRow(minion, n); Add(CardIndex.Of(minion.Card.Id), None); observation.Mine++; }
        foreach (Minion minion in them.BoardZone.Take(MaxBoard)) { EntityRow(minion, n); Add(CardIndex.Of(minion.Card.Id), None); observation.Theirs++; }

        // 激活计数：我这回合答过的、由场上实体引出的选择数（路线 A 0.2(a)），单独一行放在对方随从之后、计数段之前。
        n[0] = Clip(me[AnsweredChoicesRules.AnsweredBoardChoices]);
        Add(None, None);

        // 计数：只数看得到内容的区域。对手只给墓地和打过的牌。
        int counted = 0;
        void Tally(IEnumerable<string> ids, int zone)
        {
            foreach (var group in ids.Where(id => id != null).GroupBy(id => id).OrderBy(group => CardIndex.Of(group.Key)))
            {
                if (counted >= MaxCounts)
                {
                    observation.OverflowReasons |= ObservationOverflow.CountLimit;
                    return;
                }
                n[0] = (short)zone;
                n[1] = Clip(group.Count());
                Add(CardIndex.Of(group.Key), None);
                counted++;
            }
        }
        Tally(me.DeckZone.Select(held => held.Card.Id), ZoneMyDeck);
        Tally(me.GraveyardZone.Select(dead => dead.Card.Id), ZoneMyGraveyard);
        Tally(them.GraveyardZone.Select(dead => dead.Card.Id), ZoneTheirGraveyard);
        Tally(me.DiscardedEntities.Select(id => game.IdEntityDic.TryGetValue(id, out IPlayable discarded) ? discarded.Card.Id : null), ZoneMyDiscarded);
        Tally(me.PlayHistory.Select(entry => entry.SourceCard?.Id), ZoneMyPlayed);
        Tally(them.PlayHistory.Select(entry => entry.SourceCard?.Id), ZoneTheirPlayed);
        Tally(me.SecretZone.Select(secret => secret.Card.Id), ZoneMySecrets);
        observation.Counts = counted;

        // 合法动作。换牌的决定不带这一段：它的答案记成手牌各行的「留 / 不留」。
        if (!mulligan)
        {
            int opened = Runner.Pending(game)?.SourceId ?? me.Choice?.SourceId ?? 0;
            IPlayable opener = opened != 0 && game.IdEntityDic.TryGetValue(opened, out IPlayable asking) ? asking : null;
            for (int i = 0; i < Math.Min(legal.Count, MaxActions); i++)
            {
                (int card, int card2) = ActionRow(game, me, legal[i], opener, n);
                Add(card, card2);
                observation.Actions++;
            }
            if (legal.Count > MaxActions) observation.OverflowReasons |= ObservationOverflow.ActionLimit;
        }

        if (cards.Count > MaxRows) observation.OverflowReasons |= ObservationOverflow.RowLimit;
        observation.Card = cards.ToArray();
        observation.Card2 = cards2.ToArray();
        observation.Deck = decks.ToArray();
        observation.Num = nums.ToArray();
        observation.HandIds = handIds.ToArray();
        return observation;
    }

    /// <summary>
    /// 一个实体的一行（手牌、场上的随从、英雄、技能）：
    /// 0 卡的类型，1 职业，2 费用（手里和技能是现在的费用），3 攻击，4 生命，5 生命上限，
    /// 6 关键字（嘲讽 1、圣盾 2、冻结 4、潜行 8、被沉默 16、亡语 32、战吼 64、奥秘 128、突袭 256、冲锋 512、风怒 1024、
    /// 剧毒 2048、吸血 4096、复生 8192、传说 16384），
    /// 7 状态（免疫 1、沉睡 2、用过了 4、现在能行动 8、待销毁 16、在手里并且出得起 32、现在能打出 64、带着武器 128、法术 256、
    /// 武器 512、地标 1024、带着附魔 2048、可收集 4096、引擎有行为 8192、多职业 16384），
    /// 8 位置（手牌和场面从左数，从 1 起），9 这回合行动过几次（随从的攻击、技能的使用），10 古神用过的技能（四位），
    /// 11 古神现在能不能激活，12 种族，13 受到的伤害，14 卡牌本来的费用，15 英雄技能的伤害加成（英雄行）或法强（随从行）。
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
            n[13] = Clip(character.Damage);
        }
        // 场上的随从读现在的值（加上的、被沉默的都对）；不在场上的读卡牌本来的关键字。
        n[6] = Clip(Flag(minion?.HasTaunt ?? card.Taunt) * 1 | Flag(minion?.HasDivineShield ?? card.DivineShield) * 2
            | Flag(character?.IsFrozen == true) * 4 | Flag(minion?.HasStealth ?? card.Stealth) * 8 | Flag(minion?.IsSilenced == true) * 16
            | Flag(minion != null ? minion.HasDeathrattle : entity.HasDeathrattle || card.Deathrattle) * 32
            | Flag(minion?.HasBattleCry ?? card[GameTag.BATTLECRY] == 1) * 64 | Flag(card.IsSecret) * 128
            | Flag(minion?.IsRush ?? card.Rush) * 256 | Flag(minion?.HasCharge ?? card.Charge) * 512
            | Flag(character?.HasWindfury ?? card.Windfury) * 1024 | Flag(minion?.Poisonous ?? card.Poisonous) * 2048
            | Flag(minion?.HasLifeSteal ?? entity.HasLifeSteal || card.LifeSteal) * 4096 | Flag(entity[GameTag.REBORN] == 1) * 8192
            | Flag(card[GameTag.ELITE] == 1) * 16384);
        bool acts = onBoard && minion.CanAttack || hero != null && hero.CanAttack
            || power != null && !power.IsExhausted && power.Cost <= entity.Controller.RemainingMana;
        n[7] = Clip(Flag(character?.IsImmune == true) * 1 | Flag(minion?.IsDormant == true) * 2 | Flag(entity.IsExhausted) * 4 | Flag(acts) * 8
            | Flag(entity.ToBeDestroyed) * 16 | Flag(inHand && entity.Cost <= entity.Controller.RemainingMana) * 32 | Flag(entity.IsPlayableByPlayer) * 64
            | Flag(hero?.Weapon != null) * 128 | Flag(card.Type == CardType.SPELL) * 256 | Flag(card.Type == CardType.WEAPON) * 512
            | Flag(card.Type == CardType.LOCATION) * 1024 | Flag(entity.AppliedEnchantments != null && entity.AppliedEnchantments.Count != 0) * 2048
            | Flag(card.Collectible) * 4096 | Flag(card.Implemented) * 8192 | Flag(card[GameTag.MULTIPLE_CLASSES] != 0) * 16384);
        n[8] = Clip(entity.ZonePosition);
        n[9] = Clip(minion != null ? minion.NumAttacksThisTurn : power != null ? entity.Controller.HeroPowerActivationsThisTurn : 0);
        n[10] = Clip(minion != null ? OldGodRules.UsedAbilities(minion) : 0);
        n[11] = (short)Flag(onBoard && OldGodRules.CanActivate(minion.Controller, minion));
        n[12] = Clip(card[GameTag.CARDRACE]);
        n[14] = Clip(card.Cost);
        n[15] = Clip(hero != null ? hero.HeroPowerDamage : onBoard ? minion.SpellPower : 0);
    }

    private static void HeroRow(Hero hero, short[] n) => EntityRow(hero, n);

    private static void PowerRow(HeroPower power, short[] n)
    {
        if (power != null) EntityRow(power, n);
    }

    /// <summary>武器行：攻击、耐久、耐久上限；没有武器时整行留空。</summary>
    private static void BladeRow(Weapon weapon, short[] n)
    {
        if (weapon == null) return;
        n[0] = (short)weapon.Card.Type;
        n[1] = (short)weapon.Card.Class;
        n[2] = Clip(weapon.Card.Cost);
        n[3] = Clip(weapon.AttackDamage);
        n[4] = Clip(weapon.Durability);
        n[5] = Clip(weapon.Card[GameTag.HEALTH]);
        n[6] = Clip(Flag(weapon.Card[GameTag.WINDFURY] == 1 || weapon.Card[GameTag.MEGA_WINDFURY] == 1) * 1024
            | Flag(weapon.Poisonous || weapon.Card.Poisonous) * 2048 | Flag(weapon.HasLifeSteal || weapon.Card.LifeSteal) * 4096);
        n[7] = Clip(Flag(weapon.Card.Collectible) * 4096 | Flag(weapon.Card.Implemented) * 8192);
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
        bool mine = entity.Controller == me;
        if (entity is Hero) return mine ? 3 : 5;
        if (entity is Minion && entity.Zone != null && entity.Zone.Type == Zone.PLAY) return mine ? 2 : 4;
        return mine && entity.Zone != null && entity.Zone.Type == Zone.HAND ? 1 : 7;
    }

    /// <summary>一个实体是谁的：0 没有，1 我，2 对方。</summary>
    private static int Side(Controller me, IPlayable entity) => entity == null ? 0 : entity.Controller == me ? 1 : 2;

    /// <summary>
    /// 动作行：<see cref="Card"/> 是做出动作的那张卡（一个选择是选中的那张，发射星舰是那艘船），<see cref="Card2"/> 是第二张卡
    /// （打谁、泰坦的哪个技能；一个选择是引出这个选择的那张牌，比如恩佐斯的技能、要目标的法术）。
    /// 0 动作的种类（引擎的编号加一），1 来源和我是什么关系（见 <see cref="Relation"/>），2 目标和我是什么关系，
    /// 3 来源的费用，4 来源的攻击，5 来源的生命，6 来源的关键字（见 <see cref="Marks"/>），7 目标的攻击，8 目标的生命，
    /// 9 目标的生命上限，10 目标的关键字，11 这一击能不能打死目标，12 攻击的一方能不能活着，13 二选一的下标或泰坦技能的下标，
    /// 14 目标是谁的，15 来源是谁的。
    /// </summary>
    private static (int Card, int Card2) ActionRow(Game game, Controller me, PlayerTask task, IPlayable opened, short[] n)
    {
        IPlayable source = task.Source, picked = task.ActionTarget;
        Card sourceCard = source?.Card, pickedCard = picked?.Card;
        switch (task)
        {
            case ChooseTask choose:
                source = opened;
                sourceCard = opened?.Card;
                picked = choose.Choices.Count != 0 && game.IdEntityDic.TryGetValue(choose.Choices[0], out IPlayable option) ? option : null;
                pickedCard = picked?.Card;
                break;
            case TitanTask titan:
                source = task.Source;
                sourceCard = task.Source?.Card;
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
        if (task is PlayCardTask && task.ChooseOne != 0 && task.Source?.ChooseOnePlayables is IPlayable[] options)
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
        int acting = CardIndex.Of(sourceCard?.Id), second = CardIndex.Of(pickedCard?.Id);
        return task is ChooseTask ? (second, acting) : (acting, second);
    }
}
