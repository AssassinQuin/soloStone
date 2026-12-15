using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 羁押装置（TTN_700，dbf 97569）：7 费 6/6 的中立普通随从，机械，磁力。卡表文本「磁力。亡语：随机召唤一个法力值消耗为（8）的随从。」
    /// 规则出处（Hearthstone Wiki 的 Containment Unit 页，2026-12-14 下载原页读过）：卡面「Magnetic Deathrattle: Summon a random
    /// 8-Cost minion.」；页面没有备注一节，补丁记录里没有卡面改动。磁力和机械在定义标签里；磁力的合并是引擎的 MagneticTask
    /// （Boomsday 的磁力随从同一条路），亡语跟着机械身体走。
    /// 一只从「8 费随从」池里随机取（引擎的离线池，整个狂野范围）；池按本卡登记（OfflinePool）。
    /// </summary>
    internal static class ContainmentUnit
    {
        internal const int DbfId = 97569;

        [OfflinePool("TTN_700", DbfId)]
        internal static PoolRequirement[] DeclarePools() => new[] {
            new PoolRequirement("8-cost-minion", OfflinePoolFilter.Random(type: CardType.MINION, minCost: 8, maxCost: 8),
                new[] { "NEUTRAL" }, destination: PoolDestination.Summon)
        };

        [LeagueCard("TTN_700", DbfId, Version = "b7bbeb685767")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new MagneticTask(),
                DeathrattleTask = SummonRandomEight(),
            };
        }

        // 磁力合并后的附魔（TTN_700e1，dbf 98178）：「Deathrattle: Summon a random 8-Cost minion.」磁力合并走
        // MagneticTask 的「卡牌 ID + e」附魔：数值是脚本标签（合并过去的攻血），亡语和本体一样是随机 8 费。
        [LeagueCard("TTN_700e1", 98178, Version = "f17e3e849abb")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true },
                DeathrattleTask = SummonRandomEight(),
            };
        }

        private static ISimpleTask SummonRandomEight() => new CustomTask((game, controller, source, target, stack) => {
            var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
            Card pick = context.PickRandomCard(OfflinePoolFilter.Random(type: CardType.MINION, minCost: 8, maxCost: 8),
                recipeDbfId: DbfId);
            if (pick != null) context.Summon(pick.Id);
        });
    }
}
