using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 世界抽样（V2 第 5 步）的来路侧：生成任务在 <see cref="Entity.FromCard"/> 的调用点后面把「这张牌从哪来」记到实体上
    /// （<see cref="HiddenZoneRules.SetProvenance"/>，数据、不存委托，克隆带得走），本类在世界副本里把那个来路
    /// 代表的真实池重新列出来，搜索按它均匀重抽。池就是引擎那个效果自己会列出的那些——不多加条件。
    /// </summary>
    public static class ProvenancePools
    {
        // league-provenance 的静态扫描用：这一轮已布点的生成任务类型表。TransformTask 一族经 Generic.ChangeEntity
        // 换定义（OnTransformed 回调在那里覆盖它们），所以也在此列；SummonTask 用写死的卡经 FromCard 召唤，同列。
        private static readonly System.Type[] Instrumented =
        {
            typeof(AddCardTo),
            typeof(ChangeEntityTask),
            typeof(CopyTask),
            typeof(DiscoverTask),
            typeof(RandomCardTask),
            typeof(SummonTask),
            typeof(TransformCopyTask),
            typeof(TransformMinionTask),
            typeof(TransformTask),
        };

        /// <summary>已布点的生成任务的类型表（league-provenance 的静态扫描对照它）。</summary>
        public static IReadOnlyList<System.Type> InstrumentedTaskTypes => Instrumented;

        /// <summary>
        /// 返回这个来路在 worldClone 里会列出的池（发现 = 引擎真实发现池——发现者的本职业可达面；
        /// RandomCard = 同样的过滤器；FromHand/FromDeck = 那个区域当时的牌，重名两张是两份权重；Fixed/Summon = 那一张）。
        /// 空池返回空表，调用方退回留真牌。Opening 不重抽，也返回空表。
        /// </summary>
        public static IReadOnlyList<Card> PoolFor(Game worldClone, Controller owner, in Provenance provenance)
        {
            if (worldClone == null || owner == null) return Array.Empty<Card>();
            switch (provenance.Kind)
            {
                case ProvenanceKind.Fixed:
                case ProvenanceKind.Summon:
                    Card fixedCard = provenance.P1 != 0 ? Cards.FromAssetId(provenance.P1) : null;
                    return fixedCard != null ? new[] { fixedCard } : Array.Empty<Card>();
                case ProvenanceKind.Discover:
                    return DiscoverPool(worldClone, owner, provenance.P1);
                case ProvenanceKind.RandomCard:
                    return RandomCardPool(worldClone, provenance.P1 != 0 ? Cards.FromAssetId(provenance.P1) : null,
                        (CardType)(provenance.P2 & 0xFF), (CardClass)((provenance.P2 >> 8) & 0xFF),
                        (CardSet)((provenance.P3 >> 12) & 0xFFFFF), (Race)(provenance.P3 & 0xFF),
                        (Rarity)((provenance.P3 >> 8) & 0xF), null);
                case ProvenanceKind.Transform:
                {
                    // 按费用桶的随机变形（TransformMinionTask）：同一个变形池、同一费用桶、同样排除来源卡。
                    // P1 = 费用桶（变形当时的 p.Card.Cost + CostChange），P2 = 来源卡的 AssetId。
                    // RandomPool 的 source 参数收实体，这里不带它构池，桶出来后按卡牌身份排除同样的一张。
                    var transformPool = Cards.RandomPool(worldClone, PoolDestination.Transform);
                    if (!transformPool.TryMinionsOfCost(provenance.P1, out List<Card> bucket))
                        return Array.Empty<Card>();
                    if (provenance.P2 == 0) return bucket.ToArray();
                    Card sourceCard = Cards.FromAssetId(provenance.P2);
                    return sourceCard == null
                        ? bucket.ToArray()
                        : bucket.Where(c => !c.IsSameCardAs(sourceCard)).ToArray();
                }
                case ProvenanceKind.FromHand:
                    return owner.HandZone.Select(p => p.Card).ToArray();
                case ProvenanceKind.FromDeck:
                    return owner.DeckZone.Select(p => p.Card).ToArray();
                default:
                    return Array.Empty<Card>();
            }
        }

        /// <summary>发现的池：引擎的真实发现池——本局的手牌目的地池按发现者的本职业可达面（引擎 GetFilter 的同一口径），
        /// 泰坦、移出对局等排除是池构建自己的规矩；再扣掉它自己的来源（新式池的 WithoutSource）。</summary>
        private static IReadOnlyList<Card> DiscoverPool(Game game, Controller owner, int sourceAssetId)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, null);
            CardClass cls = owner.BaseClass != CardClass.NEUTRAL ? owner.BaseClass : owner.HeroClass;
            IReadOnlyList<Card> reach = pool.ClassAndNeutral(cls);
            if (pool.Legacy || sourceAssetId == 0) return reach;
            Card sourceCard = Cards.FromAssetId(sourceAssetId);
            return sourceCard == null ? reach : reach.Where(c => !c.IsSameCardAs(sourceCard)).ToArray();
        }

        /// <summary>
        /// RandomCardTask 的过滤链，任务和 PoolFor 共用（DRY）：本局的手牌目的地池按类型/职业/卡包/种族/稀有度/
        /// 标签过滤；新式池里生成的牌从不是它自己的来源（来源的重印也算来源，#225），老式冻结列表保持原行为。
        /// 传入 game 而不是 source 实体，使 PoolFor 拿着记录下的来源卡（无实体）也能走同一条链。
        /// </summary>
        internal static IReadOnlyList<Card> RandomCardPool(Game game, Card sourceCard, CardType cardType,
            CardClass cardClass, CardSet cardSet, Race race, Rarity rarity, GameTag[] gameTagFilter)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, null);
            if (!pool.Legacy)
            {
                // The match pool: a multi-class card counts for every class it lists, a dual-type minion for both types.
                IEnumerable<Card> matches = (cardClass == CardClass.INVALID ? pool.All : pool.ClassOnly(cardClass)).Where(p =>
                    (cardType == CardType.INVALID || p.Type == cardType) &&
                    (cardSet == CardSet.INVALID || p.Set == cardSet) &&
                    (race == Race.INVALID || p.IsRace(race)) &&
                    (rarity == Rarity.INVALID || p.Rarity == rarity) &&
                    (gameTagFilter == null || Array.TrueForAll(gameTagFilter, gameTag => p.Tags.ContainsKey(gameTag))) &&
                    !p.IsQuest && p[GameTag.QUEST] == 0);
                if (sourceCard != null) matches = matches.Where(p => !p.IsSameCardAs(sourceCard));
                return matches.ToArray();
            }

            IEnumerable<Card> cards = game.FormatType == FormatType.FT_STANDARD ? Cards.AllStandard : Cards.AllWild;

            // DH/DK format pools are independent of the legacy global random pools and cache.
            if (cardClass == CardClass.DEMONHUNTER || cardClass == CardClass.DEATHKNIGHT)
                return Cards.FormatTypeClassCards(game.FormatType)[cardClass].Where(p =>
                    (p.Class == cardClass || cardClass == CardClass.DEATHKNIGHT && p[GameTag.MULTIPLE_CLASSES] != 0) && (cardType == CardType.INVALID || p.Type == cardType) &&
                    (cardSet == CardSet.INVALID || p.Set == cardSet) &&
                    (race == Race.INVALID || p.IsRace(race)) && (rarity == Rarity.INVALID || p.Rarity == rarity) &&
                    (gameTagFilter == null || Array.TrueForAll(gameTagFilter, tag => p.Tags.ContainsKey(tag))) && !p.IsQuest).ToArray();

            return cards.Where(p =>
                (cardType == CardType.INVALID || p.Type == cardType) &&
                (cardClass == CardClass.INVALID || p.Class == cardClass) &&
                (cardSet == CardSet.INVALID || p.Set == cardSet) &&
                (race == Race.INVALID || p.IsRaceForLegacyRandomPool(race)) &&
                (rarity == Rarity.INVALID || p.Rarity == rarity) &&
                (gameTagFilter == null ||
                 Array.TrueForAll(gameTagFilter, gameTag => p.Tags.ContainsKey(gameTag))) &&
                p[GameTag.QUEST] == 0).ToArray();
        }

        /// <summary>RandomCardTask 在生成处把过滤器记进 Provenance：P1 = 来源卡的 AssetId（新式池扣自己用），P2 = 类型/职业，
        /// P3 = 种族/稀有度/卡包。文字过滤（GameTag 数组）装不进整数记录，这一轮不记——PoolFor 对它重出的池是放宽的。</summary>
        internal static Provenance RandomCardProvenance(IEntity source, CardType cardType, CardClass cardClass,
            CardSet cardSet, Race race, Rarity rarity)
        {
            int p1 = source?.Card?.AssetId ?? 0;
            int p2 = ((int)cardType & 0xFF) | (((int)cardClass & 0xFF) << 8);
            int p3 = ((int)race & 0xFF) | (((int)rarity & 0xF) << 8) | (((int)cardSet & 0xFFFFF) << 12);
            return new Provenance(ProvenanceKind.RandomCard, p1, p2, p3);
        }

        /// <summary>复制（Generic.Copy）在生成处的来路：按被复制实体当时的区域记——手牌 → FromHand、牌库 → FromDeck、
        /// 其余（公开区、墓地、侧基）→ Fixed（池就是那一张）。被复制的牌在对方看得见的区域里（场上、墓地）而副本落进
        /// 暗区时，两边必然知道是哪张（R1 第 1 条），顺手设身份标记；从手牌/牌库复制的，被复制方看不出是哪张被复制了。</summary>
        internal static void MarkCopy(IPlayable copy, IEntity source, Zone targetZone)
        {
            Zone sourceZone = source?.Zone?.Type ?? Zone.PLAY;
            Provenance provenance;
            switch (sourceZone)
            {
                case Zone.HAND:
                    provenance = new Provenance(ProvenanceKind.FromHand);
                    break;
                case Zone.DECK:
                    provenance = new Provenance(ProvenanceKind.FromDeck);
                    break;
                default:
                    provenance = new Provenance(ProvenanceKind.Fixed, source?.Card?.AssetId ?? 0);
                    break;
            }
            HiddenZoneRules.SetProvenance(copy, provenance);
            if ((sourceZone == Zone.PLAY || sourceZone == Zone.GRAVEYARD) &&
                (targetZone == Zone.HAND || targetZone == Zone.DECK || targetZone == Zone.SECRET))
                HiddenZoneRules.SetKnownToOpponent(copy);
        }
    }
}
