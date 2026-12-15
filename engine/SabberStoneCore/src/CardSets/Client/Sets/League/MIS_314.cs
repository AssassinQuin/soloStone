using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 积木魔像（MIS_314，dbf 109150）：5 费 6/3 的中立稀有随从。卡表文本「突袭。亡语：随机召唤三个法力值消耗为（1）的随从。」
    /// 规则出处（Hearthstone Wiki 的 Building-Block Golem 页，2026-12-14 下载原页读过）：卡面「Rush Deathrattle: Summon three
    /// random 1-Cost minions.」；补丁记录里卡面的最后一条改动是「Patch 29.4.0.198933 (2024-05-14): Added.」（29.6 只动了 isMiniSet）；
    /// 页面没有备注一节。突袭在定义标签里。
    /// 三只各从「1 费随从」池里随机取一张（引擎的离线池，整个狂野范围），各召唤一次；池按本卡登记（OfflinePool）。
    /// 池的候选是「有行为的卡」，池登记表在生成器那侧只看卡表；池空时 PickRandomCard 返回 null，跳过。
    /// </summary>
    internal static class BuildingBlockGolem
    {
        internal const int DbfId = 109150;

        [OfflinePool("MIS_314", DbfId)]
        internal static PoolRequirement[] DeclarePools() => new[] {
            new PoolRequirement("1-cost-minion", OfflinePoolDeclarations.OneCostMinion(), new[] { "NEUTRAL" },
                destination: PoolDestination.Summon)
        };

        [LeagueCard("MIS_314", DbfId, Version = "76267b559e27")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                    for (int i = 0; i < 3; i++)
                    {
                        Card pick = context.PickRandomCard(OfflinePoolDeclarations.OneCostMinion(), recipeDbfId: DbfId);
                        if (pick != null) context.Summon(pick.Id);
                    }
                })
            };
        }
    }
}
