using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 泰坦锻造陷阱（TTN_302，dbf 95967）：2 费猎人法术。「发现并施放一个秘密。熔锻：改为两次。」
    /// 熔锻是手牌动作（Actions/HandActionRules）：在手里花 2 费换成熔锻版 TTN_302t。
    /// 池按 OfflinePool 特性为两张牌各登记一份：本职业的秘密法术；联赛对局里这个池是整个狂野池里有行为的可收集牌。
    /// 发现走引擎的发现续接（DecisionSpellTask + DiscoverThenContinueTask），选中哪张就从搁置区施放哪张（同星空沉睡
    /// SleepUnderTheStars）。已经在场上的秘密不出现在选项里（真实游戏里挂不上去的秘密不进发现）；秘密栏满了、或者
    /// 没有可选项，就不开选择。熔锻版是两次发现、两次施放，第一次选完才开第二次。
    /// </summary>
    internal static class TitanforgedTraps
    {
        internal const int DbfId = 95967;
        internal const int ForgedDbfId = 95968;

        internal static readonly OfflinePoolFilter SecretPool =
            OfflinePoolFilter.Discover(type: CardType.SPELL, keyword: GameTag.SECRET);

        [OfflinePool("TTN_302", 95967)]
        internal static PoolRequirement[] Pools() => new[] {
            new PoolRequirement("secret", SecretPool, new[] { "HUNTER" }, destination: PoolDestination.Other)
        };

        [OfflinePool("TTN_302t", 95968)]
        internal static PoolRequirement[] ForgedPools() => new[] {
            new PoolRequirement("secret", SecretPool, new[] { "HUNTER" }, destination: PoolDestination.Other)
        };

        [LeagueCard("TTN_302", 95967, Version = "22f8bc6574c6")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.ForgeTarget = "TTN_302t";
            card.Power = new Power { PowerTask = new DecisionSpellTask("league/ttn-302-titanforged-traps/v1",
                // 卡面说「发现」：选择按发现记，答完发「在你发现一张牌后」（league-discover-event 的扫描核对）。
                new DiscoverThenContinueTask(SecretOffers(DbfId), DiscoverRealRules.PrepareDiscover), CastChosen) };
        }

        // 熔锻后的泰坦锻造陷阱（TTN_302t）：发现并施放两个秘密。
        [LeagueCard("TTN_302t", 95968, Version = "1d774e0089c0")]
        internal static void ConfigureForged(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask("league/ttn-302t-titanforged-traps-forged/v1",
                new DiscoverThenContinueTask(SecretOffers(ForgedDbfId), DiscoverRealRules.PrepareDiscover), CastChosen,
                new DiscoverThenContinueTask(SecretOffers(ForgedDbfId), DiscoverRealRules.PrepareDiscover), CastChosen) };
        }

        private static Func<Game, Controller, IEntity, TaskStack, Card[]> SecretOffers(int sourceDbfId) => (g, c, s, k) => {
            if (c.SecretZone.IsFull) return Array.Empty<Card>();
            var pool = OfflineCardPools.Candidates(g, c.HeroClass, SecretPool, sourceDbfId, PoolDestination.Other)
                .Where(card => !c.SecretZone.HasSameCard(card)).ToArray();
            return pool.Length == 0 ? Array.Empty<Card>() : new EffectContext(g, c.Id, s.Id, null, k).SampleDistinct(pool, 3);
        };

        // 选中哪张就把哪张施放掉：它从搁置区进秘密栏。
        private static readonly ISimpleTask CastChosen = new CustomTask((g, c, s, t, k) => {
            var chosen = k.Playables?.LastOrDefault();
            if (chosen != null && chosen.Zone == c.SetasideZone && !c.SecretZone.IsFull)
                Generic.CastSpell(c, g, (Spell)chosen, null, 0);
        });
    }
}
