using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 巅峰无限（ETC_206，dbf 97361）：2 费法师法术。「发现一张法术牌。使其费用减少（1）点。压轴：在本回合结束时，将此牌移回你的手牌。」
    /// 压轴在打出的时候判（Actions/KeywordRules），成立就把本卡当附魔挂到自己英雄上（写法同寒冰屏障 FrozenBuckler），
    /// 附魔带一个回合结束触发，只在自己的回合结束跑一次：往手里加一张本卡。发现和减费走引擎的发现续接
    /// （DecisionSpellTask + DiscoverThenContinueTask）：选中的牌从搁置区进手牌，进去了才减费（手牌满了它在路上就烧掉）。
    /// </summary>
    internal static class InfinitizeTheMaxitude
    {
        [LeagueCard("ETC_206", 97361, Version = "77992779684b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new DecisionSpellTask("league/etc-206-infinitize-the-maxitude/v1",
                    InstallIfFinale, new DiscoverThenContinueTask(CardType.SPELL), ToHandAndReduce),
                Trigger = new Trigger(TriggerType.TURN_END) { RemoveAfterTriggered = true, SingleTask = ReturnToHand }
            };
        }

        private static readonly ISimpleTask InstallIfFinale = new CustomTask((g, c, s, t, k) => {
            if (KeywordRules.Finale(c)) Generic.AddEnchantmentBlock(g, s.Card, (IPlayable)s, c);
        });

        // 只让挂在英雄上的那一份把卡加回手牌；法术实体自己那一份不跑。
        private static readonly ISimpleTask ReturnToHand = new CustomTask((g, c, s, t, k) => {
            if (!(s is Enchantment)) return;
            Generic.AddHand(c, Entity.FromCard(c, s.Card));
        });

        private static readonly ISimpleTask ToHandAndReduce = new CustomTask((g, c, s, t, k) => {
            var chosen = k.Playables?.LastOrDefault();
            if (chosen == null || chosen.Zone != c.SetasideZone) return;
            Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
            if (chosen.Zone == c.HandZone) CostRules.AddModifier((Playable)chosen, EffectOperator.SUB, 1);
        });
    }
}
