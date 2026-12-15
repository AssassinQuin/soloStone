using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 积雷母舰（TSC_645，dbf 72931）：6 费 5/4 的中立稀有随从，机械。卡表文本「突袭。亡语：随机召唤两个法力值消耗小于或等于（3）点的机械。」
    /// 规则出处（Hearthstone Wiki 的 Stormcoil Mothership 页，2026-12-14 下载原页读过）：卡面「Rush Deathrattle: Summon two random
    /// Mechs that cost (3) or less.」；补丁记录里卡面的最后一条改动是「Patch 31.4.0.214839 (2025-01-21): Name is now Stormcoil
    /// Mothership (previously: Mothership).」（只是改名）；页面没有备注一节。突袭和机械在定义标签里。
    /// 两只各从「3 费及以下的机械」池里随机取一张（引擎的离线池，整个狂野范围），各召唤一次；池按本卡登记（OfflinePool）。
    /// </summary>
    internal static class StormcoilMothership
    {
        internal const int DbfId = 72931;

        private static OfflinePoolFilter MechPool() => OfflinePoolFilter.Random(type: CardType.MINION,
            minCost: 0, maxCost: 3, race: Race.MECHANICAL);

        [OfflinePool("TSC_645", DbfId)]
        internal static PoolRequirement[] DeclarePools() => new[] {
            new PoolRequirement("mech-3-cost-or-less", MechPool(), new[] { "NEUTRAL" },
                destination: PoolDestination.Summon)
        };

        [LeagueCard("TSC_645", DbfId, Version = "4c36ea371d2a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                    for (int i = 0; i < 2; i++)
                    {
                        Card pick = context.PickRandomCard(MechPool(), recipeDbfId: DbfId);
                        if (pick != null) context.Summon(pick.Id);
                    }
                })
            };
        }
    }
}
